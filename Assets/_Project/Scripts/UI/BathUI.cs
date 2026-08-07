using PensionRoyale.Interactions;
using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>
    /// Interface de la scène du bain. Ticket J1-09 : sans elle, la scène est un
    /// cul-de-sac (aucun bouton, aucun retour possible avant 100 % de propreté) et le
    /// frottement n'a aucun retour visuel.
    /// </summary>
    public class BathUI : MonoBehaviour
    {
        [SerializeField] private BathController bath;
        [SerializeField] private BathSceneStarter starter;

        private Image _gaugeFill;

        // La jauge doit refléter la propreté de départ (le chien n'arrive pas à 0 %),
        // mais Begin() tourne dans Start() d'un autre objet : l'ordre entre Awake/OnEnable
        // de deux GameObjects n'est pas garanti. On synchronise donc une fois, dès que
        // Progress existe, plutôt que de risquer une jauge vide sur un chien déjà entamé.
        private bool _synced;

        private void Awake() => Build();

        private void OnEnable()
        {
            if (bath != null)
            {
                bath.CleanlinessChanged += OnCleanlinessChanged;
            }
        }

        private void OnDisable()
        {
            if (bath != null)
            {
                bath.CleanlinessChanged -= OnCleanlinessChanged;
            }
        }

        private void Update()
        {
            if (_synced || bath == null || bath.Progress == null)
            {
                return;
            }

            OnCleanlinessChanged(bath.Progress.Cleanliness);
            _synced = true;
        }

        private void OnCleanlinessChanged(float value)
        {
            if (_gaugeFill != null)
            {
                _gaugeFill.fillAmount = value;
            }
        }

        /// <summary>
        /// Sortie manuelle. Ignorée pendant le rinçage/secouage : le bain est alors déjà
        /// gagné, et couper la coroutine à ce moment-là ferait perdre les derniers pourcents
        /// écrits seulement à la toute fin de <see cref="BathController.Finished"/>.
        /// </summary>
        private void HandleReturnClicked()
        {
            if (bath == null || starter == null)
            {
                return;
            }

            // On refuse pendant le rinçage et le secouage seulement. Exiger d'être en
            // savonnage rouvrait le piège qu'on est venu boucher : quand `Begin` échoue,
            // la phase reste `Idle` et le bouton n'aurait rien fait — or c'est justement
            // le cas où la joueuse a le plus besoin de sortir, puisque le bain ne peut
            // alors plus jamais se terminer.
            if (bath.Phase == BathPhase.Rinsing || bath.Phase == BathPhase.Shaking)
            {
                return;
            }

            starter.AbortAndReturn();
        }

        private void Build()
        {
            var canvas = GetComponentInParent<Canvas>();
            var parent = canvas != null ? canvas.transform : transform;

            // Bouton de sortie, coin haut gauche : c'est là que la joueuse regarde en
            // premier pour quitter, la même convention que les menus du jeu.
            var returnButton = UIKit.PillButton(parent, "Revenir", new Vector2(176f, 64f),
                UIKit.Teal, UIKit.TealDark, Color.white, HandleReturnClicked);

            var buttonRect = returnButton.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0f, 1f);
            buttonRect.anchorMax = new Vector2(0f, 1f);
            buttonRect.pivot = new Vector2(0f, 1f);
            buttonRect.anchoredPosition = new Vector2(32f, -32f);

            // Jauge de propreté, en haut au centre : seul repère de progression pendant
            // qu'on frotte, aujourd'hui totalement absent.
            _gaugeFill = UIKit.Gauge(parent, new Vector2(420f, 40f), UIKit.Gold);
            _gaugeFill.fillAmount = 0f;

            var gaugeRoot = (RectTransform)_gaugeFill.rectTransform.parent;
            gaugeRoot.anchorMin = new Vector2(0.5f, 1f);
            gaugeRoot.anchorMax = new Vector2(0.5f, 1f);
            gaugeRoot.pivot = new Vector2(0.5f, 1f);
            gaugeRoot.anchoredPosition = new Vector2(0f, -32f);

            // Deux quarts de tour, aux bords et à mi-hauteur, comme les flèches de
            // navigation de la pension : même geste, même endroit, rien de nouveau à
            // apprendre. Sans eux, les taches de l'autre flanc sont hors d'atteinte et le
            // bain ne peut jamais se terminer.
            // 45° par appui plutôt qu'un quart de tour : deux crans suffisent à passer
            // d'un flanc à l'autre, et chaque cran reste assez petit pour qu'on suive le
            // chien des yeux au lieu de se demander où on a atterri.
            BuildTurnButton(parent, "‹", 0f, -45f);
            BuildTurnButton(parent, "›", 1f, 45f);
        }

        /// <summary>Une flèche de rotation, ancrée sur un bord. 0 à gauche, 1 à droite.</summary>
        private void BuildTurnButton(Transform parent, string glyph, float side, float degrees)
        {
            var button = UIKit.PillButton(parent, glyph, new Vector2(112f, 112f),
                UIKit.Teal, UIKit.TealDark, Color.white,
                () =>
                {
                    if (bath != null)
                    {
                        bath.OrbitView(degrees);
                    }
                });

            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(side, 0.5f);
            rect.anchorMax = new Vector2(side, 0.5f);
            rect.pivot = new Vector2(side, 0.5f);
            rect.anchoredPosition = new Vector2(side < 0.5f ? 36f : -36f, 0f);

            // Le chevron n'occupe qu'un tiers de son cadratin : à la taille calculée par
            // PillButton il ressemble à une virgule au milieu du bouton.
            var label = button.GetComponentInChildren<Text>();
            label.fontSize = 108;
            label.rectTransform.offsetMin = new Vector2(-40f, -40f);
            label.rectTransform.offsetMax = new Vector2(40f, 40f);
        }
    }
}
