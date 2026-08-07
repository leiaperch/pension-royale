using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>
    /// Le bandeau permanent : combien on a, et à quel niveau de prestige. Sans lui la
    /// boucle « gagner → dépenser » est invisible, le portefeuille ne se voit nulle part.
    ///
    /// Coin haut droit : le haut gauche est pris par <see cref="ReceptionUI"/>, le haut
    /// centre par <see cref="RoomNavUI"/>, le bas par l'étagère d'outils.
    /// </summary>
    public class HudUI : MonoBehaviour
    {
        [SerializeField] private PensionRunner runner;

        private Text _coinsValue;
        private Text _prestigeValue;

        private void Awake() => Build();

        private void OnEnable()
        {
            if (runner != null)
            {
                runner.Changed += Refresh;

                // Le runner a déjà construit sa partie dans son propre Awake : Unity
                // termine la passe Awake de tous les objets avant d'entamer la passe
                // OnEnable, donc runner.Game existe déjà ici (même hypothèse que
                // ReceptionUI, qui lit runner.Game.Queue dès son propre OnEnable).
                if (runner.Game != null)
                {
                    runner.Game.Wallet.CoinsChanged += OnCoinsChanged;
                }
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (runner != null)
            {
                runner.Changed -= Refresh;

                if (runner.Game != null)
                {
                    runner.Game.Wallet.CoinsChanged -= OnCoinsChanged;
                }
            }
        }

        private void OnCoinsChanged(int coins) => Refresh();

        private void Refresh()
        {
            if (runner == null || runner.Game == null)
            {
                return;
            }

            _coinsValue.text = runner.Game.Wallet.Coins.ToString();
            _prestigeValue.text = runner.Game.Prestige.ToString();
        }

        private void Build()
        {
            var canvas = GetComponentInParent<Canvas>();
            var parent = canvas != null ? canvas.transform : transform;

            var content = UIKit.Surface(parent, "Bandeau", new Vector2(320f, 96f),
                UIKit.Teal, UIKit.TealDark);

            var panel = content.parent.GetComponent<RectTransform>();
            panel.anchorMin = new Vector2(1f, 1f);
            panel.anchorMax = new Vector2(1f, 1f);
            panel.pivot = new Vector2(1f, 1f);
            panel.anchoredPosition = new Vector2(-32f, -32f);

            // Deux blocs côte à côte, chacun étiquette au-dessus et valeur en dessous :
            // même lecture qu'une jauge, sans qu'un chiffre nu sorte de nulle part.
            BuildStat(content, "PIÈCES", new Vector2(0f, 0.5f), new Vector2(0.5f, 1f),
                out _coinsValue, UIKit.Cream);

            BuildStat(content, "PRESTIGE", new Vector2(0.5f, 0.5f), new Vector2(1f, 1f),
                out _prestigeValue, Color.white);
        }

        private static void BuildStat(Transform content, string caption, Vector2 anchorMin,
            Vector2 anchorMax, out Text value, Color valueColor)
        {
            var label = UIKit.Label(content, caption, 14, new Color(1f, 1f, 1f, 0.75f),
                TextAnchor.LowerCenter, FontStyle.Normal);
            label.rectTransform.anchorMin = anchorMin;
            label.rectTransform.anchorMax = anchorMax;
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;

            value = UIKit.Label(content, "0", 32, valueColor, TextAnchor.UpperCenter);
            value.rectTransform.anchorMin = new Vector2(anchorMin.x, anchorMin.y - 0.5f);
            value.rectTransform.anchorMax = new Vector2(anchorMax.x, anchorMax.y - 0.5f);
            value.rectTransform.offsetMin = Vector2.zero;
            value.rectTransform.offsetMax = Vector2.zero;
        }
    }
}
