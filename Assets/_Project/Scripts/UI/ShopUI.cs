using System.Collections.Generic;
using System.Text;
using PensionRoyale.Dogs;
using PensionRoyale.Shop;
using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>
    /// La boutique : ce qu'on peut acheter avec ses pièces, et pourquoi on ne peut pas
    /// encore prendre tel objet. Sans cet écran, <see cref="DecorShop"/> et son
    /// <see cref="PurchaseResult"/> détaillé n'ont personne à qui parler.
    ///
    /// Fermée par défaut : un plein écran de plus, en permanence par-dessus la pension,
    /// masquerait le jeu pour une action occasionnelle. Un bouton en bas à droite l'ouvre
    /// (le bas centre appartient à l'étagère d'outils).
    ///
    /// Le bouton d'achat n'est jamais simplement grisé : quand il est indisponible, il
    /// **dit pourquoi**, comme <see cref="ReceptionUI.Explain"/> le fait pour l'accueil.
    /// </summary>
    public class ShopUI : MonoBehaviour
    {
        [SerializeField] private PensionRunner runner;

        private RectTransform _panel;
        private RectTransform _list;
        private readonly List<GameObject> _rows = new List<GameObject>();
        private bool _open;

        private void Awake() => Build();

        private void OnEnable()
        {
            if (runner != null)
            {
                runner.Changed += Refresh;
            }
        }

        private void OnDisable()
        {
            if (runner != null)
            {
                runner.Changed -= Refresh;
            }
        }

        private void Toggle()
        {
            _open = !_open;
            _panel.gameObject.SetActive(_open);
            Refresh();
        }

        private void Refresh()
        {
            // Reconstruire un écran caché n'a aucun effet visible et coûte une passe
            // de Destroy/Instantiate pour rien : la prochaine ouverture appellera
            // Refresh elle-même.
            if (!_open || runner == null || runner.Game == null)
            {
                return;
            }

            foreach (var row in _rows)
            {
                Destroy(row);
            }

            _rows.Clear();

            var shelf = runner.Game.Shop.GetShelf(runner.Game.Prestige);

            foreach (var item in shelf)
            {
                BuildRow(item);
            }
        }

        private void BuildRow(DecorItem item)
        {
            var content = UIKit.Surface(_list, $"Objet {item.DisplayName}",
                new Vector2(760f, 118f), UIKit.Cream, new Color(0.72f, 0.66f, 0.55f), 4f, false);

            var row = content.parent.gameObject;

            var name = UIKit.Label(content, $"{item.DisplayName} · {item.Price} pièces", 22, UIKit.Ink);
            name.rectTransform.anchorMin = new Vector2(0f, 1f);
            name.rectTransform.anchorMax = new Vector2(0.62f, 1f);
            name.rectTransform.pivot = new Vector2(0f, 1f);
            name.rectTransform.sizeDelta = new Vector2(0f, 32f);
            name.rectTransform.anchoredPosition = Vector2.zero;

            var effect = UIKit.Label(content, DescribeEffect(item), 16,
                new Color(0.45f, 0.42f, 0.36f), TextAnchor.UpperLeft, FontStyle.Normal);
            effect.rectTransform.anchorMin = new Vector2(0f, 0f);
            effect.rectTransform.anchorMax = new Vector2(0.62f, 1f);
            effect.rectTransform.offsetMin = new Vector2(0f, 6f);
            effect.rectTransform.offsetMax = new Vector2(0f, -38f);

            var check = runner.Game.Shop.CanBuy(item.ItemId, runner.Game.Wallet,
                runner.Game.Save.Inventory, runner.Game.Prestige);
            var itemId = item.ItemId;

            if (check == PurchaseResult.Ok)
            {
                var button = UIKit.PillButton(content, "Acheter", new Vector2(190f, 54f),
                    UIKit.Gold, UIKit.GoldDark, UIKit.Ink, () => runner.BuyDecor(itemId));
                PlaceButtonSlot(button.GetComponent<RectTransform>());
            }
            else
            {
                var reason = UIKit.Label(content, Explain(check), 15, UIKit.Coral,
                    TextAnchor.MiddleCenter, FontStyle.Bold);
                PlaceButtonSlot(reason.rectTransform);
            }

            _rows.Add(row);
        }

        /// <summary>Le bouton d'achat ou son explication occupe toujours le même
        /// emplacement, à droite de la ligne : la liste reste alignée d'un objet à
        /// l'autre, qu'on puisse l'acheter ou non.</summary>
        private static void PlaceButtonSlot(RectTransform rect)
        {
            rect.anchorMin = new Vector2(0.66f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(0f, -27f);
            rect.offsetMax = new Vector2(0f, 27f);
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, 0f);
        }

        private static string Explain(PurchaseResult result)
        {
            switch (result)
            {
                case PurchaseResult.AlreadyOwned:    return "Déjà possédé";
                case PurchaseResult.NotEnoughCoins:  return "Pas assez\nde pièces";
                case PurchaseResult.PrestigeTooLow:  return "Prestige\ninsuffisant";
                case PurchaseResult.NotForSale:      return "Hors\ncommerce";
                default:                             return "Indisponible";
            }
        }

        /// <summary>Traduit l'effet d'un objet : les points de prestige qu'il apporte,
        /// puis le confort qu'il offre chambre par chambre.</summary>
        private static string DescribeEffect(DecorItem item)
        {
            var builder = new StringBuilder();

            if (item.PrestigeValue > 0)
            {
                builder.Append($"+{item.PrestigeValue} prestige");
            }

            var comfort = item.Comfort;

            for (var i = 0; i < comfort.Length; i++)
            {
                if (builder.Length > 0)
                {
                    builder.Append(" · ");
                }

                var percent = Mathf.RoundToInt(Mathf.Abs(1f - comfort[i].decayMultiplier) * 100f);
                var sign = comfort[i].decayMultiplier < 1f ? "ralentit" : "accélère";
                builder.Append($"{NeedLabel(comfort[i].need)} {sign} de {percent}%");
            }

            return builder.Length > 0 ? builder.ToString() : "Décoratif";
        }

        private static string NeedLabel(NeedType need)
        {
            switch (need)
            {
                case NeedType.Cleanliness: return "Propreté";
                case NeedType.Hunger:      return "Faim";
                case NeedType.Play:        return "Jeu";
                case NeedType.Grooming:    return "Toilettage";
                default:                   return need.ToString();
            }
        }

        private void Build()
        {
            var canvas = GetComponentInParent<Canvas>();
            var parent = canvas != null ? canvas.transform : transform;

            // Le bouton d'ouverture, toujours visible, en bas à droite.
            var toggle = UIKit.PillButton(parent, "Boutique", new Vector2(200f, 72f),
                UIKit.Teal, UIKit.TealDark, Color.white, Toggle);
            var toggleRect = toggle.GetComponent<RectTransform>();
            toggleRect.anchorMin = new Vector2(1f, 0f);
            toggleRect.anchorMax = new Vector2(1f, 0f);
            toggleRect.pivot = new Vector2(1f, 0f);
            toggleRect.anchoredPosition = new Vector2(-32f, 32f);

            var content = UIKit.Surface(parent, "Boutique", new Vector2(820f, 720f),
                UIKit.Teal, UIKit.TealDark);

            _panel = content.parent.GetComponent<RectTransform>();
            _panel.anchorMin = new Vector2(0.5f, 0.5f);
            _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.anchoredPosition = Vector2.zero;

            var title = UIKit.Label(content, "BOUTIQUE", 26, Color.white, TextAnchor.MiddleCenter);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.sizeDelta = new Vector2(0f, 44f);
            title.rectTransform.anchoredPosition = Vector2.zero;

            var close = UIKit.PillButton(content, "Fermer", new Vector2(150f, 48f),
                UIKit.Coral, new Color(0.62f, 0.2f, 0.1f), Color.white, Toggle);
            var closeRect = close.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 1f);
            closeRect.anchorMax = new Vector2(1f, 1f);
            closeRect.pivot = new Vector2(1f, 1f);
            closeRect.anchoredPosition = new Vector2(-8f, -8f);

            var scroll = UIKit.Rect(content, "Zone de défilement", Vector2.zero);
            scroll.anchorMin = Vector2.zero;
            scroll.anchorMax = new Vector2(1f, 1f);
            scroll.offsetMin = Vector2.zero;
            scroll.offsetMax = new Vector2(0f, -56f);

            var scrollRect = scroll.gameObject.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;

            var viewport = UIKit.Rect(scroll, "Fenêtre", Vector2.zero);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;
            var mask = viewport.gameObject.AddComponent<RectMask2D>();
            mask.enabled = true;

            _list = UIKit.Rect(viewport, "Liste", Vector2.zero);
            _list.anchorMin = new Vector2(0f, 1f);
            _list.anchorMax = new Vector2(1f, 1f);
            _list.pivot = new Vector2(0.5f, 1f);
            _list.anchoredPosition = Vector2.zero;

            var layout = _list.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10f;
            layout.padding = new RectOffset(4, 4, 4, 4);
            layout.childForceExpandHeight = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childControlWidth = false;
            layout.childAlignment = TextAnchor.UpperCenter;

            var fitter = _list.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.viewport = viewport;
            scrollRect.content = _list;

            _panel.gameObject.SetActive(false);
        }
    }
}
