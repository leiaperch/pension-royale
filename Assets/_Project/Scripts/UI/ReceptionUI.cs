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
    /// Et quand quelqu'un attend, il ne montre d'abord qu'une **pastille** avec le nombre
    /// de candidats. La file dépliée occupait un sixième de l'écran en permanence et
    /// recouvrait la plaque du nom de pièce ; or on ne prend un pensionnaire qu'une fois
    /// de temps en temps, alors qu'on regarde ses chiens tout le temps. La pastille et la
    /// file s'excluent : dépliée, la file **prend la place** de la pastille, plutôt que de
    /// se dérouler dessous jusque dans la flèche de navigation à mi-hauteur de l'écran.
    ///
    /// Le bouton « Accepter » n'est jamais simplement grisé : quand il est indisponible,
    /// il **dit pourquoi**.
    /// </summary>
    public class ReceptionUI : MonoBehaviour
    {
        [SerializeField] private PensionRunner runner;

        /// <summary>Hauteur d'une fiche de candidat. Voir <see cref="PanelHeight"/>.</summary>
        private const float RowHeight = 118f;
        private const float RowSpacing = 10f;

        private RectTransform _badge;
        private Text _badgeCount;
        private RectTransform _panel;
        private RectTransform _list;
        private readonly List<GameObject> _rows = new List<GameObject>();
        private float _nextPoll;
        private bool _open;

        private void Awake() => Build();

        private void OnEnable()
        {
            if (runner != null)
            {
                runner.Changed += Refresh;
                runner.ModeChanged += Refresh;
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (runner != null)
            {
                runner.Changed -= Refresh;
                runner.ModeChanged -= Refresh;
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

        private void Toggle()
        {
            _open = !_open;
            Refresh();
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

            // Plus personne à la porte : on referme. Sans ça la file rouvrirait toute
            // seule, vide, au prochain candidat qui se présente.
            if (candidates.Count == 0)
            {
                _open = false;
            }

            // Pendant qu'on aménage, l'accueil se tait : la pièce qu'on compose passe
            // avant un chien qui attend et attendra encore dans dix secondes.
            var visible = candidates.Count > 0 && !runner.IsFurnishing;

            _badge.gameObject.SetActive(visible && !_open);
            _panel.gameObject.SetActive(visible && _open);
            _badgeCount.text = candidates.Count.ToString();

            if (!visible || !_open)
            {
                return;
            }

            _panel.sizeDelta = new Vector2(440f, PanelHeight(candidates.Count));

            for (var i = 0; i < candidates.Count; i++)
            {
                BuildRow(candidates[i]);
            }
        }

        /// <summary>
        /// La file dépliée s'arrête au-dessus de la flèche de navigation, qui occupe le
        /// bord gauche à mi-hauteur. Avec les trois candidats du maximum, elle descend à
        /// 480 unités du haut pour une flèche qui commence à 514 : c'est ce qui fixe la
        /// hauteur d'une fiche, et pourquoi on ne la rallonge pas sans y regarder.
        /// </summary>
        private static float PanelHeight(int count)
            => 74f + count * RowHeight + (count - 1) * RowSpacing;

        private void BuildRow(ArrivalCandidate candidate)
        {
            var content = UIKit.Surface(_list, $"Candidat {candidate.DogName}",
                new Vector2(360f, RowHeight), UIKit.Cream, new Color(0.72f, 0.66f, 0.55f), 4f, false);

            var row = content.parent.gameObject;
            runner.Game.Breeds.TryGet(candidate.BreedId, out var breed);

            var name = UIKit.Label(content, candidate.DogName, 28, UIKit.Ink);
            name.rectTransform.anchorMin = new Vector2(0f, 1f);
            name.rectTransform.anchorMax = new Vector2(1f, 1f);
            name.rectTransform.pivot = new Vector2(0.5f, 1f);
            name.rectTransform.sizeDelta = new Vector2(0f, 30f);
            name.rectTransform.anchoredPosition = Vector2.zero;

            var breedLabel = UIKit.Label(content,
                $"{(breed != null ? breed.DisplayName : candidate.BreedId)} · {candidate.RequestedDays:0.#} jours",
                16, new Color(0.45f, 0.42f, 0.36f), TextAnchor.MiddleLeft, FontStyle.Normal);
            breedLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            breedLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            breedLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            breedLabel.rectTransform.sizeDelta = new Vector2(0f, 20f);
            breedLabel.rectTransform.anchoredPosition = new Vector2(0f, -32f);

            var buttons = UIKit.Rect(content, "Boutons", new Vector2(0f, 52f));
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
                UIKit.PillButton(buttons, "Accepter", new Vector2(190f, 52f),
                    UIKit.Gold, UIKit.GoldDark, UIKit.Ink, () => runner.Accept(id));
            }
            else
            {
                var reason = UIKit.Label(buttons, Explain(check), 16, UIKit.Coral,
                    TextAnchor.MiddleLeft, FontStyle.Bold);
                reason.rectTransform.sizeDelta = new Vector2(190f, 52f);
            }

            UIKit.PillButton(buttons, "Plus tard", new Vector2(148f, 52f),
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

            BuildBadge(parent);
            BuildPanel(parent);
        }

        /// <summary>
        /// La pastille : le nombre de candidats, rien de plus. Un chiffre nu se lit d'un
        /// coup d'œil et n'entre en concurrence avec rien ; y ajouter « à l'accueil »
        /// aurait refait, en plus petit, le panneau qu'on vient d'enlever.
        /// </summary>
        private void BuildBadge(Transform parent)
        {
            // 96 unités sur 1080 : bien au-delà de la cible tactile de 44 points, et assez
            // discret pour se lire comme une notification.
            var badge = UIKit.PillButton(parent, "0", new Vector2(96f, 96f),
                UIKit.Teal, UIKit.TealDark, Color.white, Toggle);

            badge.gameObject.name = "Pastille accueil";
            _badge = badge.GetComponent<RectTransform>();
            _badge.anchorMin = new Vector2(0f, 1f);
            _badge.anchorMax = new Vector2(0f, 1f);
            _badge.pivot = new Vector2(0f, 1f);
            _badge.anchoredPosition = new Vector2(32f, -32f);

            _badgeCount = badge.GetComponentInChildren<Text>();
        }

        private void BuildPanel(Transform parent)
        {
            // Pas « Accueil » : le porteur du script s'appelle déjà comme ça, et les deux
            // sont enfants directs du canvas.
            var content = UIKit.Surface(parent, "File d'accueil", new Vector2(440f, PanelHeight(1)),
                UIKit.Teal, UIKit.TealDark);

            _panel = content.parent.GetComponent<RectTransform>();
            _panel.anchorMin = new Vector2(0f, 1f);
            _panel.anchorMax = new Vector2(0f, 1f);
            _panel.pivot = new Vector2(0f, 1f);

            // Exactement là où était la pastille : la file dépliée est la pastille en
            // grand, pas un second objet qui apparaît à côté d'elle.
            _panel.anchoredPosition = new Vector2(32f, -32f);
            Block(_panel);

            var title = UIKit.Label(content, "À L'ACCUEIL", 20, Color.white, TextAnchor.MiddleLeft);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.sizeDelta = new Vector2(0f, 42f);
            title.rectTransform.anchoredPosition = Vector2.zero;

            var close = UIKit.PillButton(content, "×", new Vector2(52f, 52f),
                UIKit.Coral, new Color(0.62f, 0.2f, 0.1f), Color.white, Toggle);
            var closeRect = close.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 1f);
            closeRect.anchorMax = new Vector2(1f, 1f);
            closeRect.pivot = new Vector2(1f, 1f);
            closeRect.anchoredPosition = new Vector2(0f, 4f);

            _list = UIKit.Rect(content, "Liste", Vector2.zero);
            _list.anchorMin = Vector2.zero;
            _list.anchorMax = new Vector2(1f, 1f);
            _list.offsetMin = Vector2.zero;
            _list.offsetMax = new Vector2(0f, -50f);

            var layout = _list.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = RowSpacing;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childControlWidth = false;
            layout.childAlignment = TextAnchor.UpperCenter;

            _panel.gameObject.SetActive(false);
        }

        /// <summary>
        /// Rend le panneau opaque au doigt. <see cref="UIKit"/> pose ses images en
        /// <c>raycastTarget = false</c> : sans ce bloqueur, un tapotement dans la file
        /// traverse jusqu'à la caméra, qui le prend pour une sélection dans la pièce.
        /// </summary>
        private static void Block(RectTransform panel)
        {
            var blocker = panel.gameObject.AddComponent<Image>();
            blocker.color = Color.clear;
            blocker.raycastTarget = true;
        }
    }
}
