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

        // Il y avait ici un « point d'usage » : un point fixe, 55 cm derrière l'objet selon
        // son orientation, vers lequel on envoyait le chien. Deux défauts, et il a fallu
        // les voir en jouant. Une gamelle n'a pas de face avant, donc le chien en faisait
        // le tour pour se poser toujours du même côté ; et il s'arrêtait encore 45 cm avant
        // ce point, donc il mangeait jusqu'à un mètre d'elle.
        //
        // Il vise maintenant l'objet lui-même et s'arrête à la portée de son museau : le
        // côté d'où il vient est le bon, et la distance est celle de sa tête. Voir
        // DogAgent.GoTo et DogView.MuzzleDistance.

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
