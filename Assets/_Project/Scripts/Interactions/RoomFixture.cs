using UnityEngine;

namespace PensionRoyale.Interactions
{
    public enum FixtureKind
    {
        Gamelle,
        Ecuelle,
        Panier,
        Baignoire
    }

    /// <summary>
    /// Un élément de chambre avec lequel on interagit : la gamelle, l'écuelle, le panier.
    ///
    /// Marqué par un composant plutôt que retrouvé par son nom : les noms de prefabs
    /// Synty changent d'une version à l'autre, et une recherche par nom échoue en
    /// silence — on l'a déjà payé deux fois sur ce projet.
    /// </summary>
    public class RoomFixture : MonoBehaviour
    {
        [SerializeField] private FixtureKind kind;
        [SerializeField] private string roomId;

        [SerializeField, Tooltip("Objet montré une fois la gamelle remplie. Facultatif.")]
        private GameObject filledVisual;

        public FixtureKind Kind => kind;
        public string RoomId => roomId;
        public bool IsFilled { get; private set; }

        /// <summary>Point où le chien vient se placer pour utiliser l'objet.</summary>
        public Vector3 UsePosition => transform.position + transform.forward * -0.55f;

        public void Configure(FixtureKind fixtureKind, string room, GameObject filled)
        {
            kind = fixtureKind;
            roomId = room;
            filledVisual = filled;
            SetFilled(false);
        }

        public void SetFilled(bool filled)
        {
            IsFilled = filled;

            if (filledVisual != null)
            {
                filledVisual.SetActive(filled);
            }
        }
    }
}
