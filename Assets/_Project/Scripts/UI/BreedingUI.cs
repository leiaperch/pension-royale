using System;
using System.Collections.Generic;
using PensionRoyale.Breeding;
using PensionRoyale.Dogs;
using PensionRoyale.Interactions;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>
    /// L'élevage, des deux côtés de la porte. GDD §4.6.
    ///
    /// **Deux modes dans une seule classe, et c'est délibéré** : les deux faces d'un même
    /// passage tiennent en une trentaine de lignes chacune, et un composant Unity doit
    /// vivre dans un fichier qui porte son nom — les séparer coûterait un second fichier
    /// pour un bouton. Le mode est déterminé par ce qui est câblé :
    ///
    /// - <see cref="starter"/> renseigné → **la station**, dans la scène d'élevage : deux
    ///   emplacements de parents, le verdict du couple, les portées en cours.
    /// - <see cref="runner"/> renseigné → **la porte**, dans la pension : un seul bouton,
    ///   qui n'apparaît que lorsqu'on se tient dans la salle d'élevage.
    ///
    /// Comme partout ailleurs, un couple refusé n'est jamais un bouton grisé : l'écran dit
    /// pourquoi, avec le motif de <see cref="BreedingRules.Explain"/>.
    /// </summary>
    public class BreedingUI : MonoBehaviour
    {
        /// <summary>Ce que le catalogue du bas montre : les chiens, ou les portées en cours.</summary>
        private enum Shelf
        {
            Chiens,
            Portees
        }

        [SerializeField, Tooltip("Mode station : le pivot de la scène d'élevage.")]
        private BreedingSceneStarter starter;

        [SerializeField, Tooltip("Mode porte : la partie en cours, côté pension.")]
        private PensionRunner runner;

        [SerializeField, Tooltip("Mode porte : le repère de la salle d'élevage dans la pension.")]
        private Transform roomAnchor;

        [SerializeField] private Camera worldCamera;

        /// <summary>
        /// Largeur des deux barres. La scène d'élevage n'a ni bandeau ni boutique dans les
        /// coins, mais on garde la largeur de l'aménagement : au-delà, les fiches des bords
        /// tombent dans les zones que le pouce atteint mal sur un téléphone tenu à deux mains.
        /// </summary>
        private const float BarWidth = 1440f;

        private RectTransform _door;
        private RectTransform _panel;
        private RectTransform _topBar;
        private RectTransform _actionBar;
        private RectTransform _actionRow;
        private RectTransform _shelf;
        private RectTransform _shelfList;
        private RectTransform _outlook;
        private RectTransform _outlookBody;
        private Button _slotOne;
        private Button _slotTwo;

        private readonly List<GameObject> _cards = new List<GameObject>();
        private readonly List<GameObject> _actions = new List<GameObject>();
        private readonly List<GameObject> _outlookRows = new List<GameObject>();

        /// <summary>
        /// Les deux parents choisis, dans l'ordre où la joueuse les a désignés — et non
        /// mère puis père. <see cref="PensionGame.StartLitter"/> remet l'ascendance
        /// d'aplomb à partir du sexe : imposer un ordre ici obligerait à savoir laquelle
        /// des deux est la femelle avant même d'avoir le droit de les rapprocher.
        /// </summary>
        private string _firstId;
        private string _secondId;

        /// <summary>L'emplacement que le prochain choix remplit : 0 ou 1.</summary>
        private int _activeSlot;

        private Shelf _shelfMode = Shelf.Chiens;
        private float _nextPoll;

        private bool IsStation => starter != null;

        private void Awake()
        {
            if (IsStation)
            {
                BuildStation();
                return;
            }

            BuildDoor();
        }

        private void OnEnable()
        {
            if (IsStation)
            {
                Refresh();
                return;
            }

            if (runner != null)
            {
                runner.ModeChanged += UpdateDoor;
            }

            UpdateDoor();
        }

        private void OnDisable()
        {
            if (!IsStation && runner != null)
            {
                runner.ModeChanged -= UpdateDoor;
            }
        }

        private void Update()
        {
            if (Time.time < _nextPoll)
            {
                return;
            }

            _nextPoll = Time.time + 0.25f;

            if (!IsStation)
            {
                // La caméra se déplace sans rien signaler : la porte doit se montrer et se
                // cacher au fil de la visite, comme la fiche du chien suit la pièce.
                UpdateDoor();
                return;
            }

            // Le temps restant d'une portée s'écoule tout seul : sans ce battement, il
            // resterait figé sur la valeur qu'il avait à l'ouverture de l'écran.
            if (_shelfMode == Shelf.Portees)
            {
                Refresh();
            }
        }

        // ------------------------------------------------------------------- porte

        /// <summary>
        /// La porte n'est là que quand on est dans la salle : même critère que la sélection
        /// automatique du runner, l'ancrage le plus proche du point visé. Un bouton
        /// d'élevage affiché depuis la salle de bain n'aurait aucun sens, et la salle
        /// perdrait la seule chose qui la distingue.
        /// </summary>
        private void UpdateDoor()
        {
            if (_door == null || runner == null)
            {
                return;
            }

            _door.gameObject.SetActive(!runner.IsFurnishing && InRoom());
        }

        private bool InRoom()
        {
            var camera = worldCamera != null ? worldCamera : Camera.main;

            if (camera == null || roomAnchor == null)
            {
                return false;
            }

            var looked = camera.transform.position + camera.transform.forward * 4f;
            var delta = roomAnchor.position - looked;
            delta.y = 0f;

            return delta.sqrMagnitude < 2.6f * 2.6f;
        }

        private void EnterBreedingScene()
        {
            if (runner == null || runner.Game == null)
            {
                return;
            }

            // La partie est sauvegardée avant de quitter la scène : le changement de scène
            // détruit tout, et perdre une journée de soins parce qu'on est allé voir la
            // salle d'élevage serait difficile à pardonner. Même précaution qu'au bain.
            runner.Save();

            BreedingHandoff.Request(runner.Game);
            SceneManager.LoadScene(BreedingHandoff.BreedingScene);
        }

        private void BuildDoor()
        {
            var canvas = GetComponentInParent<Canvas>();
            var parent = canvas != null ? canvas.transform : transform;

            // Bas droite, au-dessus de « Boutique » : c'est le coin des départs, et le seul
            // ancrage libre. Voir l'inventaire complet dans la passation.
            // Turquoise et non or : l'or de la pension est déjà pris par « Accepter » à
            // l'accueil, et deux actions principales sur le même écran n'en font aucune.
            var button = UIKit.PillButton(parent, "Élevage", new Vector2(240f, 72f),
                UIKit.Teal, UIKit.TealDark, Color.white, EnterBreedingScene);

            button.gameObject.name = "Bouton Élevage";
            _door = button.GetComponent<RectTransform>();
            _door.anchorMin = new Vector2(1f, 0f);
            _door.anchorMax = new Vector2(1f, 0f);
            _door.pivot = new Vector2(1f, 0f);
            _door.anchoredPosition = new Vector2(-32f, 116f);
            _door.gameObject.SetActive(false);
        }

        // -------------------------------------------------------------- sélection

        private void Assign(string dogId)
        {
            if (_activeSlot == 0)
            {
                _firstId = dogId;
            }
            else
            {
                _secondId = dogId;
            }

            // Le doigt passe tout seul à l'emplacement vide : choisir deux chiens demande
            // alors deux tapotements, et non quatre en comptant les allers-retours vers
            // les emplacements.
            if (_activeSlot == 0 && string.IsNullOrEmpty(_secondId))
            {
                _activeSlot = 1;
            }
            else if (_activeSlot == 1 && string.IsNullOrEmpty(_firstId))
            {
                _activeSlot = 0;
            }

            ShowParents();
            Refresh();
        }

        private void Release(string dogId)
        {
            if (_firstId == dogId)
            {
                _firstId = null;
                _activeSlot = 0;
            }

            if (_secondId == dogId)
            {
                _secondId = null;
                _activeSlot = 1;
            }

            ShowParents();
            Refresh();
        }

        private void SelectSlot(int slot)
        {
            _activeSlot = slot;
            Refresh();
        }

        private void ShowParents()
        {
            starter.ShowParent(0, starter.Find(_firstId));
            starter.ShowParent(1, starter.Find(_secondId));
        }

        private string SlotDog(int slot) => slot == 0 ? _firstId : _secondId;

        private bool BothChosen =>
            !string.IsNullOrEmpty(_firstId) && !string.IsNullOrEmpty(_secondId);

        /// <summary>Le verdict du couple, ou null tant qu'il n'y a pas deux chiens.</summary>
        private PairingResult? Verdict() =>
            BothChosen ? starter.CanPair(_firstId, _secondId) : (PairingResult?)null;

        // --------------------------------------------------------------- affichage

        private void Refresh()
        {
            if (!IsStation)
            {
                return;
            }

            ClearRows(_cards);
            ClearRows(_actions);
            ClearRows(_outlookRows);

            PaintSlots();
            BuildActions();
            BuildOutlook();

            if (_shelfMode == Shelf.Portees)
            {
                BuildLitterCards();
                return;
            }

            BuildDogCards();
        }

        private void ClearRows(List<GameObject> rows)
        {
            foreach (var row in rows)
            {
                Destroy(row);
            }

            rows.Clear();
        }

        private void BuildActions()
        {
            var verdict = Verdict();
            _actions.Add(Note(NoteText(verdict)));

            var held = SlotDog(_activeSlot);

            if (!string.IsNullOrEmpty(held))
            {
                _actions.Add(UIKit.PillButton(_actionRow, "Retirer", new Vector2(180f, 60f),
                    UIKit.Coral, new Color(0.62f, 0.2f, 0.1f), Color.white,
                    () => Release(held)).gameObject);
            }

            _actions.Add(UIKit.PillButton(_actionRow,
                _shelfMode == Shelf.Portees ? "Les chiens" : $"Portées · {starter.Litters.Count}",
                new Vector2(240f, 60f), UIKit.Teal, UIKit.TealDark, Color.white, () =>
                {
                    _shelfMode = _shelfMode == Shelf.Portees ? Shelf.Chiens : Shelf.Portees;
                    Refresh();
                }).gameObject);

            if (verdict == null)
            {
                return;
            }

            if (verdict == PairingResult.Ok)
            {
                // L'unique action en or de l'écran : ce qu'on est venu faire.
                _actions.Add(UIKit.PillButton(_actionRow, "Engager la portée",
                    new Vector2(340f, 60f), UIKit.Gold, UIKit.GoldDark, UIKit.Ink,
                    () => starter.EngageAndReturn(_firstId, _secondId)).gameObject);

                return;
            }

            var reason = UIKit.Label(_actionRow, BreedingRules.Explain(verdict.Value), 20,
                UIKit.Coral, TextAnchor.MiddleCenter);
            reason.rectTransform.sizeDelta = new Vector2(340f, 60f);
            _actions.Add(reason.gameObject);
        }

        private string NoteText(PairingResult? verdict)
        {
            if (!starter.HasGame)
            {
                return "Aucune partie en cours : revenir à la pension.";
            }

            if (_shelfMode == Shelf.Portees)
            {
                return starter.Litters.Count > 0
                    ? "Les portées en cours, et ce qu'il reste à attendre."
                    : "Aucune portée en cours pour l'instant.";
            }

            if (verdict == null)
            {
                return string.IsNullOrEmpty(_firstId) && string.IsNullOrEmpty(_secondId)
                    ? "Choisis deux chiens, un par coussin."
                    : "Choisis un second chien.";
            }

            return verdict == PairingResult.Ok
                ? "Ces deux-là peuvent avoir une portée."
                : "Ce couple ne peut pas :";
        }

        // ----------------------------------------------------------- les chances

        /// <summary>
        /// Ce que donnerait la portée, entre les deux tapis. Sans ça on forme un couple à
        /// l'aveugle : la robe est justement ce qui donne envie d'une portée de plus, et
        /// elle ne se devine pas en regardant les parents.
        ///
        /// Le panneau n'apparaît qu'une fois **les deux** parents posés : avant, il n'y a
        /// rien à calculer, et un cadre vide au milieu de l'écran masquerait les chiens
        /// pour ne rien dire.
        /// </summary>
        private void BuildOutlook()
        {
            var a = starter.Find(_firstId);
            var b = starter.Find(_secondId);
            var visible = a != null && b != null;

            _outlook.gameObject.SetActive(visible);

            if (!visible)
            {
                return;
            }

            var mother = LitterOutlook.MotherOf(a, b);
            var father = LitterOutlook.FatherOf(a, b);

            if (mother == null)
            {
                // Deux chiens du même sexe : il n'y a pas de portée à décrire, et inventer
                // une mère pour remplir le cadre serait un affichage qui ment.
                OutlookLine("Il faut une femelle et un mâle\npour qu'il y ait une portée.", 20,
                    UIKit.Coral, 60f);

                return;
            }

            var motherBreed = starter.BreedOf(mother);
            var fatherBreed = starter.BreedOf(father);

            OutlookHeader("ROBE DU CHIOT");
            BuildCoatRows(mother, father, motherBreed);

            OutlookHeader("CARACTÈRE");
            BuildTemperamentRows(motherBreed, fatherBreed);

            OutlookHeader("RACE");

            // Le code ne connaît qu'un cas : même race des deux côtés, ou celle de la mère.
            // Le bâtard du GDD n'existe pas encore, et annoncer un pourcentage de croisement
            // serait inventer une règle que la fabrique n'applique pas.
            OutlookLine(mother.BreedId == father.BreedId
                    ? $"{starter.BreedName(mother)}, comme ses deux parents."
                    : $"{starter.BreedName(mother)}, la race de la mère : le croisement\n" +
                      "de deux races n'existe pas encore.",
                18, UIKit.Ink, 46f);
        }

        /// <summary>
        /// Les robes possibles et leurs chances. Une jauge plutôt qu'un simple pourcentage :
        /// à côté les unes des autres, elles se comparent d'un coup d'œil, ce qui est
        /// exactement la question qu'on se pose.
        ///
        /// Pas de pastille de teinte, contrairement aux peintures de l'aménagement : les
        /// matériaux de robe sont texturés et leur couleur de base est blanche sur les
        /// quatre races (mesuré). Une pastille montrerait donc quatre carrés blancs.
        /// </summary>
        private void BuildCoatRows(DogInstance mother, DogInstance father, BreedDefinition breed)
        {
            var count = breed != null ? breed.CoatVariants.Count : 0;
            var chances = LitterOutlook.Coats(mother, father, count);

            if (chances.Count == 0)
            {
                OutlookLine("Robes inconnues : la race n'en déclare aucune.", 18, UIKit.Coral, 30f);
                return;
            }

            foreach (var chance in chances)
            {
                var row = UIKit.Rect(_outlookBody, "Robe", new Vector2(480f, 40f));
                _outlookRows.Add(row.gameObject);

                var name = UIKit.Label(row, $"Robe {chance.CoatIndex + 1}", 19, UIKit.Ink);
                name.rectTransform.anchorMin = new Vector2(0f, 0f);
                name.rectTransform.anchorMax = new Vector2(0f, 1f);
                name.rectTransform.pivot = new Vector2(0f, 0.5f);
                name.rectTransform.sizeDelta = new Vector2(110f, 0f);
                name.rectTransform.anchoredPosition = Vector2.zero;

                var gauge = UIKit.Gauge(row, new Vector2(250f, 22f), UIKit.Teal);
                gauge.fillAmount = chance.Probability;

                var gaugeRoot = (RectTransform)gauge.rectTransform.parent;
                gaugeRoot.anchorMin = new Vector2(0f, 0.5f);
                gaugeRoot.anchorMax = new Vector2(0f, 0.5f);
                gaugeRoot.pivot = new Vector2(0f, 0.5f);
                gaugeRoot.anchoredPosition = new Vector2(112f, 0f);

                var percent = UIKit.Label(row,
                    $"{Mathf.RoundToInt(chance.Probability * 100f)} %", 19, UIKit.Ink,
                    TextAnchor.MiddleRight);
                percent.rectTransform.anchorMin = new Vector2(1f, 0f);
                percent.rectTransform.anchorMax = new Vector2(1f, 1f);
                percent.rectTransform.pivot = new Vector2(1f, 0.5f);
                percent.rectTransform.sizeDelta = new Vector2(110f, 0f);
                percent.rectTransform.anchoredPosition = Vector2.zero;
            }
        }

        /// <summary>
        /// Le caractère attendu, en fourchette. La fabrique fait la moyenne des parents et
        /// la fait dériver de ± 0,15 sur chaque axe : on annonce donc la moyenne, et les
        /// deux mots que la dérive peut atteindre.
        /// </summary>
        private void BuildTemperamentRows(BreedDefinition motherBreed, BreedDefinition fatherBreed)
        {
            if (motherBreed == null || fatherBreed == null)
            {
                OutlookLine("Caractère inconnu : race absente du catalogue.", 18, UIKit.Coral, 30f);
                return;
            }

            var average = LitterOutlook.Expected(motherBreed.Temperament, fatherBreed.Temperament);

            OutlookLine("Énergie · " + Spread(average.energy, v => new Temperament(v, 0f, 0f).DescribeEnergy),
                18, UIKit.Ink, 28f);
            OutlookLine("Sociabilité · " + Spread(average.sociability, v => new Temperament(0f, v, 0f).DescribeSociability),
                18, UIKit.Ink, 28f);
            OutlookLine("Caractère · " + Spread(average.dominance, v => new Temperament(0f, 0f, v).DescribeDominance),
                18, UIKit.Ink, 28f);

            // Le tempérament vit sur la **race** et non sur l'individu : deux chiens de la
            // même race ont exactement le même. Le dire plutôt que de laisser croire qu'on
            // a choisi ces deux parents-là pour leur caractère.
            if (motherBreed.BreedId == fatherBreed.BreedId)
            {
                OutlookLine("Les deux parents sont de la même race : le caractère\n" +
                            "vient d'elle, pas d'eux.", 16,
                    new Color(0.45f, 0.42f, 0.36f), 42f);
            }
        }

        /// <summary>
        /// Le mot du milieu, et les deux bornes quand la dérive peut faire changer de mot.
        /// « Vif » tout court quand les bornes retombent sur le même mot : afficher
        /// « Vif (de Vif à Vif) » ferait passer une certitude pour une hésitation.
        /// </summary>
        private static string Spread(float average, System.Func<float, string> describe)
        {
            LitterOutlook.Range(average, out var low, out var high);

            var middle = describe(average);
            var lowWord = describe(low);
            var highWord = describe(high);

            if (lowWord == highWord)
            {
                return middle;
            }

            return lowWord == middle || highWord == middle
                ? $"{middle}, parfois {(lowWord == middle ? highWord : lowWord)}"
                : $"{middle}, de {lowWord} à {highWord}";
        }

        private void OutlookHeader(string content) =>
            OutlookLine(content, 17, new Color(0.45f, 0.42f, 0.36f), 26f);

        private void OutlookLine(string content, int size, Color colour, float height)
        {
            var label = UIKit.Label(_outlookBody, content, size, colour,
                TextAnchor.MiddleLeft, size >= 18 ? FontStyle.Bold : FontStyle.Normal);
            label.rectTransform.sizeDelta = new Vector2(480f, height);
            _outlookRows.Add(label.gameObject);
        }

        private GameObject Note(string content)
        {
            var note = UIKit.Label(_actionRow, content, 22, UIKit.Cream,
                TextAnchor.MiddleLeft, FontStyle.Normal);
            note.rectTransform.sizeDelta = new Vector2(600f, 60f);
            return note.gameObject;
        }

        // --- catalogue ---

        private void BuildDogCards()
        {
            foreach (var dog in starter.Residents())
            {
                BuildDogCard(dog);
            }
        }

        private void BuildDogCard(DogInstance dog)
        {
            var content = BuildCard(dog.DisplayName,
                $"{starter.BreedName(dog)}\n{SexLabel(dog.Sex)}");

            var affinity = Mathf.Clamp01(dog.Affinity);
            var gauge = UIKit.Gauge(content, new Vector2(250f, 24f), UIKit.Teal);
            gauge.fillAmount = affinity;

            var gaugeRoot = (RectTransform)gauge.rectTransform.parent;
            gaugeRoot.anchorMin = new Vector2(0.5f, 0f);
            gaugeRoot.anchorMax = new Vector2(0.5f, 0f);
            gaugeRoot.pivot = new Vector2(0.5f, 0f);
            gaugeRoot.anchoredPosition = new Vector2(0f, 100f);

            // Le chiffre en plus de la jauge : le seuil d'affinité est une valeur précise
            // (50 %), et une barre à moitié pleine ne dit pas de quel côté on est.
            var value = UIKit.Label(content, $"Affinité {Mathf.RoundToInt(affinity * 100f)} %",
                16, new Color(0.45f, 0.42f, 0.36f), TextAnchor.MiddleCenter, FontStyle.Normal);
            value.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            value.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            value.rectTransform.pivot = new Vector2(0.5f, 0f);
            value.rectTransform.sizeDelta = new Vector2(250f, 22f);
            value.rectTransform.anchoredPosition = new Vector2(0f, 74f);

            var id = dog.Id;

            if (id == _firstId || id == _secondId)
            {
                AddCardButton(content, "L'enlever", () => Release(id));
                return;
            }

            if (starter.IsExpecting(id))
            {
                AddCardReason(content, "Portée\nen cours");
                return;
            }

            AddCardButton(content, "Le choisir", () => Assign(id));
        }

        private void BuildLitterCards()
        {
            var litters = starter.Litters;
            var now = DateTime.UtcNow;

            for (var i = 0; i < litters.Count; i++)
            {
                var litter = litters[i];
                var mother = starter.Find(litter.MotherId);
                var father = starter.Find(litter.FatherId);
                var remaining = litter.Remaining(now);

                var content = BuildCard(mother != null ? mother.DisplayName : "—",
                    $"avec {(father != null ? father.DisplayName : "—")}");

                var countdown = UIKit.Label(content, Countdown(remaining), 26,
                    remaining > TimeSpan.Zero ? UIKit.Ink : UIKit.GoldDark,
                    TextAnchor.MiddleCenter);
                countdown.rectTransform.anchorMin = new Vector2(0.5f, 0f);
                countdown.rectTransform.anchorMax = new Vector2(0.5f, 0f);
                countdown.rectTransform.pivot = new Vector2(0.5f, 0f);
                countdown.rectTransform.sizeDelta = new Vector2(250f, 56f);
                countdown.rectTransform.anchoredPosition = new Vector2(0f, 40f);
            }
        }

        /// <summary>
        /// Le temps restant, à la précision qu'on peut lire : les heures tant qu'il en
        /// reste, les minutes ensuite. Afficher les secondes d'une attente de douze heures
        /// donnerait un chiffre qui bouge sans qu'on apprenne rien.
        /// </summary>
        private static string Countdown(TimeSpan remaining)
        {
            if (remaining <= TimeSpan.Zero)
            {
                return "À naître";
            }

            if (remaining.TotalHours >= 1d)
            {
                return $"{(int)remaining.TotalHours} h {remaining.Minutes:00}";
            }

            return remaining.TotalMinutes >= 1d
                ? $"{(int)remaining.TotalMinutes} min"
                : $"{remaining.Seconds} s";
        }

        private static string SexLabel(DogSex sex) => sex == DogSex.Femelle ? "Femelle" : "Mâle";

        // --------------------------------------------------------------- fabrique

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

        private void AddCardButton(RectTransform card, string label,
            UnityEngine.Events.UnityAction action)
        {
            var button = UIKit.PillButton(card, label, new Vector2(250f, 56f),
                UIKit.Teal, UIKit.TealDark, Color.white, action);

            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 8f);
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

        // ---------------------------------------------------------------- montage

        private void BuildStation()
        {
            var canvas = GetComponentInParent<Canvas>();
            var parent = canvas != null ? canvas.transform : transform;

            _panel = UIKit.Rect(parent, "Station", Vector2.zero);
            _panel.anchorMin = Vector2.zero;
            _panel.anchorMax = Vector2.one;
            _panel.offsetMin = Vector2.zero;
            _panel.offsetMax = Vector2.zero;

            BuildTopBar();
            BuildOutlookPanel();
            BuildActionBar();
            BuildShelf();
        }

        /// <summary>
        /// Le panneau des chances, au **milieu**, entre les deux tapis.
        ///
        /// Sa largeur est mesurée en jeu, pas calculée : à 560 de large et avec les chiens
        /// posés à x = ±1,25 m, leur emprise projetée mordait de 38 px sur ses bords. Les
        /// deux se sont écartés — 520 ici, ±1,55 m là-bas — et la marge relevée est
        /// repassée en positif des deux côtés. Ne pas l'élargir sans refaire la mesure.
        ///
        /// En hauteur, il vit dans la bande libre entre la barre du haut (qui descend à
        /// +412) et la barre d'action (qui monte à -132) : 500 de haut centré à +140, donc
        /// de -110 à +390. Il ne recouvre aucune des deux.
        ///
        /// Il ne pose **aucune cible de clic** : c'est un panneau qui ne fait que dire, et
        /// les images de <see cref="UIKit"/> laissent passer le doigt. Le geste de caméra
        /// continue donc de fonctionner au travers.
        /// </summary>
        private void BuildOutlookPanel()
        {
            var content = UIKit.Surface(_panel, "Chances de la portée", new Vector2(520f, 500f),
                UIKit.Cream, new Color(0.72f, 0.66f, 0.55f), 5f, false);

            _outlook = content.parent.GetComponent<RectTransform>();
            _outlook.anchorMin = new Vector2(0.5f, 0.5f);
            _outlook.anchorMax = new Vector2(0.5f, 0.5f);
            _outlook.pivot = new Vector2(0.5f, 0.5f);
            _outlook.anchoredPosition = new Vector2(0f, 140f);

            var title = UIKit.Label(content, "LA PORTÉE", 22, UIKit.Ink, TextAnchor.UpperLeft);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.sizeDelta = new Vector2(0f, 34f);
            title.rectTransform.anchoredPosition = Vector2.zero;

            _outlookBody = UIKit.Rect(content, "Lignes", Vector2.zero);
            _outlookBody.anchorMin = Vector2.zero;
            _outlookBody.anchorMax = Vector2.one;
            _outlookBody.offsetMin = Vector2.zero;
            _outlookBody.offsetMax = new Vector2(0f, -38f);

            var layout = _outlookBody.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 3f;
            layout.childForceExpandWidth = false;
            layout.childControlWidth = false;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = false;
            layout.childAlignment = TextAnchor.UpperLeft;

            _outlook.gameObject.SetActive(false);
        }

        private void BuildTopBar()
        {
            var content = UIKit.Surface(_panel, "Barre", new Vector2(1180f, 104f),
                UIKit.Teal, UIKit.TealDark);

            _topBar = content.parent.GetComponent<RectTransform>();
            _topBar.anchorMin = new Vector2(0.5f, 1f);
            _topBar.anchorMax = new Vector2(0.5f, 1f);
            _topBar.pivot = new Vector2(0.5f, 1f);
            _topBar.anchoredPosition = new Vector2(0f, -24f);
            Block(_topBar);

            // La sortie en premier, et à gauche comme au bain : une scène dont on ne voit
            // pas la sortie est un piège, et celle du bain l'a été pendant des jours.
            var back = UIKit.PillButton(content, "Revenir", new Vector2(200f, 64f),
                UIKit.Coral, new Color(0.62f, 0.2f, 0.1f), Color.white,
                () => starter.ReturnToPension());
            var backRect = back.GetComponent<RectTransform>();
            backRect.anchorMin = new Vector2(0f, 0.5f);
            backRect.anchorMax = new Vector2(0f, 0.5f);
            backRect.pivot = new Vector2(0f, 0.5f);
            backRect.anchoredPosition = new Vector2(8f, 0f);

            var title = UIKit.Label(content, "ÉLEVAGE", 22, Color.white, TextAnchor.MiddleCenter);
            title.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            title.rectTransform.sizeDelta = new Vector2(250f, 64f);
            title.rectTransform.anchoredPosition = new Vector2(-251f, 0f);

            // Les deux emplacements disent où l'on en est, et doivent rester visibles
            // pendant qu'on parcourt le catalogue du bas. Ils reprennent la place des
            // onglets de l'écran d'aménagement, au même endroit et à la même taille.
            _slotOne = UIKit.PillButton(content, "", new Vector2(280f, 64f),
                UIKit.TealLight, UIKit.TealDark, UIKit.Ink, () => SelectSlot(0));
            PlaceSlot(_slotOne, 20f);

            _slotTwo = UIKit.PillButton(content, "", new Vector2(280f, 64f),
                UIKit.TealLight, UIKit.TealDark, UIKit.Ink, () => SelectSlot(1));
            PlaceSlot(_slotTwo, 316f);
        }

        private static void PlaceSlot(Button slot, float x)
        {
            var rect = slot.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, 0f);
        }

        /// <summary>
        /// Les emplacements portent le nom du chien qu'ils tiennent, et celui qui recevra
        /// le prochain choix s'éclaircit. Sans ce contraste, deux pastilles identiques ne
        /// disent pas laquelle on est en train de remplir.
        /// </summary>
        private void PaintSlots()
        {
            PaintSlot(_slotOne, 0);
            PaintSlot(_slotTwo, 1);
        }

        private void PaintSlot(Button slot, int index)
        {
            if (slot == null)
            {
                return;
            }

            var dog = starter.Find(SlotDog(index));
            var active = _activeSlot == index;
            var fill = slot.transform.Find("Fond");

            if (fill != null && fill.TryGetComponent<Image>(out var image))
            {
                image.color = active ? UIKit.Cream : UIKit.TealDark;
            }

            var text = slot.GetComponentInChildren<Text>();

            if (text != null)
            {
                text.text = dog != null
                    ? $"{dog.DisplayName} · {SexLabel(dog.Sex)}"
                    : $"Coussin {index + 1}";

                text.color = active ? UIKit.Ink : Color.white;
            }
        }

        private void BuildActionBar()
        {
            var content = UIKit.Surface(_panel, "Actions", new Vector2(BarWidth, 92f),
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
            var content = UIKit.Surface(_panel, "Catalogue", new Vector2(BarWidth, 296f),
                UIKit.Teal, UIKit.TealDark);

            _shelf = content.parent.GetComponent<RectTransform>();
            _shelf.anchorMin = new Vector2(0.5f, 0f);
            _shelf.anchorMax = new Vector2(0.5f, 0f);
            _shelf.pivot = new Vector2(0.5f, 0f);
            _shelf.anchoredPosition = new Vector2(0f, 16f);
            Block(_shelf);

            // La cible de clic du défilement doit être **sur** le ScrollRect ou sous lui :
            // posée sur la racine de la surface, qui en est l'ancêtre, l'évènement de
            // glissé remonte au-dessus du ScrollRect et la liste ne défile jamais.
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
        /// Rend une barre opaque au doigt. <see cref="UIKit"/> pose toutes ses images en
        /// <c>raycastTarget = false</c> : sans ce bloqueur, un tapotement dans le catalogue
        /// traverse jusqu'à la scène qui est derrière.
        /// </summary>
        private static void Block(RectTransform bar)
        {
            var blocker = bar.gameObject.AddComponent<Image>();
            blocker.color = Color.clear;
            blocker.raycastTarget = true;
        }
    }
}
