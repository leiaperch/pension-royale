using UnityEngine;

namespace PensionRoyale.Agility
{
    /// <summary>
    /// Marque un objet de décor comme obstacle du parcours.
    ///
    /// C'est la position **dans la scène** qui fait foi, pas une liste de distances
    /// saisie à la main : on pose une haie où elle est belle, et le tracé dit ensuite à
    /// quelle distance elle tombe. Déplacer un obstacle dans l'éditeur suffit donc à
    /// changer le parcours, sans toucher à une seule ligne.
    /// </summary>
    public class AgilityObstacleMarker : MonoBehaviour
    {
        [SerializeField, Tooltip("Ce que cet obstacle demande à la joueuse.")]
        private AgilityObstacleKind kind = AgilityObstacleKind.Haie;

        public AgilityObstacleKind Kind => kind;

        /// <summary>Distance le long du tracé, calculée au départ de la course.</summary>
        public float Distance { get; private set; }

        public void Configure(AgilityObstacleKind obstacleKind) => kind = obstacleKind;

        public void SetDistance(float distance) => Distance = distance;
    }
}
