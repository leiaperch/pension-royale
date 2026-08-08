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

        public string DisplayName => displayName;

        public float ExtraStandoff => extraStandoff;

        public float CrossHeight => crossHeight;

        public int Repeats => Mathf.Max(1, repeats);

        public float Weave => weave;

        public int WeaveCount => weaveCount;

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
            Vector3 axis, float span, float weaveAmplitude = 0f, int weaves = 0)
        {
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
