using PensionRoyale.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>
    /// Les flèches qui font passer d'une pièce à l'autre, et la plaque qui dit où l'on est.
    ///
    /// Depuis que la caméra est **dans** la pièce, on ne voit plus qu'un dixième de la
    /// pension à la fois : sans ce commutateur, <see cref="RoomTour"/> sait changer de vue
    /// mais rien ne l'appelle, et le jeu reste bloqué sur l'accueil.
    ///
    /// Deux flèches plutôt qu'un glissé horizontal : le glissé est déjà pris par la caméra
    /// et par le déplacement des outils, et un troisième geste sur le même doigt aurait
    /// demandé un arbitrage à chaque frame. Deux boutons ne se disputent rien.
    ///
    /// La flèche d'extrémité est **retirée**, pas grisée. Une pension se parcourt en ligne,
    /// de l'accueil au jardin ; boucler du jardin vers l'accueil ferait perdre le fil de
    /// l'endroit où l'on se trouve, et une flèche grise qui ne fait rien invite quand même
    /// à appuyer dessus.
    /// </summary>
    public class RoomNavUI : MonoBehaviour
    {
        [SerializeField] private RoomTour tour;

        [SerializeField, Tooltip("Facultatif. Sert seulement à s'effacer pendant qu'on " +
                                 "aménage une pièce.")]
        private PensionRunner runner;

        [SerializeField, Tooltip("Marge par rapport au bord de l'écran, en unités de " +
                                 "l'interface. Les flèches restent à portée du pouce.")]
        private float sideMargin = 36f;

        private GameObject _previous;
        private GameObject _next;
        private GameObject _plaque;
        private Text _title;
        private Text _counter;

        private void Awake() => Build();

        private void OnEnable()
        {
            if (tour != null)
            {
                tour.Changed += Refresh;
            }

            if (runner != null)
            {
                runner.ModeChanged += Refresh;
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (tour != null)
            {
                tour.Changed -= Refresh;
            }

            if (runner != null)
            {
                runner.ModeChanged -= Refresh;
            }
        }

        private void Refresh()
        {
            if (tour == null)
            {
                return;
            }

            // Dès qu'un écran s'ouvre par-dessus le jeu, la navigation s'efface. Pendant
            // qu'on aménage on ne change pas de pièce, et la fiche dépliée recouvre de
            // toute façon la flèche droite : mieux vaut la retirer que la laisser sous un
            // panneau, à moitié visible et intapable.
            var busy = runner != null && (runner.IsFurnishing || runner.IsSheetOpen);

            _previous.SetActive(!busy && tour.HasPrevious);
            _next.SetActive(!busy && tour.HasNext);
            _plaque.SetActive(!busy);

            _title.text = tour.CurrentName.ToUpperInvariant();
            _counter.text = $"{tour.Index + 1} / {tour.Count}";
        }

        private void Build()
        {
            var canvas = GetComponentInParent<Canvas>();
            var parent = canvas != null ? canvas.transform : transform;

            _previous = BuildArrow(parent, "‹", 0f, () => tour.Previous());
            _next = BuildArrow(parent, "›", 1f, () => tour.Next());

            // La plaque en haut au centre : l'accueil occupe déjà le coin haut gauche et
            // l'étagère d'outils le bas de l'écran.
            var content = UIKit.Surface(parent, "Pièce courante", new Vector2(420f, 84f),
                UIKit.Teal, UIKit.TealDark);

            _plaque = content.parent.gameObject;
            var plate = content.parent.GetComponent<RectTransform>();
            plate.anchorMin = new Vector2(0.5f, 1f);
            plate.anchorMax = new Vector2(0.5f, 1f);
            plate.pivot = new Vector2(0.5f, 1f);
            plate.anchoredPosition = new Vector2(0f, -32f);

            _title = UIKit.Label(content, string.Empty, 30, Color.white, TextAnchor.MiddleCenter);
            _title.rectTransform.anchorMin = new Vector2(0f, 0f);
            _title.rectTransform.anchorMax = new Vector2(1f, 1f);
            _title.rectTransform.offsetMin = new Vector2(0f, 14f);
            _title.rectTransform.offsetMax = Vector2.zero;

            _counter = UIKit.Label(content, string.Empty, 17, new Color(1f, 1f, 1f, 0.75f),
                TextAnchor.MiddleCenter, FontStyle.Normal);
            _counter.rectTransform.anchorMin = new Vector2(0f, 0f);
            _counter.rectTransform.anchorMax = new Vector2(1f, 0f);
            _counter.rectTransform.pivot = new Vector2(0.5f, 0f);
            _counter.rectTransform.sizeDelta = new Vector2(0f, 22f);
            _counter.rectTransform.anchoredPosition = Vector2.zero;
        }

        /// <summary>
        /// Une flèche, ancrée sur un bord. <paramref name="side"/> vaut 0 à gauche et 1 à
        /// droite ; la marge est appliquée dans le sens qui rentre dans l'écran.
        /// </summary>
        private GameObject BuildArrow(Transform parent, string glyph, float side,
            UnityEngine.Events.UnityAction action)
        {
            // 132 unités sur une hauteur de référence de 1080 font environ 12 % de l'écran :
            // très au-dessus des 44 points de la cible tactile minimale, y compris sur un
            // téléphone tenu à une main.
            var button = UIKit.PillButton(parent, glyph, new Vector2(132f, 132f),
                UIKit.Gold, UIKit.GoldDark, UIKit.Ink, action);

            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(side, 0.5f);
            rect.anchorMax = new Vector2(side, 0.5f);
            rect.pivot = new Vector2(side, 0.5f);
            rect.anchoredPosition = new Vector2(side < 0.5f ? sideMargin : -sideMargin, -40f);

            // Le chevron n'occupe qu'un tiers de son cadratin : à la taille calculée par
            // PillButton il ressemble à une virgule perdue au milieu du bouton. On le
            // pousse jusqu'à débordement du rectangle de texte, que Text tolère.
            var label = button.GetComponentInChildren<Text>();
            label.fontSize = 128;
            label.rectTransform.offsetMin = new Vector2(-40f, -40f);
            label.rectTransform.offsetMax = new Vector2(40f, 40f);

            return button.gameObject;
        }
    }
}
