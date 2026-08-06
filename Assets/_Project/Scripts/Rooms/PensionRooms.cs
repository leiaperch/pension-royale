using System;
using System.Collections.Generic;
using PensionRoyale.Dogs;
using PensionRoyale.Shop;
using UnityEngine;

namespace PensionRoyale.Rooms
{
    /// <summary>Raison d'un refus de placement, à afficher telle quelle à la joueuse.</summary>
    public enum PlacementResult
    {
        Ok,
        RoomLocked,
        RoomFull,
        DogTooBig,
        AlreadyPlaced,
        UnknownRoom,

        /// <summary>
        /// Un résident ne va qu'au chenil, un pensionnaire qu'en pension (GDD §2). Une
        /// seule valeur couvre les deux sens du refus.
        /// </summary>
        MauvaiseCategorie
    }

    /// <summary>État persistant d'une chambre. Ticket J1-14.</summary>
    [Serializable]
    public class RoomState
    {
        [SerializeField] private string roomId;
        [SerializeField] private bool unlocked;
        [SerializeField] private List<string> occupantDogIds = new List<string>();
        [SerializeField] private List<string> decorItemIds = new List<string>();

        public RoomState() { }

        public RoomState(string roomId, bool unlocked)
        {
            this.roomId = roomId;
            this.unlocked = unlocked;
        }

        public string RoomId => roomId;
        public bool Unlocked => unlocked;
        public List<string> OccupantDogIds => occupantDogIds;
        public List<string> DecorItemIds => decorItemIds;

        public void Unlock() => unlocked = true;
    }

    /// <summary>
    /// Les chambres de la pension et les règles de placement. Ticket J1-14.
    ///
    /// Classe de service sans MonoBehaviour : les règles de placement sont exactement le
    /// genre de chose qu'on veut pouvoir vérifier par test, et le glisser-déposer n'a
    /// rien à faire ici.
    /// </summary>
    public class PensionRooms
    {
        private readonly Dictionary<string, RoomDefinition> _definitions =
            new Dictionary<string, RoomDefinition>();

        private readonly List<RoomState> _states;

        public PensionRooms(IEnumerable<RoomDefinition> definitions, List<RoomState> states)
        {
            _states = states ?? new List<RoomState>();

            if (definitions == null)
            {
                return;
            }

            foreach (var definition in definitions)
            {
                if (definition == null)
                {
                    continue;
                }

                if (_definitions.ContainsKey(definition.RoomId))
                {
                    Debug.LogError($"[Rooms] Identifiant de chambre en double : {definition.RoomId}");
                    continue;
                }

                _definitions.Add(definition.RoomId, definition);

                // Toute chambre décrite finit par exister dans la partie, verrouillée
                // par défaut : sans ça, ajouter une chambre casserait les sauvegardes.
                // Une chambre gratuite mais qui exige un palier de prestige (le chenil,
                // GDD §2.1) ne doit pas non plus démarrer débloquée : les deux conditions
                // comptent, pas seulement le prix.
                if (FindState(definition.RoomId) == null)
                {
                    var freeFromStart = definition.UnlockPrice <= 0 && definition.PrestigeRequired <= 0;
                    _states.Add(new RoomState(definition.RoomId, freeFromStart));
                }
            }
        }

        public IReadOnlyList<RoomState> States => _states;

        public int UnlockedCount
        {
            get
            {
                var count = 0;

                for (var i = 0; i < _states.Count; i++)
                {
                    if (_states[i].Unlocked)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public int OccupiedCount
        {
            get
            {
                var count = 0;

                for (var i = 0; i < _states.Count; i++)
                {
                    count += _states[i].OccupantDogIds.Count;
                }

                return count;
            }
        }

        public RoomDefinition GetDefinition(string roomId) =>
            _definitions.TryGetValue(roomId, out var definition) ? definition : null;

        public RoomState FindState(string roomId)
        {
            for (var i = 0; i < _states.Count; i++)
            {
                if (_states[i].RoomId == roomId)
                {
                    return _states[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Correspondance stricte entre statut de chien et catégorie de chambre (GDD §2) :
        /// un résident va au chenil, un pensionnaire en pension, jamais l'inverse.
        /// </summary>
        private static RoomKind ExpectedKind(DogStatus status) =>
            status == DogStatus.Resident ? RoomKind.Chenil : RoomKind.Pension;

        /// <summary>
        /// Vérifie un placement sans l'effectuer. C'est cette méthode qui alimente
        /// l'état grisé du bouton et la phrase qui explique pourquoi.
        /// </summary>
        public PlacementResult CanPlace(string roomId, string dogId, DogSize size,
            DogStatus status = DogStatus.Guest)
        {
            var definition = GetDefinition(roomId);
            var state = FindState(roomId);

            if (definition == null || state == null)
            {
                return PlacementResult.UnknownRoom;
            }

            if (!state.Unlocked)
            {
                return PlacementResult.RoomLocked;
            }

            if (state.OccupantDogIds.Contains(dogId))
            {
                return PlacementResult.AlreadyPlaced;
            }

            if (definition.Kind != ExpectedKind(status))
            {
                return PlacementResult.MauvaiseCategorie;
            }

            if (!definition.Accepts(size))
            {
                return PlacementResult.DogTooBig;
            }

            if (state.OccupantDogIds.Count >= definition.Capacity)
            {
                return PlacementResult.RoomFull;
            }

            return PlacementResult.Ok;
        }

        public PlacementResult Place(string roomId, string dogId, DogSize size,
            DogStatus status = DogStatus.Guest)
        {
            var result = CanPlace(roomId, dogId, size, status);

            if (result != PlacementResult.Ok)
            {
                return result;
            }

            // Un chien n'est jamais dans deux chambres : on le retire d'abord d'où il
            // était, ce qui rend le déplacement gratuit côté appelant.
            Remove(dogId);
            FindState(roomId).OccupantDogIds.Add(dogId);
            return PlacementResult.Ok;
        }

        public bool Remove(string dogId)
        {
            for (var i = 0; i < _states.Count; i++)
            {
                if (_states[i].OccupantDogIds.Remove(dogId))
                {
                    return true;
                }
            }

            return false;
        }

        public string FindRoomOf(string dogId)
        {
            for (var i = 0; i < _states.Count; i++)
            {
                if (_states[i].OccupantDogIds.Contains(dogId))
                {
                    return _states[i].RoomId;
                }
            }

            return null;
        }

        /// <summary>
        /// Première chambre libre acceptant ce gabarit, la plus juste d'abord : on ne
        /// gaspille pas une grande chambre pour un shiba tant qu'une petite est libre.
        /// Filtrée par catégorie : un résident ne se voit jamais proposer une chambre de
        /// pension, et réciproquement (GDD §2).
        /// </summary>
        public RoomState FindFreeRoomFor(DogSize size, DogStatus status = DogStatus.Guest)
        {
            RoomState best = null;
            var bestSize = DogSize.Large;
            var expectedKind = ExpectedKind(status);

            for (var i = 0; i < _states.Count; i++)
            {
                var state = _states[i];
                var definition = GetDefinition(state.RoomId);

                if (definition == null || definition.Kind != expectedKind || !state.Unlocked ||
                    !definition.Accepts(size) || state.OccupantDogIds.Count >= definition.Capacity)
                {
                    continue;
                }

                if (best == null || definition.MaxSize < bestSize)
                {
                    best = state;
                    bestSize = definition.MaxSize;
                }
            }

            return best;
        }

        public bool HasRoomFor(DogSize size, DogStatus status = DogStatus.Guest) =>
            FindFreeRoomFor(size, status) != null;

        /// <summary>
        /// Vérifie qu'un objet peut être posé dans une chambre : il faut le posséder, et
        /// il faut une place libre. Ticket J1-18.
        /// </summary>
        public DecorPlacementResult CanPlaceDecor(string roomId, string itemId,
            DecorInventory inventory, DecorShop shop)
        {
            var definition = GetDefinition(roomId);
            var state = FindState(roomId);

            if (definition == null || state == null)
            {
                return DecorPlacementResult.UnknownRoom;
            }

            if (shop == null || shop.Get(itemId) == null)
            {
                return DecorPlacementResult.UnknownItem;
            }

            if (inventory == null || !inventory.Owns(itemId))
            {
                return DecorPlacementResult.NotOwned;
            }

            if (state.DecorItemIds.Contains(itemId))
            {
                return DecorPlacementResult.AlreadyInRoom;
            }

            if (state.DecorItemIds.Count >= definition.DecorSlots)
            {
                return DecorPlacementResult.NoFreeSlot;
            }

            return DecorPlacementResult.Ok;
        }

        public DecorPlacementResult PlaceDecor(string roomId, string itemId,
            DecorInventory inventory, DecorShop shop)
        {
            var result = CanPlaceDecor(roomId, itemId, inventory, shop);

            if (result != DecorPlacementResult.Ok)
            {
                return result;
            }

            // Un objet possédé est unique : le poser ici le retire d'où il était.
            RemoveDecor(itemId);
            FindState(roomId).DecorItemIds.Add(itemId);
            return DecorPlacementResult.Ok;
        }

        public bool RemoveDecor(string itemId)
        {
            for (var i = 0; i < _states.Count; i++)
            {
                if (_states[i].DecorItemIds.Remove(itemId))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Débloque une chambre payée. L'appelant a déjà débité la bourse.</summary>
        public bool Unlock(string roomId)
        {
            var state = FindState(roomId);

            if (state == null || state.Unlocked)
            {
                return false;
            }

            state.Unlock();
            return true;
        }
    }
}
