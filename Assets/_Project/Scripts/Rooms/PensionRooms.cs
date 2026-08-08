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

    /// <summary>
    /// Une décoration posée dans une pièce : quoi, où, et dans quel sens.
    ///
    /// La position est **locale à la pièce**, pas au monde. Une chambre déplacée par le
    /// constructeur de scène — ce qui arrive à chaque reconstruction — emporterait sinon
    /// ses meubles à l'ancien endroit, et l'agencement de la joueuse se retrouverait dans
    /// le couloir.
    /// </summary>
    [Serializable]
    public class PlacedDecor
    {
        [SerializeField] private string itemId;
        [SerializeField] private Vector3 localPosition;
        [SerializeField] private float rotationY;

        public PlacedDecor() { }

        public PlacedDecor(string itemId, Vector3 localPosition, float rotationY)
        {
            this.itemId = itemId;
            this.localPosition = localPosition;
            this.rotationY = rotationY;
        }

        public string ItemId => itemId;
        public Vector3 LocalPosition => localPosition;
        public float RotationY => rotationY;

        public void MoveTo(Vector3 position, float rotation)
        {
            localPosition = position;
            rotationY = rotation;
        }
    }

    /// <summary>État persistant d'une chambre. Ticket J1-14.</summary>
    [Serializable]
    public class RoomState
    {
        [SerializeField] private string roomId;
        [SerializeField] private bool unlocked;
        [SerializeField] private List<string> occupantDogIds = new List<string>();
        [SerializeField] private List<string> decorItemIds = new List<string>();
        [SerializeField] private List<PlacedDecor> placedDecor = new List<PlacedDecor>();

        // Noir signifie « jamais repeint », et non « repeint en noir » : JsonUtility écrit
        // une couleur absente à (0,0,0,0), et un défaut blanc serait indiscernable d'un
        // choix de la joueuse. La lecture passe donc par HasWallColour.
        [SerializeField] private Color wallColour;
        [SerializeField] private Color floorColour;

        public RoomState() { }

        public RoomState(string roomId, bool unlocked)
        {
            this.roomId = roomId;
            this.unlocked = unlocked;
        }

        public string RoomId => roomId;
        public bool Unlocked => unlocked;
        public List<string> OccupantDogIds => occupantDogIds;

        /// <summary>
        /// Les décorations possédées et affectées à cette pièce, sans notion de place.
        /// C'est cette liste que lisent le confort et le prestige : une décoration compte
        /// dès qu'elle est dans la pièce, qu'on l'ait ou non déjà posée au sol.
        /// </summary>
        public List<string> DecorItemIds => decorItemIds;

        /// <summary>Où chaque décoration a été posée. Voir <see cref="PlacedDecor"/>.</summary>
        public List<PlacedDecor> PlacedDecor => placedDecor;

        public bool HasWallColour => wallColour.a > 0.001f;
        public bool HasFloorColour => floorColour.a > 0.001f;

        public Color WallColour => wallColour;
        public Color FloorColour => floorColour;

        public void Paint(Color walls, Color floor)
        {
            wallColour = walls;
            floorColour = floor;
        }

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

            // Une pièce fermée ne se décore pas. Sans ce contrôle, on posait des
            // décorations dans une chambre qu'on n'avait pas payée, **et elles comptaient
            // dans le prestige** — donc les huit emplacements de la suite royale servaient
            // à débloquer la suite royale. La contrainte d'emplacements ne bornait plus rien.
            if (!state.Unlocked)
            {
                return DecorPlacementResult.RoomLocked;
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

        /// <param name="localPosition">
        /// Où l'objet est posé, **dans le repère de la pièce**. C'est ce qui permet de
        /// restaurer un agencement à l'identique, et c'est ce qui manquait pour que le
        /// ticket J1-18 soit seulement réalisable.
        /// </param>
        public DecorPlacementResult PlaceDecor(string roomId, string itemId,
            DecorInventory inventory, DecorShop shop,
            Vector3 localPosition = default, float rotationY = 0f)
        {
            var result = CanPlaceDecor(roomId, itemId, inventory, shop);

            if (result != DecorPlacementResult.Ok)
            {
                return result;
            }

            // Un objet possédé est unique : le poser ici le retire d'où il était.
            RemoveDecor(itemId);

            var state = FindState(roomId);
            state.DecorItemIds.Add(itemId);
            state.PlacedDecor.Add(new PlacedDecor(itemId, localPosition, rotationY));
            return DecorPlacementResult.Ok;
        }

        /// <summary>
        /// Déplace une décoration déjà posée, sans la faire changer de pièce. Renvoie faux
        /// si elle n'y est pas.
        /// </summary>
        public bool MoveDecor(string roomId, string itemId, Vector3 localPosition, float rotationY)
        {
            var state = FindState(roomId);

            if (state == null)
            {
                return false;
            }

            for (var i = 0; i < state.PlacedDecor.Count; i++)
            {
                if (state.PlacedDecor[i].ItemId == itemId)
                {
                    state.PlacedDecor[i].MoveTo(localPosition, rotationY);
                    return true;
                }
            }

            return false;
        }

        /// <summary>Repeint une pièce. Les deux couleurs sont posées ensemble.</summary>
        public bool Paint(string roomId, Color walls, Color floor)
        {
            var state = FindState(roomId);

            if (state == null)
            {
                return false;
            }

            state.Paint(walls, floor);
            return true;
        }

        public bool RemoveDecor(string itemId)
        {
            for (var i = 0; i < _states.Count; i++)
            {
                if (_states[i].DecorItemIds.Remove(itemId))
                {
                    // La pose suit l'appartenance : laisser le repère derrière ferait
                    // réapparaître l'objet à son ancienne place au prochain chargement.
                    _states[i].PlacedDecor.RemoveAll(placed => placed.ItemId == itemId);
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
