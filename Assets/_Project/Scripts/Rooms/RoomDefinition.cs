using PensionRoyale.Dogs;
using UnityEngine;

namespace PensionRoyale.Rooms
{
    /// <summary>
    /// Gabarit d'une chambre. Ticket J1-14.
    ///
    /// Une chambre accepte une taille de chien **et toutes celles en dessous** : une
    /// grande chambre peut loger un shiba, l'inverse est impossible. C'est plus permissif
    /// qu'une correspondance stricte, et ça évite à la joueuse de se retrouver bloquée
    /// avec une chambre vide et un chien à la porte.
    /// </summary>
    [CreateAssetMenu(
        fileName = "Room_",
        menuName = "Pension Royale/Chambre",
        order = 5)]
    public class RoomDefinition : ScriptableObject
    {
        [SerializeField] private string roomId = "chambre_01";
        [SerializeField] private string displayName = "Petite chambre";

        [SerializeField, Tooltip("Plus grand gabarit accepté. Les tailles inférieures passent aussi.")]
        private DogSize maxSize = DogSize.Medium;

        [SerializeField, Range(1, 4)] private int capacity = 1;

        [SerializeField, Range(0f, 1f), Tooltip(
            "0 = juste à côté de la zone de jeu, 1 = coin le plus tranquille. " +
            "Un chien anxieux perd de la satisfaction dans une chambre bruyante.")]
        private float calm = 0.6f;

        [SerializeField, Range(0, 8)] private int decorSlots = 3;

        [SerializeField, Tooltip("Prix de déblocage en pièces. 0 = disponible dès le départ.")]
        private int unlockPrice;

        [SerializeField] private int prestigeRequired;

        public string RoomId => roomId;
        public string DisplayName => displayName;
        public DogSize MaxSize => maxSize;
        public int Capacity => capacity;
        public float Calm => calm;
        public int DecorSlots => decorSlots;
        public int UnlockPrice => unlockPrice;
        public int PrestigeRequired => prestigeRequired;

        public bool Accepts(DogSize size) => size <= maxSize;
    }
}
