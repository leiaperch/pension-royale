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

        public string DisplayName => displayName;

        public float ExtraStandoff => extraStandoff;

        public float CrossHeight => crossHeight;

        public int Repeats => Mathf.Max(1, repeats);

        public void Configure(string label, float standoff = 0f, float height = 0.9f,
            int passes = 2)
        {
            displayName = label;
            extraStandoff = standoff;
            crossHeight = height;
            repeats = passes;
        }
    }
}
