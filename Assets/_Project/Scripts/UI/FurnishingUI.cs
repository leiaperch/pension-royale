using System;
using System.Collections.Generic;
using System.Text;
using PensionRoyale.Dogs;
using PensionRoyale.Rooms;
using PensionRoyale.Shop;
using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>
    /// L'écran d'aménagement : trois onglets, la décoration, les accessoires et
    /// l'agrandissement.
    ///
    /// Ce n'est pas une liste avec un bouton « Acheter », et ce n'est pas une scène à part.
    /// C'est un **mode plein écran posé sur la pension** : on garde sa vraie pièce, ses
    /// vrais murs, et on décore dedans. D'où la forme retenue — deux barres, une en haut et
    /// une en bas, et **tout le milieu de l'écran laissé au monde**. Un panneau centré
    /// aurait masqué exactement ce qu'on est en train d'aménager.
    ///
    /// Les barres portent une cible de clic opaque : <see cref="UIKit"/> pose ses images en
    /// <c>raycastTarget = false</c>, donc sans elle un tapotement sur le catalogue
    /// traverserait et irait aussi parler à la caméra.
    ///
    /// Aucun bouton n'est jamais simplement grisé : quand une action est impossible, il
    /// **dit pourquoi**, comme <see cref="ReceptionUI"/> le fait à l'accueil.
    /// </summary>
    public class FurnishingUI : MonoBehaviour
    {
        /// <summary>
        /// Une pièce aménageable : son identifiant côté règles, son repère côté scène, et
        /// l'afficheur qui la reconstruit. Le trio est câblé par le constructeur de scène,
        /// seul endroit où les trois existent en même temps.
        /// </summary>
        [Serializable]
        public class RoomEntry
        {
            public string roomId;
            public Transform anchor;
            public RoomFurnishing furnishing;
        }

        /// <summary>
        /// Agrandir est un onglet d'ici, et pas un écran à part : c'est le même geste que
        /// décorer — on regarde sa pension et on dépense pour l'améliorer — et c'est le
        /// seul endroit où la joueuse a déjà son argent et son prestige en tête.
        /// </summary>
        private enum Tab
        {
            Decoration,
            Accessoires,
            Agrandissement
        }

        [SerializeField] private PensionRunner runner;
        [SerializeField] private Menu.CameraRig cameraRig;
        [SerializeField] private Camera worldCamera;

        [SerializeField, Tooltip("Les pièces qu'on peut aménager. L'accueil et la salle de " +
                                 "bain n'en sont pas : ils n'ont pas de RoomDefinition, donc " +
                                 "pas d'état à modifier.")]
        private RoomEntry[] rooms = Array.Empty<RoomEntry>();

        /// <summary>
        /// La gamme mesurée sur la référence : bois chauds, crèmes, kakis. Aucune couleur
        /// vive — au-delà de 3 % de l'image, la référence n'en admet pas.
        /// </summary>
        private static readonly (string name, Color colour)[] WallPaints =
        {
            ("Crème", new Color(0.95f, 0.92f, 0.85f)),
            ("Lin", new Color(0.89f, 0.84f, 0.74f)),
            ("Sable", new Color(0.83f, 0.75f, 0.62f)),
            ("Kaki doux", new Color(0.72f, 0.72f, 0.58f)),
            ("Argile", new Color(0.79f, 0.68f, 0.58f)),
            ("Taupe", new Color(0.64f, 0.58f, 0.51f))
        };

        private static readonly (string name, Color colour)[] FloorPaints =
        {
            ("Chêne clair", new Color(0.80f, 0.68f, 0.52f)),
            ("Chêne moyen", new Color(0.68f, 0.55f, 0.40f)),
            ("Noyer", new Color(0.51f, 0.39f, 0.29f)),
            ("Paille", new Color(0.86f, 0.79f, 0.64f)),
            ("Terre cuite", new Color(0.72f, 0.54f, 0.44f)),
            ("Gris chaud", new Color(0.62f, 0.59f, 0.54f))
        };

        private RectTransform _panel;
        private RectTransform _topBar;
        private RectTransform _actionBar;
        private RectTransform _actionRow;
        private RectTransform _shelf;
        private RectTransform _shelfList;
        private Text _title;
        private Button _decorTab;
        private Button _accessoryTab;
        private Button _expandTab;

        private readonly List<GameObject> _cards = new List<GameObject>();
        private readonly List<GameObject> _actions = new List<GameObject>();

        private DecorGhost _ghost;
        private Tab _tab = Tab.Decoration;
        private bool _open;
        private bool _painting;

        /// <summary>Accessoire en cours d'essayage, jamais acheté tant qu'on n'a pas validé.</summary>
        private string _tryingOn;

        /// <summary>
        /// Le chien sur lequel l'essayage est en cours. Gardé à part de
        /// <see cref="PensionRunner.Selected"/> : la sélection suit la caméra et peut
        /// changer sous nos pieds, et il faut alors rhabiller **ce chien-là**, pas celui
        /// qu'on regarde maintenant.
        /// </summary>
        private DogView _dressed;

        private void Awake()
        {
            Build();

            _ghost = gameObject.AddComponent<DecorGhost>();
            _ghost.Configure(worldCamera != null ? worldCamera : Camera.main, cameraRig,
                new[] { _topBar, _actionBar, _shelf });
        }

        private void OnEnable()
        {
            if (runner != null)
            {
                runner.Changed += Refresh;
                runner.SelectionChanged += OnSelectionChanged;
            }
        }

        private void OnDisable()
        {
            if (runner != null)
            {
                runner.Changed -= Refresh;
                runner.SelectionChanged -= OnSelectionChanged;
            }
        }

        // ------------------------------------------------------------- ouverture

        private void Toggle()
        {
            _open = !_open;

            if (!_open)
            {
                Close();
                return;
            }

            _panel.gameObject.SetActive(true);

            // Les écrans du jeu s'effacent : aménager, c'est regarder la pièce. Le nom de
            // la pièce, les flèches, la file de l'accueil et la fiche du chien se
            // superposaient à ce qu'on est justement en train de composer.
            runner.SetFurnishing(true);
            Refresh();
        }

        /// <summary>
        /// Ferme l'écran et rend la main au jeu : plus de fantôme en cours, plus
        /// d'essayage sur le dos du chien, et la caméra qui réécoute le doigt. Sortir
        /// d'ici en laissant l'un des trois derrière soi laisse le jeu inutilisable.
        /// </summary>
        private void Close()
        {
            _open = false;
            _ghost.End();
            CancelTryOn();
            _painting = false;
            _panel.gameObject.SetActive(false);
            runner.SetFurnishing(false);

            if (cameraRig != null)
            {
                cameraRig.InputLocked = false;
            }
        }

        // ---------------------------------------------------------------- pièces

        /// <summary>
        /// La pièce qu'on regarde.
        ///
        /// Même critère que la sélection automatique du runner : l'ancrage le plus proche
        /// du point visé, à un peu plus d'une demi-pièce. On ne passe pas par le chien
        /// sélectionné — une pièce vide se décore aussi.
        /// </summary>
        private RoomEntry CurrentRoom()
        {
            var camera = worldCamera != null ? worldCamera : Camera.main;

            if (camera == null || rooms == null)
            {
                return null;
            }

            var looked = camera.transform.position + camera.transform.forward * 4f;
            looked.y = 0f;

            var bestDistance = 2.6f * 2.6f;
            RoomEntry best = null;

            for (var i = 0; i < rooms.Length; i++)
            {
                if (rooms[i] == null || rooms[i].anchor == null)
                {
                    continue;
                }

                var delta = rooms[i].anchor.position - looked;
                delta.y = 0f;

                if (delta.sqrMagnitude < bestDistance)
                {
                    bestDistance = delta.sqrMagnitude;
                    best = rooms[i];
                }
            }

            return best;
        }

        private string RoomLabel(RoomEntry room)
        {
            var definition = room != null ? runner.Game.Rooms.GetDefinition(room.roomId) : null;
            return definition != null ? definition.DisplayName : room?.roomId ?? "—";
        }

        // ------------------------------------------------------------------ pose

        /// <summary>
        /// Prend un objet en main. Un objet déjà posé est **repris** : son exemplaire
        /// s'éteint le temps du geste, et la validation le déplace au lieu de le poser une
        /// seconde fois.
        /// </summary>
        private void StartPose(string itemId)
        {
            var room = CurrentRoom();
            var item = runner.Game.Shop.Get(itemId);

            if (room == null || item == null || item.Prefab == null)
            {
                return;
            }

            var placed = FindPlaced(runner.Game.Rooms.FindState(room.roomId), itemId);
            var existing = placed != null ? FindInstance(room, itemId) : null;

            // Un objet qu'on pose pour la première fois arrive devant l'ancrage, côté
            // couloir : c'est la moitié de la pièce que la caméra voit le mieux, donc là
            // où on comprend tout de suite qu'il y a quelque chose à déplacer.
            var start = placed != null ? placed.LocalPosition : new Vector3(0f, 0f, 0.6f);
            var rotation = placed != null ? placed.RotationY : 0f;

            _ghost.Begin(item.Prefab, room.anchor, itemId, start, rotation, existing);
            Refresh();
        }

        /// <summary>Où cet objet est posé dans cette pièce, ou null s'il n'y est pas.</summary>
        private static PlacedDecor FindPlaced(RoomState state, string itemId)
        {
            if (state == null)
            {
                return null;
            }

            for (var i = 0; i < state.PlacedDecor.Count; i++)
            {
                if (state.PlacedDecor[i].ItemId == itemId)
                {
                    return state.PlacedDecor[i];
                }
            }

            return null;
        }

        private void ConfirmPose()
        {
            var room = CurrentRoom();
            var itemId = _ghost.ItemId;

            if (room == null || string.IsNullOrEmpty(itemId))
            {
                _ghost.End();
                Refresh();
                return;
            }

            var position = _ghost.LocalPosition;
            var rotation = _ghost.RotationY;
            var moving = _ghost.IsMoving;

            _ghost.End();

            if (moving)
            {
                runner.MoveDecor(room.roomId, itemId, position, rotation);
            }
            else
            {
                runner.PlaceDecorAt(room.roomId, itemId, position, rotation);
            }

            // Reposer un meuble exactement où il était ne change pas l'empreinte de la
            // pièce, donc l'afficheur ne reconstruit rien : on le lui demande, sinon
            // l'objet resterait éteint par la reprise.
            if (room.furnishing != null)
            {
                room.furnishing.Refresh();
            }

            Refresh();
        }

        // ------------------------------------------------------------- essayage

        /// <summary>
        /// Montre l'accessoire sur le chien sans rien débiter. L'emplacement est libéré au
        /// passage : un gilet essayé par-dessus un autre gilet donnerait deux maillages
        /// cousus sur le même corps, qui se traversent.
        /// </summary>
        private void TryOn(string accessoryId)
        {
            var view = runner.Selected;
            var item = runner.Game.Accessories.Get(accessoryId);

            if (view == null || !view.IsBound || item == null)
            {
                return;
            }

            CancelTryOn();

            var meshes = new List<string>();

            foreach (var wornId in view.Instance.AccessoryIds)
            {
                var worn = runner.Game.Accessories.Get(wornId);

                if (worn == null || worn.Slot == item.Slot)
                {
                    continue;
                }

                var mesh = worn.ResolveMeshName(view.Breed);

                if (!string.IsNullOrEmpty(mesh))
                {
                    meshes.Add(mesh);
                }
            }

            var preview = item.ResolveMeshName(view.Breed);

            if (string.IsNullOrEmpty(preview))
            {
                return;
            }

            meshes.Add(preview);
            view.ShowAccessories(meshes);

            _tryingOn = accessoryId;
            _dressed = view;
            Refresh();
        }

        /// <summary>
        /// Remet le chien dans l'état enregistré. Un essayage n'est pas un achat : sortir
        /// de l'écran sans acheter doit tout reprendre, y compris si la caméra a changé de
        /// chien entre-temps.
        /// </summary>
        private void CancelTryOn()
        {
            if (_dressed != null && _dressed.IsBound)
            {
                _dressed.ShowAccessories(
                    runner.Game.Accessories.ResolveWornMeshes(_dressed.Instance, _dressed.Breed));
            }

            _tryingOn = null;
            _dressed = null;
        }

        private void BuyTriedOn()
        {
            var accessoryId = _tryingOn;

            // L'achat rhabille le chien lui-même, par le runner : on abandonne l'essayage
            // avant, sinon on lui reprendrait aussitôt ce qu'il vient d'acheter.
            _tryingOn = null;
            _dressed = null;

            runner.BuyAndWearAccessory(accessoryId);
            Refresh();
        }

        private void OnSelectionChanged(DogView view)
        {
            // Changer de chien pendant un essayage laisserait le précédent habillé d'un
            // accessoire qu'il ne possède pas.
            if (_tryingOn != null && view != _dressed)
            {
                CancelTryOn();
            }

            if (_open)
            {
                Refresh();
            }
        }

        // ------------------------------------------------------------ affichage

        private void Refresh()
        {
            if (!_open || runner == null || runner.Game == null)
            {
                return;
            }

            ClearRows(_cards);
            ClearRows(_actions);

            var room = CurrentRoom();

            if (_ghost.IsPosing)
            {
                // Le catalogue s'efface pendant la pose : il occupe le bas de l'écran,
                // c'est-à-dire exactement la zone où l'on traîne le meuble.
                _shelf.gameObject.SetActive(false);
                _title.text = $"POSER · {RoomLabel(room)}".ToUpperInvariant();
                BuildPoseActions();
                return;
            }

            _shelf.gameObject.SetActive(true);

            if (_tab == Tab.Decoration)
            {
                _title.text = RoomLabel(room).ToUpperInvariant();
                BuildDecorActions();

                if (_painting)
                {
                    BuildPaintCards(room);
                }
                else
                {
                    BuildDecorCards(room);
                }

                return;
            }

            if (_tab == Tab.Agrandissement)
            {
                // Pas de nom de pièce ici : on n'agrandit pas celle qu'on regarde, on
                // ouvre celle qu'on veut, où qu'elle soit dans la pension.
                _title.text = "AGRANDIR";
                var offers = RoomUnlockOffer.Collect(runner.Game.Rooms, runner.Game.Prestige,
                    runner.Game.Wallet.Coins);

                BuildExpansionActions(offers);
                BuildExpansionCards(offers);
                return;
            }

            _title.text = runner.Selected != null && runner.Selected.IsBound
                ? runner.Selected.Instance.DisplayName.ToUpperInvariant()
                : "";

            BuildAccessoryActions();
            BuildAccessoryCards();
        }

        private void ClearRows(List<GameObject> rows)
        {
            foreach (var row in rows)
            {
                Destroy(row);
            }

            rows.Clear();
        }

        // --- barre d'action ---

        private void BuildPoseActions()
        {
            _actions.Add(Note("Traîne l'objet du doigt, tourne-le, puis valide."));

            _actions.Add(UIKit.PillButton(_actionRow, "Tourner", new Vector2(190f, 60f),
                UIKit.Teal, UIKit.TealDark, Color.white, () => _ghost.Turn(45f)).gameObject);

            _actions.Add(UIKit.PillButton(_actionRow, "Annuler", new Vector2(180f, 60f),
                UIKit.Coral, new Color(0.62f, 0.2f, 0.1f), Color.white, () =>
                {
                    _ghost.End();
                    Refresh();
                }).gameObject);

            // L'unique action en or de l'écran, dans ce mode : ce qu'on est venu faire.
            _actions.Add(UIKit.PillButton(_actionRow, "Valider", new Vector2(220f, 60f),
                UIKit.Gold, UIKit.GoldDark, UIKit.Ink, ConfirmPose).gameObject);
        }

        private void BuildDecorActions()
        {
            _actions.Add(Note(_painting
                ? "Choisis une teinte pour les murs ou pour le sol."
                : "Achète un objet, puis pose-le où tu veux dans la pièce."));

            _actions.Add(UIKit.PillButton(_actionRow, _painting ? "Objets" : "Peinture",
                new Vector2(200f, 60f), UIKit.Teal, UIKit.TealDark, Color.white, () =>
                {
                    _painting = !_painting;
                    Refresh();
                }).gameObject);
        }

        private void BuildAccessoryActions()
        {
            if (_tryingOn == null)
            {
                _actions.Add(Note(runner.Selected != null && runner.Selected.IsBound
                    ? "Essaie un accessoire avant de l'acheter."
                    : "Approche-toi d'un box : il faut un chien à habiller."));

                return;
            }

            var item = runner.Game.Accessories.Get(_tryingOn);
            var owned = runner.Game.Save.Inventory.Owns(_tryingOn);
            _actions.Add(Note($"À l'essai : {item.DisplayName}"));

            _actions.Add(UIKit.PillButton(_actionRow, "Retirer", new Vector2(180f, 60f),
                UIKit.Coral, new Color(0.62f, 0.2f, 0.1f), Color.white, () =>
                {
                    CancelTryOn();
                    Refresh();
                }).gameObject);

            var check = runner.Game.Accessories.CanBuy(_tryingOn, runner.Game.Wallet,
                runner.Game.Save.Inventory);

            if (owned || check == PurchaseResult.Ok)
            {
                _actions.Add(UIKit.PillButton(_actionRow,
                    owned ? "Le lui mettre" : $"Acheter · {item.Price}",
                    new Vector2(300f, 60f), UIKit.Gold, UIKit.GoldDark, UIKit.Ink,
                    BuyTriedOn).gameObject);

                return;
            }

            var reason = UIKit.Label(_actionRow, Explain(check), 20, UIKit.Coral,
                TextAnchor.MiddleCenter);
            reason.rectTransform.sizeDelta = new Vector2(300f, 60f);
            _actions.Add(reason.gameObject);
        }

        /// <summary>
        /// La phrase qui manquait le plus. Le prestige ne monte qu'en posant des
        /// décorations dans les pièces : rien dans le jeu ne le dit, et une joueuse qui
        /// voit « prestige 10 requis » suppose naturellement qu'il suffit d'attendre ou de
        /// faire tourner des séjours. Elle attendrait pour toujours.
        /// </summary>
        private void BuildExpansionActions(List<RoomUnlockOffer> offers)
        {
            if (offers.Count == 0)
            {
                _actions.Add(Note("Toute la pension est ouverte. Il n'y a plus rien à agrandir."));
                return;
            }

            _actions.Add(Note(RoomUnlockOffer.AnyWaitsOnPrestige(offers)
                ? "Le prestige ne monte qu'en posant des décorations dans les pièces."
                : "Ouvre une pièce : elle accueillera un chien de plus."));
        }

        private void BuildExpansionCards(List<RoomUnlockOffer> offers)
        {
            for (var i = 0; i < offers.Count; i++)
            {
                var offer = offers[i];
                var definition = offer.Definition;

                var kind = definition.Kind == RoomKind.Chenil
                    ? "Chenil, pour tes résidents"
                    : "Pension, pour tes clients";

                var price = definition.UnlockPrice > 0
                    ? $"{definition.UnlockPrice} pièces"
                    : "Gratuite";

                var content = BuildCard(definition.DisplayName,
                    $"{kind}\n{definition.Capacity} place" +
                    (definition.Capacity > 1 ? "s" : "") + $" · {price}");

                if (!offer.Affordable)
                {
                    AddCardReason(content, offer.Refusal);
                    continue;
                }

                // Bouton turquoise comme les achats du catalogue, et non doré : l'or reste
                // l'action unique de la barre du bas, et une liste de six pastilles dorées
                // ne désignerait plus rien.
                var roomId = offer.RoomId;

                AddCardButton(content,
                    definition.UnlockPrice > 0 ? $"Ouvrir · {definition.UnlockPrice}" : "Ouvrir",
                    UIKit.Teal, UIKit.TealDark, Color.white, () => Unlock(roomId));
            }
        }

        /// <summary>
        /// Ouvre une pièce et le fait voir tout de suite.
        ///
        /// <see cref="PensionRunner"/> n'a pas de passe-plat pour le déblocage : sa
        /// sauvegarde est publique, mais son évènement <c>Changed</c> ne l'est pas. On
        /// réveille donc à la main l'afficheur de la pièce concernée, seul à dépendre du
        /// verrou — même geste que <see cref="ConfirmPose"/>. Le bandeau des pièces, lui,
        /// se met à jour tout seul : il écoute la bourse, que le débit fait bouger.
        /// </summary>
        private void Unlock(string roomId)
        {
            if (!runner.Game.UnlockRoom(roomId))
            {
                // Le refus s'entend. Sans lui, taper une chambre qu'on ne peut pas encore
                // ouvrir ne produit rien du tout, et on tape trois fois avant de
                // comprendre que ce n'est pas le doigt qui a raté.
                Audio.GameAudio.Play(Audio.GameSound.Refus);
                return;
            }

            Audio.GameAudio.Play(Audio.GameSound.Pieces);
            runner.Save();

            for (var i = 0; i < rooms.Length; i++)
            {
                if (rooms[i] != null && rooms[i].roomId == roomId && rooms[i].furnishing != null)
                {
                    rooms[i].furnishing.Refresh();
                }
            }

            Refresh();
        }

        private GameObject Note(string content)
        {
            var note = UIKit.Label(_actionRow, content, 22, UIKit.Cream,
                TextAnchor.MiddleLeft, FontStyle.Normal);
            note.rectTransform.sizeDelta = new Vector2(760f, 60f);
            return note.gameObject;
        }

        // --- catalogue ---

        private void BuildDecorCards(RoomEntry room)
        {
            var state = room != null ? runner.Game.Rooms.FindState(room.roomId) : null;
            var shelf = runner.Game.Shop.GetShelf(runner.Game.Prestige);

            foreach (var item in shelf)
            {
                var itemId = item.ItemId;
                var owned = runner.Game.Save.Inventory.Owns(itemId);
                var content = BuildCard($"{item.DisplayName}", DescribeEffect(item));

                if (!owned)
                {
                    var check = runner.Game.Shop.CanBuy(itemId, runner.Game.Wallet,
                        runner.Game.Save.Inventory, runner.Game.Prestige);

                    if (check == PurchaseResult.Ok)
                    {
                        AddCardButton(content, $"Acheter · {item.Price}", UIKit.Teal,
                            UIKit.TealDark, Color.white, () => runner.BuyDecor(itemId));
                    }
                    else
                    {
                        AddCardReason(content, Explain(check));
                    }

                    continue;
                }

                if (state == null)
                {
                    AddCardReason(content, "Pas dans\nune pièce");
                    continue;
                }

                var here = FindPlaced(state, itemId) != null;
                AddCardButton(content, here ? "Déplacer" : "Poser ici", UIKit.Teal,
                    UIKit.TealDark, Color.white, () => StartPose(itemId));
            }
        }

        private void BuildPaintCards(RoomEntry room)
        {
            var state = room != null ? runner.Game.Rooms.FindState(room.roomId) : null;

            if (state == null)
            {
                return;
            }

            for (var i = 0; i < WallPaints.Length; i++)
            {
                var wall = WallPaints[i];
                var floor = FloorPaints[i];
                var content = BuildCard(wall.name, $"Sol : {floor.name}");

                // Deux pastilles de couleur dans la fiche : la teinte se juge à l'œil, pas
                // sur son nom. « Kaki doux » et « Taupe » ne se distinguent pas autrement.
                Swatch(content, wall.colour, 0f);
                Swatch(content, floor.colour, 92f);

                var wallColour = wall.colour;
                var floorColour = floor.colour;
                var roomId = room.roomId;

                AddCardButton(content, "Murs", UIKit.Teal, UIKit.TealDark, Color.white,
                    () => runner.PaintRoom(roomId, wallColour, CurrentFloor(roomId)),
                    -78f, 130f);

                AddCardButton(content, "Sol", UIKit.Teal, UIKit.TealDark, Color.white,
                    () => runner.PaintRoom(roomId, CurrentWall(roomId), floorColour),
                    78f, 130f);
            }
        }

        /// <summary>
        /// La couleur de sol en place, ou la première de la gamme si la pièce n'a jamais
        /// été repeinte. <see cref="PensionRooms.Paint"/> pose les deux couleurs ensemble :
        /// repeindre un mur sans relire le sol le remettrait à zéro.
        /// </summary>
        private Color CurrentFloor(string roomId)
        {
            var state = runner.Game.Rooms.FindState(roomId);
            return state != null && state.HasFloorColour ? state.FloorColour : FloorPaints[0].colour;
        }

        private Color CurrentWall(string roomId)
        {
            var state = runner.Game.Rooms.FindState(roomId);
            return state != null && state.HasWallColour ? state.WallColour : WallPaints[0].colour;
        }

        private void BuildAccessoryCards()
        {
            var view = runner.Selected;

            if (view == null || !view.IsBound)
            {
                return;
            }

            foreach (var item in runner.Game.Accessories.GetShelf(view.Breed))
            {
                var accessoryId = item.AccessoryId;
                var worn = view.Instance.AccessoryIds.Contains(accessoryId);
                var owned = runner.Game.Save.Inventory.Owns(accessoryId);

                var content = BuildCard(item.DisplayName,
                    owned ? "Déjà à toi"
                          : $"{item.Price} pièces");

                if (worn)
                {
                    AddCardButton(content, "L'enlever", UIKit.Teal, UIKit.TealDark, Color.white,
                        () => runner.RemoveAccessory(accessoryId));

                    continue;
                }

                AddCardButton(content, "Essayer", UIKit.Teal, UIKit.TealDark, Color.white,
                    () => TryOn(accessoryId));
            }
        }

        /// <summary>L'exemplaire déjà instancié d'une décoration posée. Il est nommé d'après
        /// son identifiant par <see cref="RoomFurnishing"/>, sous « Décorations ».</summary>
        private static GameObject FindInstance(RoomEntry room, string itemId)
        {
            var root = room.anchor.Find("Décorations");
            var found = root != null ? root.Find(itemId) : null;
            return found != null ? found.gameObject : null;
        }

        // ------------------------------------------------------------ fabrique

        private RectTransform BuildCard(string title, string subtitle)
        {
            var content = UIKit.Surface(_shelfList, $"Fiche {title}", new Vector2(300f, 250f),
                UIKit.Cream, new Color(0.72f, 0.66f, 0.55f), 4f, false);

            var name = UIKit.Label(content, title, 24, UIKit.Ink, TextAnchor.UpperLeft);
            name.rectTransform.anchorMin = new Vector2(0f, 1f);
            name.rectTransform.anchorMax = new Vector2(1f, 1f);
            name.rectTransform.pivot = new Vector2(0.5f, 1f);
            name.rectTransform.sizeDelta = new Vector2(0f, 58f);
            name.rectTransform.anchoredPosition = Vector2.zero;

            var detail = UIKit.Label(content, subtitle, 16, new Color(0.45f, 0.42f, 0.36f),
                TextAnchor.UpperLeft, FontStyle.Normal);
            detail.rectTransform.anchorMin = new Vector2(0f, 1f);
            detail.rectTransform.anchorMax = new Vector2(1f, 1f);
            detail.rectTransform.pivot = new Vector2(0.5f, 1f);
            detail.rectTransform.sizeDelta = new Vector2(0f, 84f);
            detail.rectTransform.anchoredPosition = new Vector2(0f, -60f);

            _cards.Add(content.parent.gameObject);
            return content;
        }

        private static void Swatch(RectTransform card, Color colour, float offsetX)
        {
            var swatch = UIKit.Surface(card, "Teinte", new Vector2(84f, 48f), colour,
                colour * 0.75f, 3f, false);
            var rect = swatch.parent.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(offsetX - 46f, 76f);
        }

        /// <param name="offsetX">Décalage horizontal, pour les fiches qui portent deux
        /// actions côte à côte. Zéro centre le bouton sur toute la largeur.</param>
        private void AddCardButton(RectTransform card, string label, Color fill, Color shadow,
            Color textColour, UnityEngine.Events.UnityAction action,
            float offsetX = 0f, float width = 250f)
        {
            var button = UIKit.PillButton(card, label, new Vector2(width, 56f),
                fill, shadow, textColour, action);

            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(offsetX, 8f);
        }

        private static void AddCardReason(RectTransform card, string reason)
        {
            var text = UIKit.Label(card, reason, 17, UIKit.Coral, TextAnchor.MiddleCenter);
            text.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            text.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            text.rectTransform.pivot = new Vector2(0.5f, 0f);
            text.rectTransform.sizeDelta = new Vector2(250f, 56f);
            text.rectTransform.anchoredPosition = new Vector2(0f, 8f);
        }

        private static string Explain(PurchaseResult result)
        {
            switch (result)
            {
                case PurchaseResult.AlreadyOwned:   return "Déjà possédé";
                case PurchaseResult.NotEnoughCoins: return "Pas assez\nde pièces";
                case PurchaseResult.PrestigeTooLow: return "Prestige\ninsuffisant";
                case PurchaseResult.NotForSale:     return "Hors\ncommerce";
                default:                            return "Indisponible";
            }
        }

        /// <summary>Traduit l'effet d'un objet : le prestige qu'il apporte, puis le confort
        /// qu'il offre besoin par besoin.</summary>
        private static string DescribeEffect(DecorItem item)
        {
            var builder = new StringBuilder();

            // Aucun prestige annoncé sur un accessoire : il n'en donne pas.
            // RoomComfort.GetTotalPrestige ne somme que les décorations posées dans les
            // pièces, et l'écran promettait des points qui n'arrivaient jamais.

            var comfort = item.Comfort;

            for (var i = 0; i < comfort.Length; i++)
            {
                if (builder.Length > 0)
                {
                    builder.Append(" · ");
                }

                var percent = Mathf.RoundToInt(Mathf.Abs(1f - comfort[i].decayMultiplier) * 100f);
                var sign = comfort[i].decayMultiplier < 1f ? "ralentit" : "accélère";
                builder.Append($"{NeedLabel(comfort[i].need)} {sign} de {percent}%");
            }

            return builder.Length > 0 ? builder.ToString() : "Décoratif";
        }

        private static string NeedLabel(NeedType need)
        {
            switch (need)
            {
                case NeedType.Cleanliness: return "Propreté";
                case NeedType.Hunger:      return "Faim";
                case NeedType.Play:        return "Jeu";
                case NeedType.Grooming:    return "Toilettage";
                default:                   return need.ToString();
            }
        }

        // ------------------------------------------------------------ montage

        private void Build()
        {
            var canvas = GetComponentInParent<Canvas>();
            var parent = canvas != null ? canvas.transform : transform;

            var toggle = UIKit.PillButton(parent, "Boutique", new Vector2(200f, 72f),
                UIKit.Teal, UIKit.TealDark, Color.white, Toggle);
            var toggleRect = toggle.GetComponent<RectTransform>();
            toggleRect.anchorMin = new Vector2(1f, 0f);
            toggleRect.anchorMax = new Vector2(1f, 0f);
            toggleRect.pivot = new Vector2(1f, 0f);
            toggleRect.anchoredPosition = new Vector2(-32f, 32f);

            _panel = UIKit.Rect(parent, "Aménagement", Vector2.zero);
            _panel.anchorMin = Vector2.zero;
            _panel.anchorMax = Vector2.one;
            _panel.offsetMin = Vector2.zero;
            _panel.offsetMax = Vector2.zero;

            BuildTopBar();
            BuildActionBar();
            BuildShelf();

            _panel.gameObject.SetActive(false);
        }

        private void BuildTopBar()
        {
            // 1180 et non 1560 : le bandeau pièces/prestige reste affiché pendant qu'on
            // aménage — on achète, donc on doit voir son argent — et il occupe les 320
            // unités du coin haut droit, soit tout ce qui dépasse 600 du centre. Une barre
            // plus large passe dessous.
            var content = UIKit.Surface(_panel, "Barre", new Vector2(1180f, 104f),
                UIKit.Teal, UIKit.TealDark);

            _topBar = content.parent.GetComponent<RectTransform>();
            _topBar.anchorMin = new Vector2(0.5f, 1f);
            _topBar.anchorMax = new Vector2(0.5f, 1f);
            _topBar.pivot = new Vector2(0.5f, 1f);
            _topBar.anchoredPosition = new Vector2(0f, -24f);
            Block(_topBar);

            // La sortie est à gauche, pas à droite : à droite elle disparaissait sous le
            // bandeau des pièces, et un écran plein dont on ne voit pas la sortie est un
            // piège. C'est aussi le coin que la pastille d'accueil libère en aménagement.
            var close = UIKit.PillButton(content, "Terminer", new Vector2(200f, 64f),
                UIKit.Coral, new Color(0.62f, 0.2f, 0.1f), Color.white, Toggle);
            var closeRect = close.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(0f, 0.5f);
            closeRect.anchorMax = new Vector2(0f, 0.5f);
            closeRect.pivot = new Vector2(0f, 0.5f);
            closeRect.anchoredPosition = new Vector2(8f, 0f);

            // Le titre tient dans les 262 unités laissées entre la sortie et le premier
            // onglet. Il ne porte donc plus que la pièce ou le chien : le mode, les deux
            // onglets le disent déjà.
            _title = UIKit.Label(content, "", 22, Color.white, TextAnchor.MiddleCenter);
            _title.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _title.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _title.rectTransform.sizeDelta = new Vector2(250f, 64f);
            _title.rectTransform.anchoredPosition = new Vector2(-251f, 0f);

            // Trois onglets de 220 et non deux de 280, et la largeur est comptée : le
            // contenu de la barre s'arrête à 579 du centre, et le troisième onglet posé à
            // 446 finit à 556. Les garder à 280 l'aurait fait passer sous le bandeau des
            // pièces, dans le coin haut droit.
            _decorTab = UIKit.PillButton(content, "Décoration", new Vector2(220f, 64f),
                UIKit.TealLight, UIKit.TealDark, UIKit.Ink, () => SelectTab(Tab.Decoration));
            PlaceTab(_decorTab, -10f);

            _accessoryTab = UIKit.PillButton(content, "Accessoires", new Vector2(220f, 64f),
                UIKit.TealLight, UIKit.TealDark, UIKit.Ink, () => SelectTab(Tab.Accessoires));
            PlaceTab(_accessoryTab, 218f);

            _expandTab = UIKit.PillButton(content, "Agrandir", new Vector2(220f, 64f),
                UIKit.TealLight, UIKit.TealDark, UIKit.Ink, () => SelectTab(Tab.Agrandissement));
            PlaceTab(_expandTab, 446f);

            PaintTabs();
        }

        private static void PlaceTab(Button tab, float x)
        {
            var rect = tab.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, 0f);
        }

        private void SelectTab(Tab tab)
        {
            if (_tab == tab)
            {
                return;
            }

            // Quitter l'onglet abandonne ce qui y était en cours : un fantôme laissé
            // derrière soi resterait posé dans la pièce sans qu'aucun bouton ne le valide.
            _ghost.End();
            CancelTryOn();

            _tab = tab;
            PaintTabs();
            Refresh();
        }

        /// <summary>
        /// L'onglet actif s'éclaircit, l'autre s'assombrit. Sans ce contraste rien ne dit
        /// où l'on est, et deux pastilles identiques se lisent comme deux boutons.
        /// </summary>
        private void PaintTabs()
        {
            TintPill(_decorTab, _tab == Tab.Decoration);
            TintPill(_accessoryTab, _tab == Tab.Accessoires);
            TintPill(_expandTab, _tab == Tab.Agrandissement);
        }

        private static void TintPill(Button pill, bool active)
        {
            if (pill == null)
            {
                return;
            }

            var fill = pill.transform.Find("Fond");

            if (fill != null && fill.TryGetComponent<Image>(out var image))
            {
                image.color = active ? UIKit.Cream : UIKit.TealDark;
            }

            var text = pill.GetComponentInChildren<Text>();

            if (text != null)
            {
                text.color = active ? UIKit.Ink : Color.white;
            }
        }

        private void BuildActionBar()
        {
            var content = UIKit.Surface(_panel, "Actions", new Vector2(1560f, 92f),
                UIKit.TealDark, new Color(0.05f, 0.32f, 0.36f));

            _actionBar = content.parent.GetComponent<RectTransform>();
            _actionBar.anchorMin = new Vector2(0.5f, 0f);
            _actionBar.anchorMax = new Vector2(0.5f, 0f);
            _actionBar.pivot = new Vector2(0.5f, 0f);
            _actionBar.anchoredPosition = new Vector2(0f, 316f);
            Block(_actionBar);

            _actionRow = UIKit.Rect(content, "Ligne", Vector2.zero);
            _actionRow.anchorMin = Vector2.zero;
            _actionRow.anchorMax = Vector2.one;
            _actionRow.offsetMin = Vector2.zero;
            _actionRow.offsetMax = Vector2.zero;

            var layout = _actionRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 14f;
            layout.childForceExpandWidth = false;
            layout.childControlWidth = false;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = false;
            layout.childAlignment = TextAnchor.MiddleLeft;
        }

        private void BuildShelf()
        {
            var content = UIKit.Surface(_panel, "Catalogue", new Vector2(1720f, 296f),
                UIKit.Teal, UIKit.TealDark);

            _shelf = content.parent.GetComponent<RectTransform>();
            _shelf.anchorMin = new Vector2(0.5f, 0f);
            _shelf.anchorMax = new Vector2(0.5f, 0f);
            _shelf.pivot = new Vector2(0.5f, 0f);
            _shelf.anchoredPosition = new Vector2(0f, 16f);
            Block(_shelf);

            // La cible de clic du défilement doit être **sur** le ScrollRect ou sous lui :
            // posée sur la racine de la surface, qui en est l'ancêtre, l'évènement de
            // glissé remonte au-dessus du ScrollRect et le catalogue ne défile jamais.
            Block(content);

            var scroll = content.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = true;
            scroll.vertical = false;

            var viewport = UIKit.Rect(content, "Fenêtre", Vector2.zero);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;
            viewport.gameObject.AddComponent<RectMask2D>();

            _shelfList = UIKit.Rect(viewport, "Liste", Vector2.zero);
            _shelfList.anchorMin = new Vector2(0f, 0f);
            _shelfList.anchorMax = new Vector2(0f, 1f);
            _shelfList.pivot = new Vector2(0f, 0.5f);
            _shelfList.anchoredPosition = Vector2.zero;

            var layout = _shelfList.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 14f;
            layout.padding = new RectOffset(6, 6, 6, 6);
            layout.childForceExpandWidth = false;
            layout.childControlWidth = false;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = false;
            layout.childAlignment = TextAnchor.MiddleLeft;

            var fitter = _shelfList.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = _shelfList;
        }

        /// <summary>
        /// Rend une barre opaque au doigt. Les images de <see cref="UIKit"/> ne sont pas
        /// des cibles de clic : sans ce bloqueur, un tapotement sur le catalogue traverse
        /// jusqu'à la caméra, qui le prend pour une sélection dans la pièce.
        /// </summary>
        private static void Block(RectTransform bar)
        {
            var blocker = bar.gameObject.AddComponent<Image>();
            blocker.color = Color.clear;
            blocker.raycastTarget = true;
        }
    }
}
