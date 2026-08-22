using System;
using System.Collections.Generic;
using PensionRoyale.Dogs;
using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>
    /// Le carnet de collection : les races, combien de robes on en connaît, et le détail
    /// de chacune. Ticket J3-08.
    ///
    /// Même architecture « porte + panneau plein écran » que <see cref="BreedingUI"/> et
    /// <see cref="FurnishingUI"/> : un bouton pastille ouvre un panneau qui recouvre tout,
    /// une barre du haut pour en sortir, un catalogue défilant en bas — ici les races —
    /// et un détail au centre — ici les robes de la race choisie.
    ///
    /// Une robe non découverte ne montre jamais son nom : seulement un libellé neutre.
    /// L'afficher romprait la seule chose que ce carnet est censé faire naître, l'envie
    /// de la découvrir.
    /// </summary>
    public class CodexUI : MonoBehaviour
    {
        [SerializeField, Tooltip("La partie en cours, comme tous les écrans de la pension.")]
        private PensionRunner runner;

        /// <summary>Largeur des barres, alignée sur les autres écrans plein écran.</summary>
        private const float BarWidth = 1440f;

        private RectTransform _door;
        private RectTransform _panel;
        private RectTransform _topBar;
        private Text _progressLabel;
        private RectTransform _detail;
        private RectTransform _detailBody;
        private Text _detailTitle;
        private RectTransform _shelf;
        private RectTransform _shelfList;

        private readonly List<GameObject> _cards = new List<GameObject>();
        private readonly List<GameObject> _detailRows = new List<GameObject>();

        private string _selectedBreedId;
        private bool _open;

        private void Awake() => Build();

        private void OnEnable()
        {
            if (runner != null)
            {
                runner.Changed += OnGameChanged;

                if (runner.Game != null)
                {
                    runner.Game.CodexDiscovery += OnCodexDiscovery;
                }
            }
        }

        private void OnDisable()
        {
            if (runner != null)
            {
                runner.Changed -= OnGameChanged;

                if (runner.Game != null)
                {
                    runner.Game.CodexDiscovery -= OnCodexDiscovery;
                }
            }
        }

        private void OnGameChanged()
        {
            if (_open)
            {
                Refresh();
            }
        }

        /// <summary>Referme le carnet, s'il est ouvert.</summary>
        public void Close()
        {
            if (_open)
            {
                Toggle();
            }
        }

        /// <summary>
        /// Une découverte peut survenir pendant qu'on regarde ailleurs — un chiot naît
        /// pendant une session de bain, par exemple. Le carnet se contente de rafraîchir
        /// s'il est ouvert : pas de notification qui viendrait s'ajouter à celle, déjà en
        /// place, de la portée ou de l'accueil.
        /// </summary>
        private void OnCodexDiscovery(BreedDefinition breed, int coatIndex)
        {
            if (_open)
            {
                Refresh();
            }
        }

        /// <summary>
        /// Passe l'écran au premier plan.
        ///
        /// L'ordre de dessin d'un canevas suit l'ordre des enfants, et le carnet est
        /// construit **avant** le bandeau de pièces : sans ce rappel, un fond opaque ne
        /// suffit pas, le bandeau se dessinant encore par-dessus. Le placement des
        /// panneaux n'y peut rien, c'est une question d'ordre.
        /// </summary>
        private void BringToFront() => _panel.SetAsLastSibling();

        private void Toggle()
        {
            _open = !_open;
            _panel.gameObject.SetActive(_open);

            if (_open)
            {
                // Un écran à la fois. Le carnet occupe tout l'écran ; laisser la fiche du
                // chien ouverte dessous donnait deux panneaux superposés dont l'un
                // n'attendait plus rien de la joueuse. C'est la même règle que pour le
                // dressage, et son absence est la source commune des chevauchements.
                FindFirstObjectByType<DogSheetUI>()?.Hide();

                BringToFront();
                Refresh();
            }
        }

        // --------------------------------------------------------------- affichage

        private void Refresh()
        {
            if (runner == null || runner.Game == null)
            {
                return;
            }

            EnsureSelection();
            RefreshHeader();
            RefreshShelf();
            RefreshDetail();
        }

        /// <summary>La race choisie retombe sur la première du catalogue tant qu'aucune
        /// n'a été tapée, plutôt que de laisser le détail vide à l'ouverture.</summary>
        private void EnsureSelection()
        {
            var breeds = runner.Game.Breeds;

            if (breeds == null || breeds.Count == 0)
            {
                _selectedBreedId = null;
                return;
            }

            if (!string.IsNullOrEmpty(_selectedBreedId) && breeds.TryGet(_selectedBreedId, out _))
            {
                return;
            }

            _selectedBreedId = breeds.All[0] != null ? breeds.All[0].BreedId : null;
        }

        /// <summary>
        /// Le compteur de complétion global : toutes races et toutes robes confondues.
        /// C'est le seul chiffre qui reste visible quel que soit l'onglet — la promesse
        /// du backlog, « un compteur de complétion ».
        /// </summary>
        private void RefreshHeader()
        {
            var all = CodexProgressCalculator.AllOf(runner.Game.Breeds, runner.Game.Codex);

            var discoveredCoats = 0;
            var totalCoats = 0;
            var completeBreeds = 0;

            foreach (var progress in all)
            {
                discoveredCoats += progress.Discovered;
                totalCoats += progress.Total;

                if (progress.IsComplete)
                {
                    completeBreeds++;
                }
            }

            _progressLabel.text = $"{discoveredCoats} / {totalCoats} robes · " +
                                   $"{completeBreeds} / {all.Count} races complètes";
        }

        private void RefreshShelf()
        {
            ClearRows(_cards);

            var breeds = runner.Game.Breeds;

            if (breeds == null)
            {
                return;
            }

            for (var i = 0; i < breeds.Count; i++)
            {
                var breed = breeds.All[i];

                if (breed != null)
                {
                    BuildBreedCard(breed);
                }
            }
        }

        private void BuildBreedCard(BreedDefinition breed)
        {
            var progress = CodexProgressCalculator.For(breed, runner.Game.Codex);
            var selected = breed.BreedId == _selectedBreedId;

            var content = UIKit.Surface(_shelfList, $"Race {breed.DisplayName}", new Vector2(260f, 200f),
                selected ? UIKit.Gold : UIKit.Cream,
                selected ? UIKit.GoldDark : new Color(0.72f, 0.66f, 0.55f), 4f, false);

            var card = content.parent.gameObject;
            _cards.Add(card);

            var name = UIKit.Label(content, breed.DisplayName, 22, UIKit.Ink, TextAnchor.UpperLeft);
            name.rectTransform.anchorMin = new Vector2(0f, 1f);
            name.rectTransform.anchorMax = new Vector2(1f, 1f);
            name.rectTransform.pivot = new Vector2(0.5f, 1f);
            name.rectTransform.sizeDelta = new Vector2(0f, 46f);
            name.rectTransform.anchoredPosition = Vector2.zero;

            var count = UIKit.Label(content, $"{progress.Discovered} / {progress.Total} robes", 16,
                new Color(0.45f, 0.42f, 0.36f), TextAnchor.UpperLeft, FontStyle.Normal);
            count.rectTransform.anchorMin = new Vector2(0f, 1f);
            count.rectTransform.anchorMax = new Vector2(1f, 1f);
            count.rectTransform.pivot = new Vector2(0.5f, 1f);
            count.rectTransform.sizeDelta = new Vector2(0f, 24f);
            count.rectTransform.anchoredPosition = new Vector2(0f, -46f);

            var gauge = UIKit.Gauge(content, new Vector2(200f, 20f), UIKit.Teal);
            gauge.fillAmount = progress.Total > 0 ? (float)progress.Discovered / progress.Total : 0f;

            var gaugeRoot = (RectTransform)gauge.rectTransform.parent;
            gaugeRoot.anchorMin = new Vector2(0.5f, 0f);
            gaugeRoot.anchorMax = new Vector2(0.5f, 0f);
            gaugeRoot.pivot = new Vector2(0.5f, 0f);
            gaugeRoot.anchoredPosition = new Vector2(0f, 16f);

            var breedId = breed.BreedId;
            var hit = card.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;

            var button = card.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() =>
            {
                _selectedBreedId = breedId;
                Refresh();
            });
        }

        /// <summary>
        /// Les robes de la race choisie : nom et date pour celles qu'on a rencontrées,
        /// libellé neutre pour les autres. Jamais le nom d'une robe non découverte —
        /// sinon il n'y a plus rien à découvrir, exactement ce que le backlog demande
        /// d'éviter.
        /// </summary>
        private void RefreshDetail()
        {
            ClearRows(_detailRows);

            if (string.IsNullOrEmpty(_selectedBreedId) ||
                !runner.Game.Breeds.TryGet(_selectedBreedId, out var breed))
            {
                _detailTitle.text = "CARNET";
                DetailLine("Aucune race au catalogue pour l'instant.", UIKit.Coral);
                return;
            }

            _detailTitle.text = breed.DisplayName.ToUpperInvariant();
            var codex = runner.Game.Codex;
            var total = breed.CoatVariants.Count;

            if (total == 0)
            {
                DetailLine("Cette race ne déclare aucune robe.", UIKit.Coral);
                return;
            }

            for (var i = 0; i < total; i++)
            {
                var discovered = codex.IsDiscovered(breed.BreedId, i);

                if (discovered)
                {
                    var since = codex.Find(breed.BreedId)?.FirstSeenUtc(i);
                    var whenText = since.HasValue ? $"depuis le {since.Value.ToLocalTime():dd/MM/yyyy}" : "";
                    DetailRow(breed.GetCoatName(i), whenText, UIKit.Ink, false);
                }
                else
                {
                    DetailRow("Robe non découverte", "?", new Color(0.55f, 0.52f, 0.46f), true);
                }
            }
        }

        private void DetailLine(string content, Color colour)
        {
            var label = UIKit.Label(_detailBody, content, 19, colour, TextAnchor.MiddleLeft);
            label.rectTransform.sizeDelta = new Vector2(480f, 40f);
            _detailRows.Add(label.gameObject);
        }

        /// <summary>Une ligne de robe : nom (ou libellé neutre) à gauche, complément à
        /// droite. Grisée et tramée quand la robe reste à découvrir.</summary>
        private void DetailRow(string label, string detail, Color colour, bool undiscovered)
        {
            var content = UIKit.Surface(_detailBody, "Robe", new Vector2(480f, 52f),
                undiscovered ? new Color(0.85f, 0.83f, 0.78f) : UIKit.Cream,
                undiscovered ? new Color(0.65f, 0.62f, 0.56f) : new Color(0.72f, 0.66f, 0.55f), 3f, false);

            _detailRows.Add(content.parent.gameObject);

            var name = UIKit.Label(content, label, 19, colour, TextAnchor.MiddleLeft,
                undiscovered ? FontStyle.Italic : FontStyle.Bold);
            name.rectTransform.anchorMin = new Vector2(0f, 0f);
            name.rectTransform.anchorMax = new Vector2(0.65f, 1f);
            name.rectTransform.offsetMin = new Vector2(6f, 0f);
            name.rectTransform.offsetMax = Vector2.zero;

            var when = UIKit.Label(content, detail, 15, colour, TextAnchor.MiddleRight, FontStyle.Normal);
            when.rectTransform.anchorMin = new Vector2(0.65f, 0f);
            when.rectTransform.anchorMax = new Vector2(1f, 1f);
            when.rectTransform.offsetMin = Vector2.zero;
            when.rectTransform.offsetMax = new Vector2(-6f, 0f);
        }

        private static void ClearRows(List<GameObject> rows)
        {
            foreach (var row in rows)
            {
                Destroy(row);
            }

            rows.Clear();
        }

        // ---------------------------------------------------------------- montage

        private void Build()
        {
            var canvas = GetComponentInParent<Canvas>();
            var parent = canvas != null ? canvas.transform : transform;

            BuildDoor(parent);
            BuildPanel(parent);
        }

        /// <summary>
        /// Bas gauche : le seul coin encore libre. Réception occupe le haut gauche,
        /// navigation le haut centre, bourse le haut droit, boutique et élevage le bas
        /// droit — voir l'inventaire dans la passation.
        /// </summary>
        private void BuildDoor(Transform parent)
        {
            var button = UIKit.PillButton(parent, "Carnet", new Vector2(200f, 72f),
                UIKit.Teal, UIKit.TealDark, Color.white, Toggle);

            button.gameObject.name = "Bouton Carnet";
            _door = button.GetComponent<RectTransform>();
            _door.anchorMin = new Vector2(0f, 0f);
            _door.anchorMax = new Vector2(0f, 0f);
            _door.pivot = new Vector2(0f, 0f);
            _door.anchoredPosition = new Vector2(32f, 32f);
        }

        private void BuildPanel(Transform parent)
        {
            _panel = UIKit.Rect(parent, "Carnet", Vector2.zero);
            _panel.anchorMin = Vector2.zero;
            _panel.anchorMax = Vector2.one;
            _panel.offsetMin = Vector2.zero;
            _panel.offsetMax = Vector2.zero;

            // Un fond opaque, et pas seulement un bloqueur transparent.
            //
            // Le carnet occupe tout l'écran mais laissait voir au travers : le bandeau de
            // pièces, le nom de la pièce et les boutons du bas continuaient de s'afficher
            // par-dessus lui, et se mélangeaient à sa propre barre de titre. Ce n'est pas
            // une collision de placement, c'est un écran plein qui n'en était pas un.
            var backdrop = _panel.gameObject.AddComponent<Image>();
            backdrop.color = new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.88f);
            backdrop.raycastTarget = true;

            BuildTopBar();
            BuildDetailPanel();
            BuildShelf();

            _panel.gameObject.SetActive(false);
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

            var back = UIKit.PillButton(content, "Revenir", new Vector2(200f, 64f),
                UIKit.Coral, new Color(0.62f, 0.2f, 0.1f), Color.white, Toggle);
            var backRect = back.GetComponent<RectTransform>();
            backRect.anchorMin = new Vector2(0f, 0.5f);
            backRect.anchorMax = new Vector2(0f, 0.5f);
            backRect.pivot = new Vector2(0f, 0.5f);
            backRect.anchoredPosition = new Vector2(8f, 0f);

            var title = UIKit.Label(content, "CARNET", 22, Color.white, TextAnchor.MiddleCenter);
            title.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            title.rectTransform.sizeDelta = new Vector2(250f, 64f);
            title.rectTransform.anchoredPosition = new Vector2(-180f, 0f);

            _progressLabel = UIKit.Label(content, "", 18, Color.white, TextAnchor.MiddleRight,
                FontStyle.Normal);
            _progressLabel.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            _progressLabel.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            _progressLabel.rectTransform.pivot = new Vector2(1f, 0.5f);
            _progressLabel.rectTransform.sizeDelta = new Vector2(560f, 64f);
            _progressLabel.rectTransform.anchoredPosition = new Vector2(-16f, 0f);
        }

        private void BuildDetailPanel()
        {
            var content = UIKit.Surface(_panel, "Détail de la race", new Vector2(560f, 520f),
                UIKit.Cream, new Color(0.72f, 0.66f, 0.55f), 5f, false);

            _detail = content.parent.GetComponent<RectTransform>();
            _detail.anchorMin = new Vector2(0.5f, 0.5f);
            _detail.anchorMax = new Vector2(0.5f, 0.5f);
            _detail.pivot = new Vector2(0.5f, 0.5f);
            _detail.anchoredPosition = new Vector2(0f, 140f);

            _detailTitle = UIKit.Label(content, "CARNET", 24, UIKit.Ink, TextAnchor.UpperLeft);
            _detailTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            _detailTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            _detailTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            _detailTitle.rectTransform.sizeDelta = new Vector2(0f, 36f);
            _detailTitle.rectTransform.anchoredPosition = Vector2.zero;

            var viewport = UIKit.Rect(content, "Fenêtre", Vector2.zero);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = new Vector2(0f, -40f);
            viewport.gameObject.AddComponent<RectMask2D>();

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;

            _detailBody = UIKit.Rect(viewport, "Lignes", Vector2.zero);
            _detailBody.anchorMin = new Vector2(0.5f, 1f);
            _detailBody.anchorMax = new Vector2(0.5f, 1f);
            _detailBody.pivot = new Vector2(0.5f, 1f);
            _detailBody.anchoredPosition = Vector2.zero;

            var layout = _detailBody.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.childForceExpandWidth = false;
            layout.childControlWidth = false;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = false;
            layout.childAlignment = TextAnchor.UpperCenter;

            var fitter = _detailBody.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = _detailBody;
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
        /// <c>raycastTarget = false</c> : sans ce bloqueur, un tapotement dans le
        /// catalogue traverse jusqu'à la scène derrière.
        /// </summary>
        private static void Block(RectTransform bar)
        {
            var blocker = bar.gameObject.AddComponent<Image>();
            blocker.color = Color.clear;
            blocker.raycastTarget = true;
        }
    }
}
