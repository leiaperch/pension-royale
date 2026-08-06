using System.Collections.Generic;
using PensionRoyale.Arrivals;
using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>
    /// L'accueil : qui attend à la porte, et peut-on le prendre. Ticket J1-13.
    ///
    /// Une notification, pas un panneau permanent : quand personne n'attend, l'accueil
    /// disparaît complètement au lieu d'occuper un coin de l'écran pour dire qu'il n'a
    /// rien à dire.
    ///
    /// Le bouton « Accepter » n'est jamais simplement grisé : quand il est indisponible,
    /// il **dit pourquoi**.
    /// </summary>
    public class ReceptionUI : MonoBehaviour
    {
        [SerializeField] private PensionRunner runner;

        private RectTransform _panel;
        private RectTransform _list;
        private readonly List<GameObject> _rows = new List<GameObject>();
        private float _nextPoll;

        private void Awake() => Build();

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

        private void Update()
        {
            // La file se remplit toute seule avec le temps.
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
            _panel.gameObject.SetActive(candidates.Count > 0);

            if (candidates.Count == 0)
            {
                return;
            }

            _panel.sizeDelta = new Vector2(440f, 108f + candidates.Count * 150f);

            for (var i = 0; i < candidates.Count; i++)
            {
                BuildRow(candidates[i]);
            }
        }

        private void BuildRow(ArrivalCandidate candidate)
        {
            var content = UIKit.Surface(_list, $"Candidat {candidate.DogName}",
                new Vector2(360f, 138f), UIKit.Cream, new Color(0.72f, 0.66f, 0.55f), 4f, false);

            var row = content.parent.gameObject;
            runner.Game.Breeds.TryGet(candidate.BreedId, out var breed);

            var name = UIKit.Label(content, candidate.DogName, 30, UIKit.Ink);
            name.rectTransform.anchorMin = new Vector2(0f, 1f);
            name.rectTransform.anchorMax = new Vector2(1f, 1f);
            name.rectTransform.pivot = new Vector2(0.5f, 1f);
            name.rectTransform.sizeDelta = new Vector2(0f, 36f);
            name.rectTransform.anchoredPosition = Vector2.zero;

            var breedLabel = UIKit.Label(content,
                $"{(breed != null ? breed.DisplayName : candidate.BreedId)} · {candidate.RequestedDays:0.#} jours",
                17, new Color(0.45f, 0.42f, 0.36f), TextAnchor.MiddleLeft, FontStyle.Normal);
            breedLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            breedLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            breedLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            breedLabel.rectTransform.sizeDelta = new Vector2(0f, 24f);
            breedLabel.rectTransform.anchoredPosition = new Vector2(0f, -38f);

            var buttons = UIKit.Rect(content, "Boutons", new Vector2(0f, 54f));
            buttons.anchorMin = new Vector2(0f, 0f);
            buttons.anchorMax = new Vector2(1f, 0f);
            buttons.pivot = new Vector2(0.5f, 0f);
            buttons.anchoredPosition = Vector2.zero;

            var layout = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childForceExpandWidth = false;
            layout.childControlWidth = false;
            layout.childAlignment = TextAnchor.MiddleLeft;

            var check = runner.Game.CanAccept(candidate.CandidateId);
            var id = candidate.CandidateId;

            if (check == AcceptResult.Ok)
            {
                UIKit.PillButton(buttons, "Accepter", new Vector2(190f, 54f),
                    UIKit.Gold, UIKit.GoldDark, UIKit.Ink, () => runner.Accept(id));
            }
            else
            {
                var reason = UIKit.Label(buttons, Explain(check), 16, UIKit.Coral,
                    TextAnchor.MiddleLeft, FontStyle.Bold);
                reason.rectTransform.sizeDelta = new Vector2(190f, 54f);
            }

            UIKit.PillButton(buttons, "Plus tard", new Vector2(148f, 54f),
                UIKit.Teal, UIKit.TealDark, Color.white, () => runner.Refuse(id));

            _rows.Add(row);
        }

        private static string Explain(AcceptResult result)
        {
            switch (result)
            {
                case AcceptResult.NoCompatibleRoom: return "Pas de chambre\nà sa taille";
                case AcceptResult.UnknownBreed:     return "Race inconnue";
                default:                            return "Impossible\npour l'instant";
            }
        }

        private void Build()
        {
            var canvas = GetComponentInParent<Canvas>();
            var parent = canvas != null ? canvas.transform : transform;

            var content = UIKit.Surface(parent, "Accueil", new Vector2(440f, 400f),
                UIKit.Teal, UIKit.TealDark);

            _panel = content.parent.GetComponent<RectTransform>();
            _panel.anchorMin = new Vector2(0f, 1f);
            _panel.anchorMax = new Vector2(0f, 1f);
            _panel.pivot = new Vector2(0f, 1f);
            _panel.anchoredPosition = new Vector2(32f, -32f);

            var title = UIKit.Label(content, "À L'ACCUEIL", 20, Color.white, TextAnchor.MiddleCenter);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.sizeDelta = new Vector2(0f, 34f);
            title.rectTransform.anchoredPosition = Vector2.zero;

            _list = UIKit.Rect(content, "Liste", Vector2.zero);
            _list.anchorMin = Vector2.zero;
            _list.anchorMax = new Vector2(1f, 1f);
            _list.offsetMin = Vector2.zero;
            _list.offsetMax = new Vector2(0f, -44f);

            var layout = _list.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childControlWidth = false;
            layout.childAlignment = TextAnchor.UpperCenter;
        }
    }
}
