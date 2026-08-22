using PensionRoyale.Economy;
using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>
    /// L'écran de retour : ce que la pension a rapporté pendant l'absence, sur quelle
    /// durée, et un bouton pour l'encaisser.
    ///
    /// Centré comme <see cref="StayEndUI"/> et pour la même raison : c'est un chiffre qui
    /// mérite d'être regardé une fois avant de disparaître, pas une file qu'on consulte en
    /// passant. La formule est affichée en clair (voir <see cref="OfflineEarningsResult.ToString"/>),
    /// jamais seulement le total : un gain qui tombe du ciel sans qu'on sache pourquoi ne
    /// se fait pas confiance, même quand il est petit.
    ///
    /// Ne s'affiche que si <see cref="PensionRunner.HasPendingOfflineEarnings"/> est vrai à
    /// l'ouverture : une pension vide durant l'absence, ou une toute première partie,
    /// n'a rien à montrer, et un panneau qui s'ouvre sur zéro pièce serait absurde.
    /// </summary>
    public class OfflineEarningsUI : MonoBehaviour
    {
        [SerializeField] private PensionRunner runner;

        private RectTransform _panel;
        private Text _amountLabel;
        private Text _formulaLabel;

        private void Awake() => Build();

        private void OnEnable()
        {
            if (runner == null)
            {
                return;
            }

            runner.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (runner != null)
            {
                runner.Changed -= Refresh;
            }
        }

        private void Refresh()
        {
            if (runner == null)
            {
                return;
            }

            var visible = runner.HasPendingOfflineEarnings;
            _panel.gameObject.SetActive(visible);

            if (visible)
            {
                // Au premier plan : l'écran est construit avant le bandeau de pièces, et
                // l'ordre de dessin d'un canevas suit l'ordre des enfants.
                _panel.SetAsLastSibling();
            }

            if (!visible)
            {
                return;
            }

            var earnings = runner.PendingOfflineEarnings;
            _amountLabel.text = $"+{earnings.total} pièces";
            _formulaLabel.text = earnings.ToString();
        }

        private void Build()
        {
            var canvas = GetComponentInParent<Canvas>();
            var parent = canvas != null ? canvas.transform : transform;

            var content = UIKit.Surface(parent, "Retour", new Vector2(440f, 260f),
                UIKit.Gold, UIKit.GoldDark);

            _panel = content.parent.GetComponent<RectTransform>();
            _panel.anchorMin = new Vector2(0.5f, 0.5f);
            _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.anchoredPosition = Vector2.zero;

            var title = UIKit.Label(content, "PENDANT VOTRE ABSENCE", 20, UIKit.Ink, TextAnchor.MiddleCenter);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.sizeDelta = new Vector2(0f, 36f);
            title.rectTransform.anchoredPosition = Vector2.zero;

            _amountLabel = UIKit.Label(content, "+0 pièces", 40, UIKit.Ink, TextAnchor.MiddleCenter);
            _amountLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            _amountLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _amountLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            _amountLabel.rectTransform.sizeDelta = new Vector2(0f, 60f);
            _amountLabel.rectTransform.anchoredPosition = new Vector2(0f, -40f);

            // La formule complète, comme sur l'écran de départ : c'est elle qui justifie le
            // total, pas l'inverse.
            _formulaLabel = UIKit.Label(content, string.Empty, 16, new Color(0.35f, 0.27f, 0.05f),
                TextAnchor.UpperCenter, FontStyle.Normal);
            _formulaLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            _formulaLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            _formulaLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _formulaLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            _formulaLabel.rectTransform.sizeDelta = new Vector2(0f, 56f);
            _formulaLabel.rectTransform.anchoredPosition = new Vector2(0f, -108f);

            var button = UIKit.PillButton(content, "Encaisser", new Vector2(280f, 56f),
                UIKit.Teal, UIKit.TealDark, Color.white, Collect);

            var buttonRect = button.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0.5f, 0f);
            buttonRect.anchorMax = new Vector2(0.5f, 0f);
            buttonRect.pivot = new Vector2(0.5f, 0f);
            buttonRect.anchoredPosition = new Vector2(0f, 10f);

            _panel.gameObject.SetActive(false);
        }

        private void Collect()
        {
            if (runner == null)
            {
                return;
            }

            runner.CollectOfflineEarnings();
            _panel.gameObject.SetActive(false);
        }
    }
}
