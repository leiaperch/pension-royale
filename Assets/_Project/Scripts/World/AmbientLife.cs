using UnityEngine;

namespace PensionRoyale.World
{
    /// <summary>
    /// Le vent dans le jardin.
    ///
    /// La sonde du décor a mis un chiffre sur « ça fait pas fini » : dans toute la scène,
    /// **une seule chose bouge** quand le joueur ne fait rien, et c'est l'hôtesse de
    /// l'accueil. Zéro particule, zéro animation d'ambiance. Un décor entièrement figé se
    /// lit comme une maquette, et aucune qualité d'animation du chien n'y change rien :
    /// c'est le fond qui dit si l'image est vivante.
    ///
    /// Tout passe par **un seul composant** qui pilote une liste, et non par un script
    /// posé sur chaque buisson. Deux cent cinquante <c>Update</c> sur un téléphone se
    /// paient, une boucle sur un tableau ne se paie pas.
    ///
    /// Le vent a une direction commune et une bourrasque commune : sans elles, chaque
    /// plante oscille dans son coin et le jardin grouille au lieu de respirer. C'est la
    /// phase, et elle seule, qui les désynchronise.
    /// </summary>
    [DisallowMultipleComponent]
    public class AmbientLife : MonoBehaviour
    {
        [System.Serializable]
        public class Swayer
        {
            public Transform target;

            [Tooltip("Amplitude du balancement, en degrés. Un arbre bouge moins qu'une " +
                     "touffe d'herbe : c'est le sommet qui parcourt la même distance.")]
            public float amplitude = 2f;

            [Tooltip("Vitesse propre. Les petites plantes vibrent, les arbres pèsent.")]
            public float speed = 1f;

            [Tooltip("Décalage de phase, en radians.")]
            public float phase;
        }

        [SerializeField] private Swayer[] swayers = new Swayer[0];

        [SerializeField, Tooltip("D'où souffle le vent, à plat.")]
        private Vector2 windDirection = new Vector2(0.85f, 0.53f);

        [SerializeField, Tooltip("Période de la bourrasque, en secondes. Lente : c'est " +
                                 "elle qui fait qu'un jardin respire au lieu de trembler.")]
        private float gustPeriod = 27f;

        [SerializeField, Tooltip("Part du balancement qui dépend de la bourrasque. À 1, " +
                                 "le jardin s'immobilise complètement entre deux souffles.")]
        private float gustDepth = 0.45f;

        private Quaternion[] _rest;
        private Vector3 _axis;
        private Vector3 _wind;

        private void Awake()
        {
            // Les rotations de repos sont relevées une fois : chaque plante a été posée
            // avec un angle propre, et le balancement s'ajoute par-dessus. Le recalculer
            // à partir de la rotation courante ferait dériver l'objet à chaque image.
            _rest = new Quaternion[swayers.Length];

            for (var i = 0; i < swayers.Length; i++)
            {
                if (swayers[i] != null && swayers[i].target != null)
                {
                    _rest[i] = swayers[i].target.rotation;
                }
            }

            var wind = new Vector3(windDirection.x, 0f, windDirection.y).normalized;

            if (wind.sqrMagnitude < 0.001f)
            {
                wind = Vector3.forward;
            }

            // Pencher dans le sens du vent revient à tourner autour de la perpendiculaire.
            _wind = wind;
            _axis = Vector3.Cross(Vector3.up, wind).normalized;
        }

        private void Update()
        {
            if (_rest == null)
            {
                return;
            }

            var time = Time.time;

            // La bourrasque : commune à tout le jardin, et jamais nulle. Une plante qui
            // s'arrête net trahit le procédé.
            var gust = 1f - gustDepth + gustDepth *
                (0.5f + 0.5f * Mathf.Sin(time * (2f * Mathf.PI / Mathf.Max(1f, gustPeriod))));

            for (var i = 0; i < swayers.Length; i++)
            {
                var swayer = swayers[i];

                if (swayer == null || swayer.target == null)
                {
                    continue;
                }

                // Trois choses font que le vent se lit comme du vent, et il en manquait
                // deux au premier jet.
                //
                // La première : le vent **pousse**, il ne balance pas. Une sinusoïde pure
                // passe autant de temps penchée contre le vent que dans son sens, ce qui
                // est un pendule et non une bourrasque. On décale donc l'oscillation pour
                // qu'elle reste majoritairement du côté où le vent souffle.
                var slow = Mathf.Sin(time * swayer.speed + swayer.phase);

                // La deuxième : deux fréquences, dont les périodes ne se referment jamais
                // l'une sur l'autre. Une seule sinusoïde est un mouvement d'essuie-glace,
                // et l'œil le reconnaît en une seconde.
                var flutter = Mathf.Sin(time * swayer.speed * 2.7f + swayer.phase * 1.7f);
                var lean = 0.55f + 0.45f * (0.72f * slow + 0.28f * flutter);

                var angle = swayer.amplitude * gust * lean;

                // La troisième : le sommet décrit une petite ellipse et non un segment.
                // Une torsion autour de l'axe du vent, quatre fois plus faible et sur une
                // troisième fréquence, suffit à casser l'alignement.
                var twist = swayer.amplitude * 0.25f * gust *
                            Mathf.Sin(time * swayer.speed * 1.6f + swayer.phase * 0.6f);

                swayer.target.rotation =
                    Quaternion.AngleAxis(angle, _axis) *
                    Quaternion.AngleAxis(twist, _wind) *
                    _rest[i];
            }
        }

        /// <summary>
        /// Remplace la liste. Appelé par le constructeur de scène, qui sait quels objets
        /// sont des plantes — le composant, lui, ne devine rien à partir des noms : un
        /// décor renommé cesserait de bouger sans que rien ne le signale.
        /// </summary>
        public void SetSwayers(Swayer[] list) => swayers = list ?? new Swayer[0];

        /// <summary>Nombre d'objets animés. Sert aux sondes.</summary>
        public int Count => swayers != null ? swayers.Length : 0;
    }
}
