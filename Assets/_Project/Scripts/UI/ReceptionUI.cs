using System.Collections.Generic;
using PensionRoyale.Arrivals;
using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>
    /// L'accueil : qui attend à la porte, et peut-on le prendre. Ticket J1-13.
    ///
    /// Le bouton « Accepter » n'est jamais simplement grisé : quand il est indisponible,
    /// il **dit pourquoi**. C'est un critère explicite du ticket, et c'est la différence
    /// entre une interface qui refuse et une interface qui explique.
    /// </summary>
    public class ReceptionUI : MonoBehaviour
    {
        [SerializeField] private PensionRunner runner;
        [SerializeField] private Font font;

        [SerializeField] private Color card = new Color(0.96f, 0.94f, 0.89f);
        [SerializeField] private Color ink = new Color(0.09f, 0.13f, 0.11f);
        [SerializeField] private Color muted = new Color(0.43f, 0.41f, 0.35f);
        [SerializeField] private Color gold = new Color(1f, 0.79f, 0.24f);
        [SerializeField] private Color teal = new Color(0.18f, 0.71f, 0.77f);

        private RectTransform _panel;
        private readonly List<GameObject> _rows = new List<GameObject>();

        private void Awake()
        {
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            Build();
        }

        private void OnEnable()
        {
            if (runner != null)
            {
                runner.Changed += Refresh;
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (runner != null)
            {
                runner.Changed -= Refresh;
            }
        }

        private float _nextPoll;

        private void Update()
        {
            // La file se remplit toute seule avec le temps : on rafraîchit régulièrement
            // plutôt que d'attendre une action de la joueuse.
            if (Time.time >= _nextPoll)
            {
                _nextPoll = Time.time + 1f;
                Refresh();
            }
        }

        private void Refresh()
        {
            if (runner == null || runner.Game == null)
            {
                return;
            }

            foreach (var row in _rows)
            {
                Destroy(row);
            }

            _rows.Clear();

            var candidates = runner.Game.Queue.Candidates;

            // Notification, pas panneau permanent : quand personne n'attend, l'accueil
            // disparaît complètement au lieu d'occuper un quart de l'écran pour dire
            // qu'il n'a rien à dire.
            _panel.gameObject.SetActive(candidates.Count > 0);

            if (candidates.Count == 0)
            {
                return;
            }

            for (var i = 0; i < candidates.Count; i++)
            {
                BuildRow(candidates[i]);
            }
        }

        private void BuildRow(ArrivalCandidate candidate)
        {
            var row = new GameObject($"Candidat {candidate.DogName}", typeof(RectTransform));
            row.transform.SetParent(_panel, false);
            row.GetComponent<RectTransform>().sizeDelta = new Vector2(340f, 132f);

            var layout = row.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 2f;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = false;

            runner.Game.Breeds.TryGet(candidate.BreedId, out var breed);

            MakeLabel(row.transform, candidate.DogName, 30, ink, 330f, 38f);
            MakeLabel(row.transform,
                $"{(breed != null ? breed.DisplayName : candidate.BreedId)} · {candidate.RequestedDays:0.#} j",
                18, muted, 330f, 24f);

            var buttons = new GameObject("Boutons", typeof(RectTransform));
            buttons.transform.SetParent(row.transform, false);
            buttons.GetComponent<RectTransform>().sizeDelta = new Vector2(330f, 52f);

            var horizontal = buttons.AddComponent<HorizontalLayoutGroup>();
            horizontal.spacing = 8f;
            horizontal.childForceExpandWidth = false;
            horizontal.childControlWidth = false;

            var check = runner.Game.CanAccept(candidate.CandidateId);
            var id = candidate.CandidateId;

            if (check == AcceptResult.Ok)
            {
                MakeButton(buttons.transform, "Accepter", gold, ink, 190f, () => runner.Accept(id));
            }
            else
            {
                // On n'affiche pas un bouton mort : on affiche la raison.
                MakeLabel(buttons.transform, Explain(check), 17, new Color(0.89f, 0.38f, 0.24f), 190f, 46f);
            }

            MakeButton(buttons.transform, "Refuser", teal, Color.white, 124f, () => runner.Refuse(id));

            _rows.Add(row);
        }

        private static string Explain(AcceptResult result)
        {
            switch (result)
            {
                case AcceptResult.NoCompatibleRoom: return "Aucune chambre à sa taille";
                case AcceptResult.UnknownBreed:     return "Race inconnue";
                default:                            return "Impossible pour l'instant";
            }
        }

        // ------------------------------------------------------------- construction

        private void Build()
        {
            var canvas = GetComponentInParent<Canvas>();

            var panelObject = new GameObject("Accueil", typeof(RectTransform));
            _panel = panelObject.GetComponent<RectTransform>();
            _panel.SetParent(canvas != null ? canvas.transform : transform, false);

            _panel.anchorMin = new Vector2(0f, 1f);
            _panel.anchorMax = new Vector2(0f, 1f);
            _panel.pivot = new Vector2(0f, 1f);
            _panel.anchoredPosition = new Vector2(40f, -40f);
            _panel.sizeDelta = new Vector2(400f, 520f);

            panelObject.AddComponent<Image>().color = card;

            var layout = panelObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(28, 28, 22, 22);
            layout.spacing = 12f;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = false;

            MakeLabel(_panel, "À L'ACCUEIL", 18, muted, 340f, 26f);
        }

        private Text MakeLabel(Transform parent, string content, int size, Color color,
            float width, float height)
        {
            var go = new GameObject("Texte", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(width, height);

            var text = go.AddComponent<Text>();
            text.text = content;
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return text;
        }

        private void MakeButton(Transform parent, string label, Color fill, Color textColor,
            float width, UnityEngine.Events.UnityAction action)
        {
            var go = new GameObject($"Bouton {label}", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(width, 48f);

            var image = go.AddComponent<Image>();
            image.color = fill;

            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(action);

            var text = MakeLabel(go.transform, label, 20, textColor, width, 48f);
            text.alignment = TextAnchor.MiddleCenter;
            var rect = text.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
