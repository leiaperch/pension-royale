using System.Collections.Generic;
using PensionRoyale.Dogs;
using PensionRoyale.Stays;
using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>
    /// La fiche du pensionnaire. Ticket J1-07.
    ///
    /// L'écran le plus important du jeu : c'est là que le passé du chien explique la liste
    /// de tâches. Traité comme un objet posé sur un comptoir, carton clair sur fond
    /// sombre, conformément à l'identité visuelle.
    ///
    /// Construite en code parce qu'elle n'a aucune image à charger : des aplats, du texte
    /// et des cases à cocher.
    /// </summary>
    public class DogSheetUI : MonoBehaviour
    {
        [SerializeField] private PensionRunner runner;
        [SerializeField] private Font font;

        [Header("Couleurs, voir l'identité visuelle")]
        [SerializeField] private Color card = new Color(0.96f, 0.94f, 0.89f);
        [SerializeField] private Color ink = new Color(0.09f, 0.13f, 0.11f);
        [SerializeField] private Color muted = new Color(0.43f, 0.41f, 0.35f);
        [SerializeField] private Color done = new Color(0.58f, 0.68f, 0.55f);
        [SerializeField] private Color teal = new Color(0.18f, 0.71f, 0.77f);

        private RectTransform _panel;
        private Text _name;
        private Text _breed;
        private Text _story;
        private Text _temperament;
        private RectTransform _taskList;
        private RectTransform _needList;
        private readonly List<Image> _needBars = new List<Image>();
        private readonly List<GameObject> _taskRows = new List<GameObject>();

        private void Awake()
        {
            font = UIKit.Font;
            Build();
            Hide();
        }

        private void OnEnable()
        {
            if (runner == null)
            {
                return;
            }

            runner.SelectionChanged += OnSelectionChanged;
            runner.Changed += Refresh;
        }

        private void OnDisable()
        {
            if (runner == null)
            {
                return;
            }

            runner.SelectionChanged -= OnSelectionChanged;
            runner.Changed -= Refresh;
        }

        private void OnSelectionChanged(DogView view)
        {
            if (view == null || !view.IsBound)
            {
                Hide();
                return;
            }

            _panel.gameObject.SetActive(true);
            Refresh();
        }

        public void Hide() => _panel.gameObject.SetActive(false);

        private void Refresh()
        {
            var view = runner != null ? runner.Selected : null;

            if (view == null || !view.IsBound || runner.Game == null)
            {
                Hide();
                return;
            }

            var dog = view.Instance;
            var stay = runner.Game.Save.FindStay(dog.Id);

            _name.text = dog.DisplayName;
            _breed.text = view.Breed != null ? view.Breed.DisplayName : dog.BreedId;

            if (view.Breed != null)
            {
                var t = view.Breed.Temperament;
                _temperament.text = $"{t.DescribeEnergy}  ·  {t.DescribeSociability}" +
                                    $"\n{t.DescribeDominance}";
            }
            else
            {
                _temperament.text = string.Empty;
            }

            RefreshNeeds(dog);

            var background = runner.Game.GetBackground(dog.Id);
            _story.text = background != null && !string.IsNullOrEmpty(background.Text)
                ? $"« {background.Text} »"
                : string.Empty;

            RebuildTasks(stay);
        }

        private void RefreshNeeds(DogInstance dog)
        {
            for (var i = 0; i < _needBars.Count; i++)
            {
                var value = dog.GetNeed((NeedType)i);
                _needBars[i].fillAmount = value;

                // Corail sous 30 % : c'est le seul moment où cette couleur apparaît,
                // donc elle veut dire quelque chose.
                _needBars[i].color = value <= 0.3f ? UIKit.Coral : UIKit.Gold;
            }
        }

        private void RebuildTasks(StayRecord stay)
        {
            foreach (var row in _taskRows)
            {
                Destroy(row);
            }

            _taskRows.Clear();

            if (stay == null)
            {
                return;
            }

            for (var i = 0; i < stay.Tasks.Count; i++)
            {
                var task = stay.Tasks[i];
                var row = new GameObject($"Tâche {task.Type}", typeof(RectTransform));
                row.transform.SetParent(_taskList, false);

                var rect = row.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(0f, 44f);

                var layout = row.AddComponent<HorizontalLayoutGroup>();
                layout.spacing = 12f;
                layout.childAlignment = TextAnchor.MiddleLeft;
                layout.childForceExpandWidth = false;
                layout.childControlWidth = false;

                rect.sizeDelta = new Vector2(0f, 58f);

                // La case cochée est le seul endroit où le vert apparaît.
                var tick = MakeText(row.transform, task.IsDone ? "✓" : "○", 30,
                    task.IsDone ? done : muted);
                tick.GetComponent<RectTransform>().sizeDelta = new Vector2(32f, 46f);
                tick.alignment = TextAnchor.MiddleCenter;

                var label = MakeText(row.transform,
                    task.TargetCount > 1 ? $"{task.Label}  ({task.DoneCount}/{task.TargetCount})" : task.Label,
                    21, task.IsDone ? muted : ink);
                label.GetComponent<RectTransform>().sizeDelta = new Vector2(330f, 46f);

                // Le bouton de soin, sur la ligne de la tâche : on lit ce qu'il faut
                // faire et on le fait au même endroit, sans chercher ailleurs.
                if (!task.IsDone)
                {
                    var type = task.Type;
                    UIKit.PillButton(row.transform, PensionGame.CareLabel(type),
                        new Vector2(150f, 46f), UIKit.Gold, UIKit.GoldDark, UIKit.Ink,
                        () => runner.Care(type));
                }

                _taskRows.Add(row);
            }
        }

        // ------------------------------------------------------------- construction

        private void Build()
        {
            var canvas = GetComponentInParent<Canvas>();

            var outer = UIKit.Surface(canvas != null ? canvas.transform : transform,
                "Fiche", new Vector2(680f, 900f), UIKit.Teal, UIKit.TealDark);

            var panelObject = UIKit.Surface(outer, "Carton", new Vector2(620f, 820f),
                UIKit.Cream, new Color(0.72f, 0.66f, 0.55f), 4f, false).gameObject;

            _panel = outer.parent.GetComponent<RectTransform>();
            var inner = panelObject.GetComponent<RectTransform>();
            inner.anchorMin = Vector2.zero;
            inner.anchorMax = Vector2.one;
            inner.offsetMin = Vector2.zero;
            inner.offsetMax = Vector2.zero;

            // Ancrée à droite : la moitié gauche reste libre pour voir le chien dont on
            // lit la fiche.
            _panel.anchorMin = new Vector2(1f, 0.5f);
            _panel.anchorMax = new Vector2(1f, 0.5f);
            _panel.pivot = new Vector2(1f, 0.5f);
            _panel.anchoredPosition = new Vector2(-32f, 0f);

            var layout = panelObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(32, 32, 28, 28);
            layout.spacing = 10f;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = false;
            layout.childAlignment = TextAnchor.UpperLeft;

            MakeText(panelObject.transform, "PENSIONNAIRE", 18, muted).GetComponent<RectTransform>()
                .sizeDelta = new Vector2(560f, 24f);

            _name = MakeText(panelObject.transform, "—", 52, ink);
            _name.GetComponent<RectTransform>().sizeDelta = new Vector2(540f, 58f);

            _breed = MakeText(panelObject.transform, "—", 22, muted);
            _breed.GetComponent<RectTransform>().sizeDelta = new Vector2(560f, 30f);

            MakeRule(panelObject.transform);

            // Le tempérament en mots : « Pile électrique » se lit d'un coup d'œil,
            // « énergie 0,92 » demande une conversion mentale.
            _temperament = MakeText(panelObject.transform, "", 21, teal);
            _temperament.GetComponent<RectTransform>().sizeDelta = new Vector2(540f, 60f);

            MakeRule(panelObject.transform);

            MakeText(panelObject.transform, "SES BESOINS", 17, muted).GetComponent<RectTransform>()
                .sizeDelta = new Vector2(540f, 22f);

            _needList = UIKit.Rect(panelObject.transform, "Besoins", new Vector2(540f, 86f));
            var needLayout = _needList.gameObject.AddComponent<VerticalLayoutGroup>();
            needLayout.spacing = 5f;
            needLayout.childForceExpandHeight = false;
            needLayout.childControlHeight = false;
            needLayout.childForceExpandWidth = false;
            needLayout.childControlWidth = false;

            var needNames = new[] { "Propreté", "Faim", "Jeu", "Toilettage" };

            for (var i = 0; i < needNames.Length; i++)
            {
                var line = UIKit.Rect(_needList, needNames[i], new Vector2(540f, 18f));
                var lineLayout = line.gameObject.AddComponent<HorizontalLayoutGroup>();
                lineLayout.spacing = 8f;
                lineLayout.childForceExpandWidth = false;
                lineLayout.childControlWidth = false;
                lineLayout.childAlignment = TextAnchor.MiddleLeft;

                var caption = MakeText(line, needNames[i], 15, muted);
                caption.GetComponent<RectTransform>().sizeDelta = new Vector2(96f, 18f);

                _needBars.Add(UIKit.Gauge(line, new Vector2(420f, 18f), UIKit.Gold));
            }

            MakeRule(panelObject.transform);

            _story = MakeText(panelObject.transform, "", 22, ink);
            _story.fontStyle = FontStyle.Italic;
            _story.GetComponent<RectTransform>().sizeDelta = new Vector2(540f, 110f);

            MakeText(panelObject.transform, "À FAIRE PENDANT LE SÉJOUR", 18, muted).GetComponent<RectTransform>()
                .sizeDelta = new Vector2(560f, 30f);

            var listObject = new GameObject("Tâches", typeof(RectTransform));
            _taskList = listObject.GetComponent<RectTransform>();
            _taskList.SetParent(panelObject.transform, false);
            _taskList.sizeDelta = new Vector2(540f, 300f);

            var listLayout = listObject.AddComponent<VerticalLayoutGroup>();
            listLayout.spacing = 4f;
            listLayout.childForceExpandHeight = false;
            listLayout.childControlHeight = false;
            listLayout.childAlignment = TextAnchor.UpperLeft;
        }

        private Text MakeText(Transform parent, string content, int size, Color color)
        {
            var go = new GameObject("Texte", typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var text = go.AddComponent<Text>();
            text.text = content;
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private void MakeRule(Transform parent)
        {
            var go = new GameObject("Filet", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(560f, 2f);

            var image = go.AddComponent<Image>();
            image.color = new Color(ink.r, ink.g, ink.b, 0.15f);
        }
    }
}
