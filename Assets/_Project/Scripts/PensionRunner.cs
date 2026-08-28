using System;
using System.Collections;
using System.Collections.Generic;
using PensionRoyale.Core;
using PensionRoyale.Dogs;
using PensionRoyale.Menu;
using PensionRoyale.Rooms;
using PensionRoyale.Saves;
using PensionRoyale.Shop;
using PensionRoyale.Stays;
using UnityEngine;

namespace PensionRoyale
{
    /// <summary>
    /// Fait vivre <see cref="PensionGame"/> dans une scène : charge la partie, la fait
    /// avancer, maintient les chiens visibles en accord avec les données, et sauvegarde.
    ///
    /// C'est la seule classe qui connaît à la fois les règles et la scène. Tout le reste
    /// est soit de la logique pure, soit de l'affichage.
    /// </summary>
    public class PensionRunner : MonoBehaviour
    {
        [Header("Catalogues")]
        [SerializeField] private BreedDatabase breeds;
        [SerializeField] private TraitTable traits;
        [SerializeField] private NeedSettings needSettings;
        [SerializeField] private RoomDefinition[] roomDefinitions;
        [SerializeField] private DecorItem[] decorItems;

        [SerializeField, Tooltip("Accessoires à porter. Générés par « Pension Royale > " +
                                 "Générer les accessoires ».")]
        private DogAccessory[] accessories;

        [Header("Scène")]
        [SerializeField] private DogPool pool;
        [SerializeField] private CameraRig cameraRig;

        [SerializeField, Tooltip("Un point d'ancrage par chambre, dans le même ordre que " +
                                 "les définitions. Le chien s'y tient.")]
        private Transform[] roomAnchors;

        [SerializeField, Tooltip("Où se tient le chien qu'on a sorti au jardin.")]
        private Transform gardenAnchor;

        [Header("Sauvegarde")]
        [SerializeField, Tooltip("Vide = chemin par défaut. Utile pour tester sans écraser sa partie.")]
        private string saveFileName = "";

        public PensionGame Game { get; private set; }

        /// <summary>
        /// Gain hors ligne calculé au démarrage de cette session, en attente d'être
        /// encaissé. Total nul tant qu'il n'y a rien à montrer (partie neuve, pension vide
        /// durant l'absence, ou horloge reculée) : voir <see cref="HasPendingOfflineEarnings"/>.
        /// </summary>
        public Economy.OfflineEarningsResult PendingOfflineEarnings { get; private set; }

        /// <summary>Vrai tant que le gain hors ligne calculé au démarrage n'a pas été encaissé.</summary>
        public bool HasPendingOfflineEarnings => PendingOfflineEarnings.total > 0;

        /// <summary>Chien actuellement sélectionné, null si aucun.</summary>
        public DogView Selected { get; private set; }

        public event Action<DogView> SelectionChanged;
        public event Action Changed;

        /// <summary>
        /// Vrai pendant qu'on aménage une pièce. Les écrans du jeu s'effacent alors :
        /// aménager, c'est regarder la pièce, et le nom de la pièce, les flèches, la file
        /// de l'accueil et la fiche du chien n'ont plus rien à y faire.
        /// </summary>
        public bool IsFurnishing { get; private set; }

        /// <summary>
        /// Le doigt s'est posé sur un chien. Distinct de <see cref="SelectionChanged"/>,
        /// qui ne dit pas d'où vient la sélection et se tait quand le chien était déjà
        /// celui de la pièce — c'est-à-dire presque toujours.
        /// </summary>
        public event Action<DogView> DogTapped;

        /// <summary>Vrai pendant que la fiche du chien est dépliée.</summary>
        public bool IsSheetOpen { get; private set; }

        /// <summary>Levé quand un écran s'ouvre ou se ferme par-dessus le jeu.</summary>
        public event Action ModeChanged;

        public void SetFurnishing(bool furnishing)
        {
            if (IsFurnishing == furnishing)
            {
                return;
            }

            IsFurnishing = furnishing;
            ModeChanged?.Invoke();
        }

        public void SetSheetOpen(bool open)
        {
            if (IsSheetOpen == open)
            {
                return;
            }

            IsSheetOpen = open;
            ModeChanged?.Invoke();
        }

        private readonly Dictionary<string, DogView> _views = new Dictionary<string, DogView>();
        private readonly IGameClock _clock = new SystemGameClock();
        private readonly Interactions.BrushStrokes _brush = new Interactions.BrushStrokes();

        /// <summary>Objets remplis qui attendent qu'un chien entre dans leur chambre.</summary>
        private readonly List<Interactions.RoomFixture> _waitingFixtures =
            new List<Interactions.RoomFixture>();

        private float _nextServe;
        private string _brushedDogId;

        /// <summary>Quand le prochain coup de brosse aura le droit de s'entendre.</summary>
        private float _nextBrushSound;
        private string SavePath => string.IsNullOrEmpty(saveFileName)
            ? SaveSystem.DefaultPath
            : System.IO.Path.Combine(Application.persistentDataPath, saveFileName);

        private void Awake()
        {
            var save = SaveSystem.Load(SavePath) ?? new SaveGame();
            Game = new PensionGame(save, breeds, traits, needSettings, roomDefinitions,
                decorItems, accessories);

            // Avant tout le reste : EnsureFirstArrival et EnsureStarterResident ne touchent
            // pas au nombre de pensionnaires en séjour, mais mieux vaut mesurer l'absence
            // avant qu'une autre logique de démarrage n'ait la moindre chance d'y toucher.
            PendingOfflineEarnings = Game.ComputeOfflineEarnings(_clock.UtcNow);

            if (cameraRig != null)
            {
                cameraRig.Tapped += OnTapped;
                cameraRig.DoubleTapped += OnDoubleTapped;
            }
        }

        private void Start()
        {
            Game.EnsureFirstArrival(_clock.UtcNow);
            Game.EnsureStarterResident(_clock.UtcNow);
            Game.Tick(_clock.UtcNow);
            ConsumeBathResult();
            ConsumeBreedingResult();
            ConsumeAgilityResult();
            SyncViews();
        }

        private void OnDestroy()
        {
            if (cameraRig != null)
            {
                cameraRig.Tapped -= OnTapped;
                cameraRig.DoubleTapped -= OnDoubleTapped;
            }
        }

        private void Update()
        {
            Game.Tick(_clock.UtcNow);

            if (Time.time >= _nextServe)
            {
                _nextServe = Time.time + 1f;
                ServeWaitingFixtures();
                FollowCameraSelection();

                // Les portées naissent ici, une fois par seconde et non à chaque image :
                // une gestation dure des heures, et c'est aussi ce passage qui rattrape
                // les douze heures écoulées application fermée.
                DeliverLitters();
            }
        }

        /// <summary>
        /// Sauvegarde à chaque mise en veille, pas seulement à la fermeture : sur
        /// téléphone, une application n'est presque jamais « fermée » proprement.
        /// </summary>
        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                Save();
            }
        }

        private void OnApplicationQuit() => Save();

        public void Save() => SaveSystem.Save(Game.Save, SavePath, _clock.UtcNow);

        /// <summary>
        /// Encaisse le gain hors ligne affiché à l'ouverture. Sans effet si tout a déjà été
        /// encaissé, ce qui protège un double appui accidentel sur le bouton de l'écran.
        /// </summary>
        public void CollectOfflineEarnings()
        {
            if (!HasPendingOfflineEarnings)
            {
                return;
            }

            Game.CollectOfflineEarnings(PendingOfflineEarnings);
            PendingOfflineEarnings = default;

            Audio.GameAudio.Play(Audio.GameSound.Pieces);

            Save();
            Changed?.Invoke();
        }

        /// <summary>
        /// Signale un soin, et le fait entendre quand il achève une ligne du séjour.
        ///
        /// Le son ne part qu'à l'achèvement, jamais à l'incrément : « Le nourrir 10 fois »
        /// sonnerait dix fois pour une seule case cochée, et la récompense sonore ne
        /// voudrait plus rien dire. C'est exactement ce que rend
        /// <see cref="PensionGame.ReportCare"/>, qui vaut vrai à la dernière fois et pas
        /// aux neuf précédentes.
        /// </summary>
        private void ReportCare(string dogId, StayTaskType type)
        {
            if (Game.ReportCare(dogId, type))
            {
                Audio.GameAudio.Play(Audio.GameSound.TacheCochee);
            }
        }

        // -------------------------------------------------------------- actions

        public bool Accept(string candidateId)
        {
            var result = Game.Accept(candidateId, _clock.UtcNow, out _);

            if (result != AcceptResult.Ok)
            {
                return false;
            }

            SyncViews();
            Save();
            Changed?.Invoke();
            return true;
        }

        public void Refuse(string candidateId)
        {
            Game.Refuse(candidateId);
            Changed?.Invoke();
        }

        /// <summary>
        /// Signale un soin sur le chien sélectionné.
        ///
        /// Le bain fait exception : il ne se coche pas, il se joue. On part dans sa scène,
        /// et le soin n'est enregistré qu'au retour, à hauteur de ce qui a été frotté.
        /// </summary>
        public void Care(StayTaskType type)
        {
            if (Selected == null || !Selected.IsBound)
            {
                return;
            }

            if (type == StayTaskType.Bath)
            {
                SendToBath(Selected);
                return;
            }

            ReportCare(Selected.Instance.Id, type);
            Save();
            Changed?.Invoke();
        }

        /// <summary>
        /// Signale une séance de dressage réussie (backlog point 3, GDD §4.3).
        ///
        /// Contrairement au bain et au parcours, pas de changement de scène : le mini-jeu
        /// vit dans un écran posé sur la chambre (<c>Dressage.DressageController</c>,
        /// <c>UI.DressageUI</c>), qui tient ses propres règles hors MonoBehaviour
        /// (<c>Dressage.DressageSession</c>) et n'a besoin de ce runner que pour faire
        /// compter la réussite, comme n'importe quel autre soin.
        ///
        /// Aucune tâche « Dresser » n'existe dans <see cref="StayTaskType"/> — l'ajouter
        /// suppose de toucher <c>PensionGame</c>, hors-scope de ce chantier — donc la
        /// réussite coche la tâche « Jouer avec lui » : c'est, des tâches existantes, celle
        /// qui se rapproche le plus d'une séance de jeu structuré avec son chien.
        /// </summary>
        public void ReportDressage(DogView view, int coins)
        {
            if (view == null || !view.IsBound)
            {
                return;
            }

            ReportCare(view.Instance.Id, StayTaskType.Play);

            if (coins > 0)
            {
                Game.Wallet.AddCoins(coins);
            }

            Save();
            Changed?.Invoke();
        }

        /// <summary>
        /// Emmène un chien au bain. La partie est sauvegardée avant de quitter la scène :
        /// le changement de scène détruit tout, et perdre une partie parce qu'on a lavé
        /// un chien serait difficile à pardonner.
        /// </summary>
        public void SendToBath(DogView view)
        {
            if (view == null || !view.IsBound)
            {
                return;
            }

            var dog = view.Instance;
            Save();

            Interactions.BathHandoff.Request(dog.Id, dog.BreedId, dog.DisplayName,
                dog.CoatIndex, dog.GetNeed(NeedType.Cleanliness));

            UnityEngine.SceneManagement.SceneManager.LoadScene(Interactions.BathHandoff.BathScene);
        }

        /// <summary>
        /// Emmène un chien au parcours d'agility. Même dispositif que le bain, et pour la
        /// même raison : la partie est sauvegardée avant de quitter la scène.
        ///
        /// Ce qu'on emporte est l'**énergie de son tempérament**, qui décide de son allure
        /// et donc de la difficulté : une pile électrique court vite, ses fenêtres de tir
        /// passent plus court, et le parcours rapporte davantage ; un pantouflard traîne et
        /// se joue facilement. Choisir son concurrent devient une décision, et le
        /// tempérament cesse d'être une ligne de fiche.
        /// </summary>
        public void SendToAgility(DogView view)
        {
            if (view == null || !view.IsBound)
            {
                return;
            }

            var dog = view.Instance;
            Save();

            // Le tempérament propre du chien, et non plus celui de sa race : à défaut de
            // race connue, `GetTemperament` retombe sur un chien moyen plutôt que sur
            // zéro, qui figerait le concurrent sur la ligne de départ.
            var energy = dog.GetTemperament(view.Breed).energy;

            Agility.AgilityHandoff.Request(dog.Id, dog.BreedId, dog.DisplayName,
                dog.CoatIndex, energy);

            UnityEngine.SceneManagement.SceneManager.LoadScene(
                Agility.AgilityHandoff.AgilityScene);
        }

        /// <summary>
        /// Reprend le résultat d'un parcours. Les tickets ne se stockent pas : chacun tire
        /// une récompense de concours, ce qui rend enfin atteignable le trophée à six
        /// points de prestige dont **aucune source n'existait**.
        ///
        /// Et courir compte comme la sortie du séjour : un parcours d'agility est une
        /// promenade, et le refuser serait avare.
        /// </summary>
        private void ConsumeAgilityResult()
        {
            if (!Agility.AgilityHandoff.Consume(out var dogId, out var tickets, out var medal))
            {
                return;
            }

            var dog = Game.FindDog(dogId);

            if (dog == null)
            {
                return;
            }

            ReportCare(dogId, StayTaskType.Walk);

            // Un parcours défoule : c'est une demi-heure de course, pas un lancer de balle.
            dog.SetNeed(NeedType.Play, 1f);

            for (var i = 0; i < tickets; i++)
            {
                // Graine distincte à chaque ticket : la même ferait tomber trois fois le
                // même objet, et trois tickets ne vaudraient pas mieux qu'un.
                Game.GrantContestReward(dogId.GetHashCode() + i);
            }

            Debug.Log($"[Agility] {dog.DisplayName} rapporte {medal}, {tickets} ticket(s).");

            Save();
            Changed?.Invoke();
        }

        /// <summary>
        /// Reprend le résultat d'un bain au retour dans la pension. Sans résultat en
        /// attente, ce qui est le cas à chaque démarrage normal, il ne se passe rien.
        /// </summary>
        private void ConsumeBathResult()
        {
            if (!Interactions.BathHandoff.Consume(out var dogId, out var cleanliness))
            {
                return;
            }

            var dog = Game.FindDog(dogId);

            if (dog == null)
            {
                return;
            }

            // La tâche n'est cochée que si le bain a vraiment été mené au bout. Passer par
            // ReportCare dans tous les cas remettait la propreté à 1 juste après l'avoir
            // posée, ce qui effaçait tout le travail de conservation du progrès partiel :
            // s'arrêter à mi-bain rapportait autant qu'un bain complet.
            const float completed = 0.995f;

            if (cleanliness >= completed)
            {
                ReportCare(dogId, StayTaskType.Bath);
            }
            else
            {
                dog.SetNeed(NeedType.Cleanliness, cleanliness);
            }

            Save();
            Changed?.Invoke();
        }

        /// <summary>
        /// Fait naître les portées arrivées à terme, et met la scène en accord.
        ///
        /// Les chiots sont des résidents : ils ont besoin d'une chambre et d'une coque,
        /// donc `SyncViews` doit repasser, sinon ils existent dans la sauvegarde sans
        /// jamais apparaître.
        /// </summary>
        private void DeliverLitters()
        {
            if (Game.DeliverLitters(_clock.UtcNow) <= 0)
            {
                return;
            }

            SyncViews();
            Save();
            Changed?.Invoke();
        }

        /// <summary>
        /// Reprend le couple choisi à la station d'élevage.
        ///
        /// La station **n'écrit jamais** dans la partie : elle est dans une autre scène,
        /// donc elle rapporte qui s'accouple et c'est ici que la portée est engagée. Le
        /// même partage des rôles que le bain, qui rapporte une propreté sans toucher au
        /// chien.
        /// </summary>
        private void ConsumeBreedingResult()
        {
            if (!Interactions.BreedingHandoff.Consume(out var motherId, out var fatherId))
            {
                return;
            }

            if (Game.StartLitter(motherId, fatherId, _clock.UtcNow) != Breeding.PairingResult.Ok)
            {
                return;
            }

            Save();
            Changed?.Invoke();
        }

        public bool EndStay(string dogId)
        {
            if (!Game.EndStay(dogId, out _))
            {
                return false;
            }

            // Le seul son de pièces du jeu, et c'est voulu : c'est le seul moment où l'on
            // en gagne vraiment. Le faire sonner aussi à l'achat brouillerait les deux.
            Audio.GameAudio.Play(Audio.GameSound.Pieces);

            if (Selected != null && Selected.IsBound && Selected.Instance.Id == dogId)
            {
                Select(null);
            }

            SyncViews();
            Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Achète un accessoire et le fait porter dans la foulée au chien choisi.
        ///
        /// Les deux gestes sont séparés côté règles, mais réunis ici : à l'écran, on
        /// achète un collier **pour ce chien-là**, qu'on est en train de regarder. Les
        /// dissocier obligerait à un second geste dont personne ne comprendrait l'intérêt.
        /// </summary>
        public bool BuyAndWearAccessory(string accessoryId)
        {
            if (Selected == null || !Selected.IsBound)
            {
                return false;
            }

            var owned = Game.Save.Inventory.Owns(accessoryId);

            if (!owned && Game.BuyAccessory(accessoryId) != Shop.PurchaseResult.Ok)
            {
                return false;
            }

            if (!Game.WearAccessory(Selected.Instance.Id, accessoryId))
            {
                return false;
            }

            RefreshAccessories(Selected);
            Save();
            Changed?.Invoke();
            return true;
        }

        public bool RemoveAccessory(string accessoryId)
        {
            if (Selected == null || !Selected.IsBound
                || !Game.RemoveAccessory(Selected.Instance.Id, accessoryId))
            {
                return false;
            }

            RefreshAccessories(Selected);
            Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Remet la coque en accord avec ce que le chien porte. À rappeler après chaque
        /// changement, et à chaque fois qu'une coque est liée : le pool la recycle, donc
        /// elle arrive avec les accessoires du chien précédent.
        /// </summary>
        private void RefreshAccessories(DogView view)
        {
            if (view == null || !view.IsBound)
            {
                return;
            }

            view.ShowAccessories(Game.Accessories.ResolveWornMeshes(view.Instance, view.Breed));
        }

        /// <summary>
        /// Pose une décoration possédée dans une pièce, à un endroit précis.
        ///
        /// La position est **locale à la pièce**. C'est ce qui permet de reconstruire la
        /// scène sans que les meubles restent à l'ancien endroit, et c'est la seule chose
        /// à ne pas confondre en appelant cette méthode depuis l'écran d'aménagement.
        /// </summary>
        public Rooms.DecorPlacementResult PlaceDecorAt(string roomId, string itemId,
            Vector3 localPosition, float rotationY)
        {
            var result = Game.Rooms.PlaceDecor(roomId, itemId, Game.Save.Inventory, Game.Shop,
                localPosition, rotationY);

            if (result != Rooms.DecorPlacementResult.Ok)
            {
                return result;
            }

            Save();
            Changed?.Invoke();
            return result;
        }

        /// <summary>
        /// Déplace ou tourne une décoration déjà posée.
        ///
        /// Elle lève `Changed` comme les autres : sans ça, `RoomFurnishing` ne se
        /// rafraîchit jamais et l'objet reste affiché à son ancienne place, alors même que
        /// les données ont bougé.
        /// </summary>
        public bool MoveDecor(string roomId, string itemId, Vector3 localPosition, float rotationY)
        {
            if (!Game.Rooms.MoveDecor(roomId, itemId, localPosition, rotationY))
            {
                return false;
            }

            Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Ouvre une chambre fermée. Même forme que les autres achats : la règle décide,
        /// on sauvegarde, et tout le monde est prévenu.
        ///
        /// Ce passe-plat n'est pas décoratif. Sans lui, l'écran appelait la règle
        /// directement puis réveillait à la main l'afficheur de la pièce — le seul endroit
        /// de l'interface à court-circuiter le runner, donc le seul que les autres
        /// afficheurs ne voyaient pas passer.
        /// </summary>
        public bool UnlockRoom(string roomId)
        {
            if (!Game.UnlockRoom(roomId))
            {
                return false;
            }

            Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Repeint une pièce, murs et sol.</summary>
        public bool PaintRoom(string roomId, Color walls, Color floor)
        {
            if (!Game.Rooms.Paint(roomId, walls, floor))
            {
                return false;
            }

            Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Achète une décoration au catalogue courant. Voir <see cref="Accept"/> : même
        /// forme, la logique reste dans <see cref="PensionGame"/>.</summary>
        public PurchaseResult BuyDecor(string itemId)
        {
            var result = Game.BuyDecor(itemId);

            if (result != PurchaseResult.Ok)
            {
                return result;
            }

            Save();
            Changed?.Invoke();
            return result;
        }

        /// <summary>Pose une décoration possédée dans une chambre.</summary>
        public DecorPlacementResult PlaceDecor(string roomId, string itemId)
        {
            var result = Game.PlaceDecor(roomId, itemId);

            if (result != DecorPlacementResult.Ok)
            {
                return result;
            }

            Save();
            Changed?.Invoke();
            return result;
        }

        // ----------------------------------------------------------- sélection

        /// <summary>
        /// Double tape sur un agrès du jardin : tous les chiens dehors y courent, et ça
        /// leur compte pour un jeu.
        ///
        /// C'est ce qui manquait au jardin. Il porte un parcours complet, une pataugeoire
        /// et un lanceur de balles, et **rien n'y menait** : on sortait un chien, il se
        /// promenait au hasard, et les agrès restaient du décor qu'on regarde. Les
        /// désigner du doigt donne enfin une raison de sortir plusieurs chiens ensemble.
        ///
        /// Tous et pas seulement le sélectionné : quatre chiens qui accourent vers le
        /// tunnel, c'est ce que la joueuse a en tête en tapant dessus. Envoyer le seul
        /// chien courant serait une réponse plus pauvre que le geste.
        /// </summary>
        private void OnDoubleTapped(Collider collider)
        {
            if (collider == null)
            {
                return;
            }

            if (collider.GetComponentInParent<Interactions.BathCallSpot>() != null)
            {
                CallToBath();
                return;
            }

            var spot = collider.GetComponentInParent<Interactions.GardenPlaySpot>();

            if (spot == null)
            {
                return;
            }

            var team = new List<DogView>();

            foreach (var dogId in Game.Save.OutdoorDogIds)
            {
                if (_views.TryGetValue(dogId, out var view) && view != null && view.IsBound &&
                    view.GetComponent<Interactions.DogAgent>() != null)
                {
                    team.Add(view);

                    // La promenade reprend la main d'elle-même après le passage. En pause
                    // le temps de la file, sinon un chien qui attend son tour repartirait
                    // en balade et raterait son passage.
                    view.GetComponent<Interactions.DogWander>()?.Pause();
                }
            }

            if (team.Count == 0)
            {
                return;
            }

            // Le plus proche commence : c'est celui que la joueuse a sous les yeux, et le
            // faire attendre derrière un chien parti de l'autre bout du jardin se lirait
            // comme un ordre arbitraire.
            team.Sort((a, b) =>
                Vector3.SqrMagnitude(a.transform.position - spot.transform.position)
                    .CompareTo(Vector3.SqrMagnitude(b.transform.position - spot.transform.position)));

            StopCoroutine(nameof(TrainInTurn));
            StartCoroutine(TrainInTurn(spot, team));

            Debug.Log($"[Jardin] {team.Count} chien(s) appelé(s) vers {spot.DisplayName}.");
        }

        /// <summary>
        /// Double tape sur la douche : le chien qui en a le plus besoin part au bain.
        ///
        /// **Le plus sale**, et pas le sélectionné. Il n'y a personne de sélectionné dans
        /// une salle de bain, puisque personne n'y vit ; et demander « lequel ? » par une
        /// liste ferait de la douche un menu, alors que le geste veut dire « lave-moi
        /// celui qui en a besoin ».
        ///
        /// Il ne s'y rend pas à pied : il n'y a **aucune porte** entre une chambre et la
        /// salle de bain, un chien envoyé marcher resterait le nez contre sa cloison
        /// jusqu'au temps mort. Le bain est de toute façon une autre scène.
        /// </summary>
        private void CallToBath()
        {
            DogView dirtiest = null;
            var worst = float.MaxValue;

            foreach (var pair in _views)
            {
                var view = pair.Value;

                if (view == null || !view.IsBound)
                {
                    continue;
                }

                var cleanliness = view.Instance.GetNeed(NeedType.Cleanliness);

                if (cleanliness < worst)
                {
                    worst = cleanliness;
                    dirtiest = view;
                }
            }

            if (dirtiest == null)
            {
                Debug.Log("[Bain] Personne à laver : la pension est vide.");
                return;
            }

            Debug.Log($"[Bain] {dirtiest.Instance.DisplayName} est appelé " +
                      $"({worst:P0} de propreté).");

            Select(dirtiest);
            SendToBath(dirtiest);
        }

        /// <summary>
        /// Les chiens passent l'agrès **l'un après l'autre**.
        ///
        /// Tous ensemble, ils sautaient la même haie en même temps et se traversaient les
        /// uns les autres au sommet : quatre chiens superposés sur un obstacle large d'un
        /// mètre. Une file d'attente est aussi ce qu'on voit sur un vrai terrain, et elle
        /// donne à regarder — on suit celui qui passe au lieu de ne rien suivre du tout.
        ///
        /// Ceux qui attendent restent où ils sont, promenade en pause. Les faire converger
        /// vers une zone d'attente serait plus joli et demanderait de gérer un
        /// encombrement de plus, pour un jardin où ils sont quatre au maximum.
        /// </summary>
        private IEnumerator TrainInTurn(Interactions.GardenPlaySpot spot, List<DogView> team)
        {
            foreach (var view in team)
            {
                if (view == null || !view.IsBound)
                {
                    continue;
                }

                var agent = view.GetComponent<Interactions.DogAgent>();
                var crossing = view.GetComponent<Interactions.ObstacleCrossing>();
                var wander = view.GetComponent<Interactions.DogWander>();

                if (agent == null || crossing == null)
                {
                    wander?.Resume();
                    continue;
                }

                spot.GetCrossing(view.transform.position, out var entry, out var exit);

                // On l'envoie au pied de l'agrès, du bon côté. Le franchissement se
                // chargera de l'aligner exactement : l'agent, lui, s'arrête à la distance
                // qu'il veut et regarde où il veut.
                var arrived = false;
                agent.GoTo(entry, () => arrived = true, spot.transform.position,
                    running: true, stopDistance: view.MuzzleDistance);

                var patience = 14f;

                while (!arrived && patience > 0f)
                {
                    patience -= Time.deltaTime;
                    yield return null;
                }

                for (var pass = 0; pass < spot.Repeats; pass++)
                {
                    // Les bouts se recalculent à chaque passage : le chien vient
                    // d'atterrir de l'autre côté, donc il repart dans l'autre sens. C'est
                    // ce qui donne des allers-retours plutôt qu'un aller unique répété.
                    spot.GetCrossing(view.transform.position, out var from, out var to);

                    var done = false;
                    crossing.Cross(from, to, spot.CrossHeight, spot.Weave, spot.WeaveCount,
                        () => done = true, spot.Climbs ? spot : null);

                    while (!done)
                    {
                        yield return null;
                    }
                }

                ReportCare(view.Instance.Id, StayTaskType.Play);
                wander?.Resume();
            }

            Save();
            Changed?.Invoke();
        }


        private void OnTapped(Collider collider)
        {
            var view = collider != null ? collider.GetComponentInParent<DogView>() : null;

            // Toucher un chien, c'est le caresser. À chaque fois, même s'il est déjà
            // sélectionné : c'est le geste le plus fréquent du jeu.
            if (view != null && view.IsBound)
            {
                Pet(view);
            }

            Select(view);

            // Levé **après** Select, et c'est tout l'enjeu. Avant, la fiche s'ouvrait sur
            // un chien qui n'était pas encore le sélectionné, puis Select signalait le
            // changement de sélection juste derrière — ce qui la refermait aussitôt. Elle
            // ne s'ouvrait donc jamais, sauf sur un chien déjà courant.
            //
            // Il reste distinct de SelectionChanged : celui-ci ne dit pas d'où vient la
            // sélection, et Select sort en tête quand le chien est déjà le bon, donc taper
            // le chien courant — le cas le plus fréquent — ne lèverait rien du tout.
            if (view != null && view.IsBound)
            {
                DogTapped?.Invoke(view);
            }
        }

        /// <summary>
        /// Un objet lâché sur une gamelle. Le déroulé complet : verser, puis appeler le
        /// chien, qui vient manger. Renvoie faux si l'objet n'a rien à faire là, ce qui le
        /// fait revenir à l'étagère.
        /// </summary>
        public bool DropOnFixture(Interactions.ToolKind tool, Interactions.RoomFixture fixture)
        {
            if (fixture == null || fixture.IsFilled)
            {
                return false;
            }

            // Seuls les deux outils qui se versent ont un meuble. La brosse et la balle
            // s'utilisent sur le chien : les faire tomber par défaut sur le panier les
            // envoyait vers la séquence du repas, ce qui aurait fait manger un chien à qui
            // on lançait la balle le jour où un panier existerait en scène.
            Interactions.FixtureKind expected;

            switch (tool)
            {
                case Interactions.ToolKind.Croquettes: expected = Interactions.FixtureKind.Gamelle; break;
                case Interactions.ToolKind.Eau:        expected = Interactions.FixtureKind.Ecuelle; break;
                default:                               return false;
            }

            if (fixture.Kind != expected)
            {
                return false;
            }

            fixture.SetFilled(true);
            Audio.GameAudio.Play(Audio.GameSound.Gamelle);

            // Personne dans la chambre : la gamelle attend son chien. Sans cette file, elle
            // restait pleine pour toujours et refusait tout nouveau versement, parce que
            // rien ne relisait jamais son état.
            if (!CallDogTo(fixture) && !_waitingFixtures.Contains(fixture))
            {
                _waitingFixtures.Add(fixture);
            }

            return true;
        }

        /// <summary>
        /// Reprend les gamelles remplies en l'absence de leur chien. Une fois par seconde
        /// suffit : c'est le temps qu'il faut au chien pour traverser sa chambre, et
        /// scruter à chaque image coûterait un parcours de tous les chiens pour rien.
        /// </summary>
        private void ServeWaitingFixtures()
        {
            for (var i = _waitingFixtures.Count - 1; i >= 0; i--)
            {
                var fixture = _waitingFixtures[i];

                if (fixture == null || !fixture.IsFilled || CallDogTo(fixture))
                {
                    _waitingFixtures.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// Choisit le chien de la pièce qu'on regarde, s'il n'y en a pas déjà un de choisi.
        ///
        /// Sans ça l'étagère d'outils n'apparaît jamais tant qu'on n'a pas tapoté
        /// précisément sur un chien : on arrive dans une chambre, on voit le chien, et
        /// rien ne permet de s'en occuper. La joueuse garde la main — tapoter un autre
        /// chien le choisit — mais elle n'a plus à deviner qu'il faut le faire.
        /// </summary>
        private void FollowCameraSelection()
        {
            if (cameraRig == null)
            {
                return;
            }

            // On ne touche à rien tant qu'un écran est ouvert. La fiche se referme quand la
            // sélection change ; ce tic, qui repasse toutes les secondes, la refermait donc
            // une seconde après que la joueuse l'a ouverte — elle avait l'air de ne jamais
            // s'ouvrir. Changer le chien courant sous un panneau ouvert n'a de toute façon
            // aucun sens : il parle de celui qu'on regarde.
            if (IsSheetOpen || IsFurnishing)
            {
                return;
            }

            // Le point regardé, à hauteur de chien : c'est le centre de la pièce affichée.
            var camera = cameraRig.transform;
            var looked = camera.position + camera.forward * 4f;
            looked.y = 0f;

            // Le jardin n'est pas une chambre et n'a pas d'occupant : ce sont les chiens
            // qu'on y a sortis qui comptent, sinon on arrive dehors avec ses chiens devant
            // soi et aucun outil pour jouer avec eux.
            var view = IsNearGarden(looked)
                ? FindOutdoorDogNear(looked)
                : FindDogOfNearestRoom(looked);

            // Aucune chambre ici : on lâche le chien précédent. Sans ça sa fiche et ses
            // croquettes le suivaient d'une pièce à l'autre, et on se retrouvait avec la
            // fiche d'un pensionnaire posée devant le bureau de l'accueil.
            if (view == null)
            {
                if (Selected != null)
                {
                    Select(null, false);
                }

                return;
            }

            if (Selected != view)
            {
                Select(view, false);
            }
        }

        // ------------------------------------------------------------------ jardin

        public bool CanGoOutside => gardenAnchor != null;

        public bool IsOutside(DogView view) =>
            view != null && view.IsBound && Game.Save.OutdoorDogIds.Contains(view.Instance.Id);

        /// <summary>
        /// Le point regardé tombe-t-il dans le jardin ? Large, parce que le jardin fait
        /// toute la largeur de la pension : c'est la profondeur qui le distingue.
        /// </summary>
        private bool IsNearGarden(Vector3 point)
        {
            if (gardenAnchor == null)
            {
                return false;
            }

            return Mathf.Abs(point.z - gardenAnchor.position.z) < 4f;
        }

        /// <summary>
        /// Sort un chien au jardin. **Il y reste**, y compris après avoir reposé le
        /// téléphone : c'est un état écrit dans la sauvegarde, pas une position, puisque
        /// la scène est reconstruite à chaque démarrage.
        ///
        /// Plusieurs chiens peuvent y être ensemble — c'est le seul endroit du jeu où ils
        /// se croisent. Ils sont répartis autour de l'ancrage plutôt qu'empilés dessus :
        /// le déplacement est en ligne droite et sans évitement, donc deux chiens au même
        /// point se traverseraient.
        ///
        /// La sortie compte comme la tâche « Le sortir » du séjour : la faire sans la
        /// compter serait avare.
        /// </summary>
        public bool TakeOutside(DogView view)
        {
            if (view == null || !view.IsBound || gardenAnchor == null || IsOutside(view))
            {
                return false;
            }

            Game.Save.OutdoorDogIds.Add(view.Instance.Id);
            PlaceInGarden(view);

            ReportCare(view.Instance.Id, StayTaskType.Walk);
            Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Ramène un chien du jardin dans sa chambre.</summary>
        public bool BringBack(DogView view)
        {
            if (view == null || !view.IsBound
                || !Game.Save.OutdoorDogIds.Remove(view.Instance.Id))
            {
                return false;
            }

            var anchor = GetAnchorFor(view.Instance.Id);

            if (anchor != null)
            {
                MoveTo(view, anchor.position, 1.5f);
            }

            Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Pose un chien à sa place dans le jardin. Les places sont réparties en arc
        /// devant l'ancrage, dans l'ordre où les chiens sont sortis, pour qu'ils ne se
        /// posent jamais deux fois au même endroit.
        /// </summary>
        private void PlaceInGarden(DogView view)
        {
            // Étalés sur la largeur du jardin, pas groupés au centre.
            //
            // Le jardin fait vingt-quatre mètres et se parcourt en trois vues : des chiens
            // massés autour de l'ancrage n'étaient visibles que depuis celle du milieu, et
            // les deux autres ne montraient qu'une pelouse. Ils sont donc répartis le long
            // de l'axe, de façon qu'aucune vue ne soit vide tant qu'il y a un chien dehors.
            var rank = Game.Save.OutdoorDogIds.IndexOf(view.Instance.Id);
            var lane = new[] { 0f, -7.5f, 7.5f, -3.5f, 3.5f };
            var x = lane[rank % lane.Length];

            var spot = gardenAnchor.position + new Vector3(x, 0f, 0f);

            // Le rayon de promenade se **mesure** sur place, il ne se décrète plus.
            //
            // Il valait 4,50 m en dur, choisi quand le jardin était vide. Le jardin s'est
            // garni depuis — semis, décor placé à la main, agrès redisposés — et l'ancrage
            // s'est retrouvé dans un recoin où il ne restait que 71 cm de dégagement. La
            // promenade continuait d'y tirer des destinations à 4,50 m : 87 tirages sur
            // 40 trajets tombaient dans un obstacle, le chien passait son temps à chercher
            // au lieu de marcher, et ça se lit comme « il va n'importe où ».
            //
            // Mesuré plutôt que corrigé une fois : le jardin bougera encore.
            MoveTo(view, spot, FreeRadius(Free(spot)), 0.35f, new Vector2(1.2f, 3.5f));
        }

        /// <summary>
        /// Ce que l'agrandissement propose, et ce qui manque pour chaque pièce.
        ///
        /// « On ne peut pas acheter de nouvelle pièce » a deux sens opposés : soit
        /// l'offre est refusée à juste titre — pas assez de pièces, pas assez de
        /// prestige — soit elle est cassée. L'écran affiche le motif, mais on ne peut pas
        /// le lire sur une capture de téléphone.
        /// </summary>
        public string DescribeExpansions()
        {
            var report = new System.Text.StringBuilder();
            report.AppendLine($"[Agrandissement] {Game.Wallet.Coins} pièces, " +
                              $"{Game.Prestige} prestige.");

            foreach (var definition in roomDefinitions)
            {
                if (definition == null)
                {
                    continue;
                }

                var state = Game.Rooms.FindState(definition.RoomId);

                if (state == null)
                {
                    report.AppendLine($"  {definition.RoomId,-22} AUCUN ÉTAT EN SAUVEGARDE");
                    continue;
                }

                if (state.Unlocked)
                {
                    continue;
                }

                var offer = new UI.RoomUnlockOffer(definition, Game.Prestige, Game.Wallet.Coins);

                report.AppendLine($"  {definition.RoomId,-22} prix {definition.UnlockPrice,4}, " +
                                  $"prestige requis {definition.PrestigeRequired,2} : " +
                                  $"{(offer.Affordable ? "ACHETABLE" : "refuse : " + offer.Refusal.Replace((char)10, ' '))}");
            }

            return report.ToString();
        }

        /// <summary>
        /// L'état des séjours : combien de tâches sont faites, et le séjour est-il
        /// concluable ?
        ///
        /// « Rendre le chien ne marche pas quand les tâches sont finies » a deux
        /// explications possibles, et une capture ne les distingue pas : ou bien la
        /// conclusion est cassée, ou bien il reste des tâches qu'on ne voyait pas — la
        /// liste était plafonnée sans défilement, donc les dernières étaient invisibles.
        /// </summary>
        public string DescribeStays()
        {
            var report = new System.Text.StringBuilder();
            var now = System.DateTime.UtcNow;

            report.AppendLine($"[Séjours] {Game.Save.Stays.Count} séjour(s).");

            foreach (var stay in Game.Save.Stays)
            {
                var dog = Game.FindDog(stay.DogId);
                var done = 0;

                foreach (var task in stay.Tasks)
                {
                    if (task.IsDone)
                    {
                        done++;
                    }
                }

                report.AppendLine($"  {(dog != null ? dog.DisplayName : stay.DogId),-12} " +
                                  $"{done}/{stay.Tasks.Count} tâches faites, " +
                                  $"échéance passée : {(stay.IsOver(now) ? "oui" : "non")}, " +
                                  $"concluable : {(stay.CanConclude(now) ? "OUI" : "non")}");

                foreach (var task in stay.Tasks)
                {
                    report.AppendLine($"      {(task.IsDone ? "fait" : "  à faire")}  " +
                                      $"{task.Label} ({task.DoneCount}/{task.TargetCount})");
                }
            }

            return report.ToString();
        }

        /// <summary>
        /// De combien de place dispose-t-on autour de ce point, en mètres ?
        ///
        /// Douze directions, échantillonnées de vingt-cinq en vingt-cinq centimètres, et
        /// on garde le plus court dégagement. On n'utilise pas de <c>SphereCast</c> : un
        /// lancer qui démarre à l'intérieur d'un volume ne rapporte rien du tout, piège
        /// déjà payé sur l'évitement.
        /// </summary>
        private static float FreeRadius(Vector3 spot, float wanted = 4.5f)
        {
            var best = wanted;

            for (var a = 0; a < 12; a++)
            {
                var direction = Quaternion.Euler(0f, a * 30f, 0f) * Vector3.forward;

                for (var d = 0.5f; d <= wanted; d += 0.25f)
                {
                    if (!Blocked(spot + direction * d))
                    {
                        continue;
                    }

                    best = Mathf.Min(best, d - 0.25f);
                    break;
                }
            }

            // Jamais moins d'un mètre : en deçà, le chien ne peut plus faire un pas et
            // reste planté, ce qui est pire que de frôler un buisson.
            return Mathf.Clamp(best, 1f, wanted);
        }

        /// <summary>
        /// Le point libre le plus proche de celui-ci. Un chien posé dans un massif ne
        /// pourra jamais en sortir : l'évitement l'empêche d'avancer dans toutes les
        /// directions à la fois.
        /// </summary>
        private static Vector3 Free(Vector3 wanted)
        {
            if (!Blocked(wanted))
            {
                return wanted;
            }

            for (var radius = 0.5f; radius <= 3f; radius += 0.5f)
            {
                for (var a = 0; a < 12; a++)
                {
                    var candidate = wanted +
                        Quaternion.Euler(0f, a * 30f, 0f) * Vector3.forward * radius;

                    if (!Blocked(candidate))
                    {
                        return candidate;
                    }
                }
            }

            return wanted;
        }

        private static bool Blocked(Vector3 point)
        {
            foreach (var hit in Physics.OverlapSphere(point + Vector3.up * 0.5f, 0.42f))
            {
                if (!hit.isTrigger &&
                    hit.bounds.size.y >= Interactions.DogNavigation.MinObstacleHeight)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Repose un chien ailleurs et lui redonne son périmètre de promenade.
        ///
        /// On le pose plutôt que de l'y faire marcher, et ça ne change pas avec
        /// l'évitement : il n'y a aucune porte entre une chambre et le jardin, donc rien
        /// à contourner — il n'y a pas de chemin du tout. Un chien qu'on enverrait marcher
        /// resterait le nez contre sa cloison jusqu'au temps mort.
        /// </summary>
        private void MoveTo(DogView view, Vector3 position, float radius,
            float runChance = 0f, Vector2? pause = null)
        {
            var agent = view.GetComponent<Interactions.DogAgent>();
            agent?.Stop();

            // Jamais dans un meuble.
            //
            // Deux chiens ont été relevés en jeu **entièrement à l'intérieur** d'un
            // décor : l'un dans une niche, l'autre sous la table de jardin. Ce n'est pas
            // l'évitement qui a échoué, c'est qu'on les avait posés là. L'évitement ne
            // peut alors plus rien : toutes les directions sont bloquées, le chien reste
            // dedans, et ça se lit comme « il va dans le mur ».
            //
            // Tout passe par ici — chambre, chenil, jardin, retour de bain — donc c'est le
            // seul endroit où mettre ce garde-fou.
            view.transform.position = Free(position);

            var wander = view.GetComponent<Interactions.DogWander>();

            if (wander != null)
            {
                wander.SetArea(view.transform.position, radius, runChance, pause);
                wander.Resume();
            }
        }

        /// <summary>
        /// Le chien du jardin le plus proche du point regardé. Le jardin fait toute la
        /// largeur de la pension et plusieurs chiens peuvent y être : c'est celui qu'on a
        /// devant soi qu'on veut, pas le premier de la liste.
        /// </summary>
        private DogView FindOutdoorDogNear(Vector3 point)
        {
            DogView best = null;
            var bestDistance = float.MaxValue;

            foreach (var dogId in Game.Save.OutdoorDogIds)
            {
                if (!_views.TryGetValue(dogId, out var view) || view == null || !view.IsBound)
                {
                    continue;
                }

                var delta = view.transform.position - point;
                delta.y = 0f;

                if (delta.sqrMagnitude < bestDistance)
                {
                    bestDistance = delta.sqrMagnitude;
                    best = view;
                }
            }

            return best;
        }

        /// <summary>
        /// L'occupant de la chambre dont l'ancrage est le plus proche d'un point, ou null
        /// si ce point ne tombe dans aucune chambre.
        ///
        /// On passe par la chambre et non par la distance au chien : « le chien le plus
        /// proche dans six mètres » traversait les cloisons, et l'accueil comme le jardin
        /// n'ont pas de chien à eux.
        /// </summary>
        private DogView FindDogOfNearestRoom(Vector3 point)
        {
            if (roomAnchors == null || roomDefinitions == null)
            {
                return null;
            }

            // Un peu plus d'une demi-chambre : au-delà, le point regardé appartient déjà à
            // la pièce d'à côté.
            var bestDistance = 2.6f * 2.6f;
            RoomDefinition best = null;

            for (var i = 0; i < roomDefinitions.Length && i < roomAnchors.Length; i++)
            {
                if (roomDefinitions[i] == null || roomAnchors[i] == null)
                {
                    continue;
                }

                var delta = roomAnchors[i].position - point;
                delta.y = 0f;

                if (delta.sqrMagnitude < bestDistance)
                {
                    bestDistance = delta.sqrMagnitude;
                    best = roomDefinitions[i];
                }
            }

            var state = best != null ? Game.Rooms.FindState(best.RoomId) : null;

            if (state == null)
            {
                return null;
            }

            foreach (var dogId in state.OccupantDogIds)
            {
                if (_views.TryGetValue(dogId, out var occupant)
                    && occupant != null && occupant.IsBound)
                {
                    return occupant;
                }
            }

            return null;
        }

        /// <summary>Renvoie vrai si un chien a effectivement été envoyé vers l'objet.</summary>
        private bool CallDogTo(Interactions.RoomFixture fixture)
        {
            foreach (var pair in _views)
            {
                if (Game.Rooms.FindRoomOf(pair.Key) != fixture.RoomId)
                {
                    continue;
                }

                var view = pair.Value;
                var agent = view.GetComponent<Interactions.DogAgent>();

                if (agent == null)
                {
                    continue;
                }

                Select(view);

                var wander = view.GetComponent<Interactions.DogWander>();

                if (wander != null)
                {
                    wander.Pause();
                }

                // Il vise la gamelle elle-même et s'arrête à la portée de son museau, du
                // côté d'où il vient. Auparavant il visait un point fixe posé 55 cm derrière
                // elle et s'arrêtait encore 45 cm avant ce point : il pouvait donc contourner
                // sa gamelle pour manger à un mètre d'elle, ce qui donnait à la fois « il ne
                // va pas droit » et « il mange à côté ».
                //
                // Il se tourne quand même vers elle en arrivant : le contournement d'un
                // obstacle peut l'avoir fait arriver de biais.
                agent.GoTo(fixture.transform.position, () =>
                {
                    // L'eau se boit, elle ne se mange pas. Les deux meubles passaient par
                    // la même séquence, donc par l'animation du repas : le chien mâchait
                    // son écuelle. Le clip existait pourtant dans le pack.
                    //
                    // Durée nulle dans les deux cas : la séquence dure le temps du clip.
                    // Les 2,4 s qu'on passait ici coupaient l'animation de 170 images aux
                    // deux tiers.
                    System.Action finished = () =>
                    {
                        fixture.SetFilled(false);

                        // La coque a pu être rendue au pool pendant le repas.
                        if (view.IsBound)
                        {
                            ReportCare(view.Instance.Id, StayTaskType.Feed);
                        }

                        if (wander != null)
                        {
                            wander.Resume();
                        }

                        Save();
                        Changed?.Invoke();
                    };

                    if (fixture.Kind == Interactions.FixtureKind.Ecuelle)
                    {
                        view.PlayDrink(finished);
                    }
                    else
                    {
                        view.PlayEat(0f, finished);
                    }
                }, fixture.transform.position, stopDistance: view.MuzzleDistance);

                return true;
            }

            return false;
        }

        /// <summary>
        /// La brosse passe sur le pelage. Ce n'est pas le contact qui brosse mais le
        /// **trajet** : poser la brosse et attendre ne donne rien, taper non plus.
        /// </summary>
        public void DragOverDog(Interactions.ToolKind tool, DogView view, Vector3 movement)
        {
            if (tool != Interactions.ToolKind.Brosse || view == null || !view.IsBound)
            {
                return;
            }

            if (_brushedDogId != view.Instance.Id)
            {
                _brushedDogId = view.Instance.Id;
                _brush.Reset();
            }

            // Les allers-retours se comptent le long du chien, pas d'un axe du monde :
            // sinon brosser un chien tourné vers la caméra ne compterait jamais.
            if (_brush.Stroke(movement, view.transform.right) <= 0f)
            {
                return;
            }

            // Un coup de brosse toutes les trois dixièmes au plus. Le glissé produit un
            // évènement par image : sans ce frein, on entend un grésillement et non un
            // brossage.
            Audio.GameAudio.PlayThrottled(Audio.GameSound.Brosse, ref _nextBrushSound, 0.3f);

            Select(view);

            if (!_brush.IsDone)
            {
                return;
            }

            view.PlayReaction();
            ReportCare(view.Instance.Id, StayTaskType.Groom);
            _brush.Reset();
            _brushedDogId = null;
            Save();
            Changed?.Invoke();
        }

        /// <summary>Un objet lâché sur un chien : la balle.</summary>
        public bool DropOnDog(Interactions.ToolKind tool, DogView view)
        {
            if (view == null || !view.IsBound)
            {
                return false;
            }

            switch (tool)
            {
                case Interactions.ToolKind.Brosse:
                    // Le brossage se joue pendant le glisser. Lâcher la brosse sur un
                    // chien sans l'avoir promenée ne doit rien accorder.
                    _brush.Reset();
                    _brushedDogId = null;
                    return true;

                case Interactions.ToolKind.Balle:
                    // Poser la balle sur le chien plutôt que de la lancer : il la prend,
                    // la secoue, et c'est tout. C'est le lot de consolation d'un geste
                    // sans élan, pas le vrai jeu — celui-là passe par ThrowBall.
                    Select(view);
                    view.PlayWithToy(() => RewardPlay(view));
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>
        /// Lance la balle et envoie le chien la chercher. Ticket J1-11.
        ///
        /// Le point d'arrivée est décidé par le geste, pas ici : c'est l'étagère qui
        /// mesure la direction et la vitesse du doigt. Cette méthode ne s'occupe que de
        /// ce qui suit l'atterrissage.
        /// </summary>
        public bool ThrowBall(Transform prop, Vector3 landing, float groundHeight)
        {
            var view = Selected;

            if (prop == null || view == null || !view.IsBound)
            {
                return false;
            }

            var ball = prop.GetComponent<Interactions.ThrownBall>();

            if (ball == null)
            {
                ball = prop.gameObject.AddComponent<Interactions.ThrownBall>();
            }

            ball.Configure(groundHeight);

            // Détachée de l'étagère : elle vit dans le monde jusqu'à ce qu'on quitte la
            // chambre. C'est ce qui permet de la relancer sans repasser par l'étagère.
            prop.SetParent(null, true);

            // Le chien rapporte là où il se tenait au lancer, pas au point de départ de
            // la balle : il revient vers son maître, pas vers l'endroit du geste.
            var home = view.transform.position;
            ball.Throw(landing, () => Fetch(view, ball, home));
            return true;
        }

        /// <summary>
        /// La séquence du rapport : courir, prendre, secouer, revenir, lâcher.
        ///
        /// Chaque étape s'enchaîne sur le rappel de la précédente plutôt que sur une
        /// machine à états : c'est le même patron que le repas, et il tient parce que
        /// <see cref="DogView"/> garantit son rappel même quand la séquence est coupée.
        /// </summary>
        private void Fetch(DogView view, Interactions.ThrownBall ball, Vector3 home)
        {
            var agent = view.GetComponent<Interactions.DogAgent>();

            if (agent == null || !view.IsBound)
            {
                return;
            }

            var wander = view.GetComponent<Interactions.DogWander>();
            wander?.Pause();

            agent.GoTo(ball.RestPosition, () =>
            {
                // La balle suit la gueule : accrochée au chien, devant lui et un peu
                // haut. Le squelette Synty n'expose pas de point d'attache utilisable
                // sans le mesurer os par os, et un décalage fixe se lit très bien à la
                // distance où la caméra se tient.
                ball.transform.SetParent(view.transform, true);
                ball.transform.localPosition = new Vector3(0f, 0.24f, 0.44f);

                view.PlayWithToy(() =>
                    agent.GoTo(home, () =>
                    {
                        ball.transform.SetParent(null, true);
                        ball.Settle();

                        RewardPlay(view);
                        wander?.Resume();
                    }, null, true));
            }, null, true);
        }

        /// <summary>
        /// Compte un jeu réussi. Le rendement décroît sur la même session, sinon relancer
        /// la balle vingt fois de suite remplirait la jauge sans que rien ne se passe.
        /// </summary>
        private void RewardPlay(DogView view)
        {
            if (!view.IsBound)
            {
                return;
            }

            Game.ReportPlay(view.Instance.Id);
            Save();
            Changed?.Invoke();
        }

        /// <summary>Caresse : un cœur, une réaction du chien, un peu d'affinité.</summary>
        public void Pet(DogView view)
        {
            if (view == null || !view.IsBound)
            {
                return;
            }

            Interactions.PetEffect.Spawn(
                view.OverheadPoint,
                view.Instance.Id.GetHashCode() % 100 / 100f);

            view.PlayReaction();
            view.Instance.AddAffinity(0.01f);
        }

        /// <param name="moveCamera">
        /// Faux quand la sélection vient du jeu et non du doigt. Le chien de la pièce
        /// qu'on regarde est choisi tout seul, pour que les outils soient là ; si cette
        /// sélection-là déplaçait la caméra, elle arracherait la joueuse à la pièce
        /// qu'elle vient de choisir aux flèches, ce qui est exactement ce qui arrivait.
        /// </param>
        public void Select(DogView view, bool moveCamera = true)
        {
            if (Selected == view)
            {
                return;
            }

            Selected = view;

            // Sélectionner un chien au doigt, c'est vouloir s'en occuper : la caméra
            // s'approche. Désélectionner revient au cadrage de la pièce.
            if (cameraRig != null && moveCamera)
            {
                if (view != null && view.IsBound)
                {
                    cameraRig.FocusOn(view.transform.position);
                }
                else
                {
                    cameraRig.ClearFocus();
                }
            }

            SelectionChanged?.Invoke(view);
        }

        // ------------------------------------------------------------ affichage

        /// <summary>
        /// Aligne les chiens visibles sur les données : sort ceux qui viennent d'arriver,
        /// range ceux qui sont partis. Idempotent, on peut l'appeler à volonté.
        /// </summary>
        public void SyncViews()
        {
            if (pool == null)
            {
                return;
            }

            var present = new HashSet<string>();

            foreach (var dog in Game.Save.Dogs)
            {
                present.Add(dog.Id);

                if (_views.ContainsKey(dog.Id) || !breeds.TryGet(dog.BreedId, out var breed))
                {
                    continue;
                }

                var anchor = GetAnchorFor(dog.Id);

                // Un chien sans chambre n'a pas de coque dans la pension.
                //
                // Il en avait une, posée à l'origine du monde faute d'ancrage : quatre
                // chiens empilés en (0, 0, 0), au milieu du couloir, sans que rien ne le
                // signale. La pension montre les chiens qu'elle héberge ; ceux qui ne sont
                // logés nulle part — un chiot qui vient de naître, un chien dont le séjour
                // s'achève — n'ont rien à y faire tant qu'on ne leur a pas donné de place.
                if (anchor == null)
                {
                    continue;
                }

                var view = pool.Get(dog, breed, PlaceInRoom(dog.Id, anchor), anchor.rotation);

                if (view == null)
                {
                    continue;
                }

                _views.Add(dog.Id, view);

                // La coque sort du pool avec les accessoires du chien précédent : elle
                // n'est remise en accord qu'ici, au moment où on sait enfin qui elle est.
                RefreshAccessories(view);

                // Un chien qu'on avait sorti se retrouve au jardin, pas dans sa chambre :
                // la scène est reconstruite à chaque démarrage, donc sans ce détour il
                // rentrerait tout seul pendant la nuit.
                if (IsOutside(view))
                {
                    PlaceInGarden(view);
                    continue;
                }

                // Le chien se promène chez lui, et sur toute sa chambre désormais : le
                // rayon valait 1,5 m dans une pièce de cinq, faute d'évitement — viser un
                // coin faisait traverser le lit. À 2 m, il occupe sa chambre au lieu de
                // tourner autour de son ancrage. Contrôlé sur quarante trajets tirés :
                // aucune traversée, aucun abandon.
                var wander = view.GetComponent<Interactions.DogWander>();

                if (wander != null && anchor != null)
                {
                    wander.SetArea(anchor.position, 2f);
                }
            }

            // Ceux qui ne sont plus dans les données sont partis.
            var gone = new List<string>();

            foreach (var pair in _views)
            {
                // Sans chambre non plus : un chien qu'on déloge doit disparaître de la
                // pension, et pas retomber à l'origine du monde.
                if (!present.Contains(pair.Key) ||
                    (GetAnchorFor(pair.Key) == null && !IsOutside(pair.Value)))
                {
                    pool.Release(pair.Value);
                    gone.Add(pair.Key);
                }
            }

            foreach (var id in gone)
            {
                _views.Remove(id);
            }
        }

        /// <summary>
        /// Où poser ce chien-là dans sa chambre.
        ///
        /// Le chenil et la suite accueillent deux ou trois pensionnaires — c'est leur
        /// raison d'être — et tous recevaient exactement le **même** point d'ancrage : ils
        /// apparaissaient donc l'un dans l'autre. Chacun est décalé selon son rang parmi
        /// les occupants, de part et d'autre de l'ancrage, sur la largeur de la chambre.
        /// </summary>
        private Vector3 PlaceInRoom(string dogId, Transform anchor)
        {
            var roomId = Game.Rooms.FindRoomOf(dogId);
            var state = roomId != null ? Game.Rooms.FindState(roomId) : null;

            if (state == null || state.OccupantDogIds.Count < 2)
            {
                return anchor.position;
            }

            var rank = state.OccupantDogIds.IndexOf(dogId);

            if (rank < 0)
            {
                return anchor.position;
            }

            // 0,9 m entre deux voisins : un chien fait deux mètres de long mais moins d'un
            // mètre de large, et les chambres font cinq mètres. Ils se côtoient sans se
            // chevaucher, et sans qu'aucun ne se retrouve contre un mur.
            var spread = (rank - (state.OccupantDogIds.Count - 1) * 0.5f) * 0.9f;

            // Et libre : l'écart de 90 cm posait un chien de la suite royale **dans** la
            // niche, relevé en jeu à 42 cm d'enfoncement, c'est-à-dire son corps entier.
            return Free(anchor.position + anchor.right * spread);
        }

        /// <summary>
        /// Où se trouve chaque chien, et où il devrait être.
        ///
        /// « Des chiens pas au bon endroit » ne se diagnostique pas sur une capture : on
        /// y voit deux chiens dans une chambre sans savoir lequel des deux y a sa place,
        /// ni si l'un est en train de traverser un mur ou simplement posé devant. La
        /// question se pose au jeu, qui connaît l'attribution des chambres.
        /// </summary>
        public string DescribePlacement()
        {
            var report = new System.Text.StringBuilder();
            report.AppendLine($"[Chiens] {_views.Count} coque(s) en scène.");

            foreach (var pair in _views)
            {
                var view = pair.Value;

                if (view == null || !view.IsBound)
                {
                    report.AppendLine($"  {pair.Key} : coque non liée.");
                    continue;
                }

                var roomId = Game.Rooms.FindRoomOf(pair.Key);
                var anchor = GetAnchorFor(pair.Key);
                var here = view.transform.position;

                var ecart = anchor != null
                    ? Vector3.Distance(new Vector3(here.x, 0f, here.z),
                        new Vector3(anchor.position.x, 0f, anchor.position.z))
                    : -1f;

                report.AppendLine($"  {view.Instance.DisplayName,-12} chambre {roomId ?? "(aucune)"}" +
                                  $"  ancre {(anchor != null ? anchor.position.ToString("0.0") : "(aucune)")}" +
                                  $"  position {here.ToString("0.0")}" +
                                  $"  écart {ecart:0.00} m");
            }

            // Et le point qui compte : deux chiens dans la même chambre.
            var parRoom = new Dictionary<string, int>();

            foreach (var pair in _views)
            {
                var roomId = Game.Rooms.FindRoomOf(pair.Key) ?? "(aucune)";
                parRoom.TryGetValue(roomId, out var count);
                parRoom[roomId] = count + 1;
            }

            // Comparé à la **capacité** de la chambre et non à un, sinon la sonde crie au
            // doublon sur le chenil et la suite royale, qui accueillent deux et trois
            // pensionnaires par conception. Une sonde qui signale un défaut là où il n'y
            // en a pas fait perdre autant de temps qu'une qui n'en signale aucun.
            foreach (var entry in parRoom)
            {
                var capacity = 1;

                for (var i = 0; roomDefinitions != null && i < roomDefinitions.Length; i++)
                {
                    if (roomDefinitions[i] != null && roomDefinitions[i].RoomId == entry.Key)
                    {
                        capacity = roomDefinitions[i].Capacity;
                        break;
                    }
                }

                if (entry.Value > capacity)
                {
                    report.AppendLine($"  SURCHARGE : {entry.Value} chiens dans « {entry.Key} », " +
                                      $"qui en accueille {capacity}.");
                }
            }

            return report.ToString();
        }

        private Transform GetAnchorFor(string dogId)
        {
            var roomId = Game.Rooms.FindRoomOf(dogId);

            if (roomId == null || roomAnchors == null)
            {
                return null;
            }

            for (var i = 0; i < roomDefinitions.Length && i < roomAnchors.Length; i++)
            {
                if (roomDefinitions[i] != null && roomDefinitions[i].RoomId == roomId)
                {
                    return roomAnchors[i];
                }
            }

            return null;
        }
    }
}
