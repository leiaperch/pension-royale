using System;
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

        [Header("Scène")]
        [SerializeField] private DogPool pool;
        [SerializeField] private CameraRig cameraRig;
        [SerializeField] private UI.ToolTrayUI toolTray;

        [SerializeField, Tooltip("Un point d'ancrage par chambre, dans le même ordre que " +
                                 "les définitions. Le chien s'y tient.")]
        private Transform[] roomAnchors;

        [Header("Sauvegarde")]
        [SerializeField, Tooltip("Vide = chemin par défaut. Utile pour tester sans écraser sa partie.")]
        private string saveFileName = "";

        public PensionGame Game { get; private set; }

        /// <summary>Chien actuellement sélectionné, null si aucun.</summary>
        public DogView Selected { get; private set; }

        public event Action<DogView> SelectionChanged;
        public event Action Changed;

        private readonly Dictionary<string, DogView> _views = new Dictionary<string, DogView>();
        private readonly IGameClock _clock = new SystemGameClock();
        private string SavePath => string.IsNullOrEmpty(saveFileName)
            ? SaveSystem.DefaultPath
            : System.IO.Path.Combine(Application.persistentDataPath, saveFileName);

        private void Awake()
        {
            var save = SaveSystem.Load(SavePath) ?? new SaveGame();
            Game = new PensionGame(save, breeds, traits, needSettings, roomDefinitions, decorItems);

            if (cameraRig != null)
            {
                cameraRig.Tapped += OnTapped;
            }
        }

        private void Start()
        {
            Game.EnsureFirstArrival(_clock.UtcNow);
            Game.Tick(_clock.UtcNow);
            SyncViews();
        }

        private void OnDestroy()
        {
            if (cameraRig != null)
            {
                cameraRig.Tapped -= OnTapped;
            }
        }

        private void Update()
        {
            Game.Tick(_clock.UtcNow);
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

        /// <summary>Signale un soin sur le chien sélectionné.</summary>
        public void Care(StayTaskType type)
        {
            if (Selected == null || !Selected.IsBound)
            {
                return;
            }

            Game.ReportCare(Selected.Instance.Id, type);
            Save();
            Changed?.Invoke();
        }

        public bool EndStay(string dogId)
        {
            if (!Game.EndStay(dogId, out _))
            {
                return false;
            }

            if (Selected != null && Selected.IsBound && Selected.Instance.Id == dogId)
            {
                Select(null);
            }

            SyncViews();
            Save();
            Changed?.Invoke();
            return true;
        }

        // ----------------------------------------------------------- sélection

        private void OnTapped(Collider collider)
        {
            var tool = toolTray != null ? toolTray.Current : UI.CareTool.Aucun;
            var view = collider != null ? collider.GetComponentInParent<DogView>() : null;
            var fixture = collider != null ? collider.GetComponentInParent<Interactions.RoomFixture>() : null;

            // Un objet en main change le sens du geste : on ne caresse plus, on s'en sert.
            if (tool != UI.CareTool.Aucun)
            {
                if (fixture != null)
                {
                    UseOnFixture(tool, fixture);
                    return;
                }

                if (view != null && view.IsBound)
                {
                    UseOnDog(tool, view);
                    Select(view);
                    return;
                }
            }

            // Mains vides : toucher un chien, c'est le caresser. À chaque fois, même s'il
            // est déjà sélectionné : c'est le geste le plus fréquent du jeu.
            if (view != null && view.IsBound)
            {
                Pet(view);
            }

            Select(view);
        }

        /// <summary>
        /// Remplir une gamelle, puis appeler le chien de la chambre. C'est le déroulé
        /// complet : sortir les croquettes, les verser, appeler.
        /// </summary>
        private void UseOnFixture(UI.CareTool tool, Interactions.RoomFixture fixture)
        {
            var expected = tool == UI.CareTool.Croquettes ? Interactions.FixtureKind.Gamelle
                         : tool == UI.CareTool.Eau ? Interactions.FixtureKind.Ecuelle
                         : Interactions.FixtureKind.Panier;

            if (fixture.Kind != expected)
            {
                return;
            }

            fixture.SetFilled(true);
            CallDogTo(fixture);
        }

        private void CallDogTo(Interactions.RoomFixture fixture)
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

                agent.GoTo(fixture.UsePosition, () =>
                {
                    view.PlayEat(2.4f, () =>
                    {
                        fixture.SetFilled(false);
                        Care(fixture.Kind == Interactions.FixtureKind.Gamelle
                            ? StayTaskType.Feed
                            : StayTaskType.Feed);
                    });
                });

                return;
            }
        }

        private void UseOnDog(UI.CareTool tool, DogView view)
        {
            switch (tool)
            {
                case UI.CareTool.Brosse:
                    view.PlayReaction();
                    Select(view);
                    Care(StayTaskType.Groom);
                    break;

                case UI.CareTool.Balle:
                    view.PlayReaction();
                    Select(view);
                    Care(StayTaskType.Play);
                    break;
            }
        }

        /// <summary>Caresse : un cœur, une réaction du chien, un peu d'affinité.</summary>
        public void Pet(DogView view)
        {
            if (view == null || !view.IsBound)
            {
                return;
            }

            Interactions.PetEffect.Spawn(
                view.transform.position + Vector3.up * 1.1f,
                view.Instance.Id.GetHashCode() % 100 / 100f);

            view.PlayReaction();
            view.Instance.AddAffinity(0.01f);
        }

        public void Select(DogView view)
        {
            if (Selected == view)
            {
                return;
            }

            Selected = view;

            // Sélectionner un chien, c'est vouloir s'en occuper : la caméra plonge sur
            // sa chambre. Désélectionner ramène à la vue d'ensemble.
            if (cameraRig != null)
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
                var view = pool.Get(dog, breed,
                    anchor != null ? anchor.position : Vector3.zero,
                    anchor != null ? anchor.rotation : Quaternion.identity);

                if (view != null)
                {
                    _views.Add(dog.Id, view);
                }
            }

            // Ceux qui ne sont plus dans les données sont partis.
            var gone = new List<string>();

            foreach (var pair in _views)
            {
                if (!present.Contains(pair.Key))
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
