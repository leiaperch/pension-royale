using UnityEngine;

namespace PensionRoyale.Interactions
{
    /// <summary>
    /// Un objet du jardin sur lequel on peut envoyer les chiens en le tapant deux fois.
    ///
    /// Marqué explicitement plutôt que deviné. On pourrait prendre « tout ce qui est sous
    /// le jardin et porte un collider », mais ça embarquerait la clôture, les massifs de
    /// fleurs, les arbres et les lampadaires : la joueuse taperait un buisson et verrait
    /// quatre chiens accourir sans comprendre pourquoi. Une pelouse pleine d'objets dont
    /// la moitié réagit au doigt sans qu'on sache lesquels est pire qu'une pelouse inerte.
    ///
    /// Le nom sert au retour à l'écran : « Ils courent vers la balançoire » se comprend,
    /// « SM_Prop_Obstacle_SeeSaw_01 » non.
    /// </summary>
    public class GardenPlaySpot : MonoBehaviour
    {
        [SerializeField, Tooltip("Comment l'objet s'appelle pour la joueuse.")]
        private string displayName = "l'agrès";

        [SerializeField, Tooltip("Distance à laquelle les chiens s'arrêtent, en plus de la " +
                                 "portée de leur museau. Un tunnel demande plus de recul " +
                                 "qu'une balle.")]
        private float extraStandoff;

        [SerializeField, Tooltip("Hauteur du saut pour franchir l'agrès. Zéro pour ce qui " +
                                 "se traverse à plat : un tunnel, une pataugeoire.")]
        private float crossHeight = 0.9f;

        [SerializeField, Tooltip("Combien de fois le chien le refait de suite. Un seul " +
                                 "passage se rate du regard, trois lassent.")]
        private int repeats = 2;

        [SerializeField, Tooltip("L'axe de franchissement, en local. C'est par là qu'on " +
                                 "traverse : perpendiculairement à une haie, dans la " +
                                 "longueur d'un tunnel ou d'une rangée de piquets.")]
        private Vector3 crossAxis = Vector3.forward;

        [SerializeField, Tooltip("De combien le trajet dépasse l'agrès de chaque côté. " +
                                 "Mesuré sur son emprise, plus la portée du museau.")]
        private float crossSpan = 1.5f;

        [SerializeField, Tooltip("Amplitude du zigzag, en mètres. Seuls les piquets en " +
                                 "ont un : c'est ce qui fait un slalom plutôt qu'une " +
                                 "traversée en ligne droite, donc à travers les piquets.")]
        private float weave;

        [SerializeField, Tooltip("Nombre de passages d'un côté à l'autre pendant le slalom.")]
        private int weaveCount;

        [SerializeField, Tooltip("Le dessus de l'agrès, relevé sur son maillage le long de " +
                                 "l'axe de franchissement. Vide pour ce qui se saute.")]
        private float[] climbProfile;

        [SerializeField, Tooltip("Longueur couverte par le profil, en mètres.")]
        private float climbExtent;

        [SerializeField, Tooltip("Vrai pour ce qui se franchit **au travers** : un cerceau. " +
                                 "La hauteur est alors celle du trou, pas celle du sommet.")]
        private bool crossesThrough;

        public string DisplayName => displayName;

        public float ExtraStandoff => extraStandoff;

        public float CrossHeight => crossHeight;

        public int Repeats => Mathf.Max(1, repeats);

        public float Weave => weave;

        public int WeaveCount => weaveCount;

        /// <summary>
        /// Vrai pour un agrès qui se **monte** au lieu de se sauter.
        ///
        /// Une passerelle et une bascule ne sont pas des haies : en agility, le chien y
        /// pose les pattes et les parcourt, et c'est même tout leur intérêt — franchies
        /// d'un bond, elles ne se distinguent plus d'un obstacle bas quelconque. Le saut
        /// leur faisait par-dessus le marché survoler leur propre plan incliné.
        /// </summary>
        /// <summary>Vrai pour un agrès qu'on franchit au travers plutôt que par-dessus.</summary>
        public bool CrossesThrough => crossesThrough;

        public bool Climbs => climbProfile != null && climbProfile.Length >= 2 &&
                              climbExtent > 0.01f;

        /// <summary>
        /// Longueur de la montée et de la descente, de part et d'autre de l'agrès.
        /// Quatre-vingt-dix centimètres : la longueur d'une foulée, assez pour que le bond
        /// se lise, assez peu pour qu'il reste un bond et non une rampe.
        /// </summary>
        private const float MountSpan = 0.9f;

        /// <summary>
        /// La courbe d'abord : lente au départ, franche à l'arrivée sur le plateau. Un
        /// lissage symétrique ferait décoller le chien dès le premier centimètre.
        /// </summary>
        private float Ends(int edge, float t) =>
            climbProfile[edge] * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

        /// <summary>Nombre de relevés du profil. Pour les sondes.</summary>
        public int ProfileSamples => climbProfile != null ? climbProfile.Length : 0;

        /// <summary>Le relevé numéro <paramref name="index"/>. Pour les sondes.</summary>
        public float ProfileAt(int index) =>
            climbProfile != null && index >= 0 && index < climbProfile.Length
                ? climbProfile[index]
                : 0f;

        /// <summary>
        /// À quelle hauteur se trouve le dessus de l'agrès sous ce point-là, en mètres
        /// au-dessus de son pied. Zéro dès qu'on est sorti de son emprise.
        ///
        /// Le point est projeté sur l'axe **mémorisé**, et non sur le sens du trajet : le
        /// franchissement se fait dans un sens ou dans l'autre selon le côté où se tient
        /// le chien, alors qu'une rampe, elle, monte toujours du même bout.
        /// </summary>
        public float HeightAtWorld(Vector3 worldPoint)
        {
            if (!Climbs)
            {
                return 0f;
            }

            var axis = transform.TransformDirection(crossAxis);
            axis.y = 0f;
            axis = axis.sqrMagnitude > 0.0001f ? axis.normalized : transform.forward;

            var along = Vector3.Dot(worldPoint - transform.position, axis);
            var half = climbExtent * 0.5f;

            if (along < -half - MountSpan || along > half + MountSpan)
            {
                return 0f;
            }

            // Les deux abords, pour ce qui se monte **d'un bond**.
            //
            // Une table d'agility a le dessus plat et les bords francs : son relevé passe
            // de zéro à soixante-dix-huit centimètres d'un échantillon à l'autre, et le
            // chien y apparaissait d'un coup. Il ne se contente donc plus de la longer :
            // il monte sur les quatre-vingt-dix derniers centimètres, traverse, puis
            // redescend. C'est ce que fait un chien devant une table, et c'est la seule
            // chose que le relevé ne pouvait pas dire tout seul.
            if (along < -half)
            {
                return Ends(0, Mathf.InverseLerp(-half - MountSpan, -half, along));
            }

            if (along > half)
            {
                return Ends(climbProfile.Length - 1,
                    Mathf.InverseLerp(half + MountSpan, half, along));
            }

            // Interpolé entre deux relevés : en marches d'escalier, le chien monterait la
            // rampe par à-coups de plusieurs centimètres.
            var position = Mathf.InverseLerp(-half, half, along) * (climbProfile.Length - 1);
            var index = Mathf.Clamp(Mathf.FloorToInt(position), 0, climbProfile.Length - 2);

            return Mathf.Lerp(climbProfile[index], climbProfile[index + 1], position - index);
        }

        /// <summary>
        /// Les deux bouts du franchissement, du côté où se tient le chien.
        ///
        /// Le côté n'est pas indifférent : on saute une haie du côté où l'on est, pas en
        /// faisant le tour. On projette donc la position du chien sur l'axe pour savoir
        /// par quel bout il entre.
        /// </summary>
        public void GetCrossing(Vector3 from, out Vector3 entry, out Vector3 exit)
        {
            var axis = transform.TransformDirection(crossAxis);
            axis.y = 0f;
            axis = axis.sqrMagnitude > 0.0001f ? axis.normalized : transform.forward;

            var toDog = from - transform.position;
            toDog.y = 0f;

            // Du côté du chien : sinon il traverserait l'agrès pour aller se placer
            // derrière avant de le franchir en revenant, ce qui n'a aucun sens et lui
            // ferait justement traverser ce qu'on veut lui faire franchir.
            if (Vector3.Dot(toDog, axis) < 0f)
            {
                axis = -axis;
            }

            entry = transform.position + axis * crossSpan;
            exit = transform.position - axis * crossSpan;
        }

        public void Configure(string label, float standoff, float height, int passes,
            Vector3 axis, float span, float weaveAmplitude = 0f, int weaves = 0,
            float[] profile = null, float profileExtent = 0f, bool through = false)
        {
            climbProfile = profile;
            climbExtent = profileExtent;
            crossesThrough = through;

            displayName = label;
            extraStandoff = standoff;
            crossHeight = height;
            repeats = passes;
            crossAxis = axis;
            crossSpan = span;
            weave = weaveAmplitude;
            weaveCount = weaves;
        }
    }
}
