using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>
    /// Le vocabulaire visuel du jeu, en un seul endroit. Voir l'identité visuelle.
    ///
    /// Une seule recette, appliquée partout : **dégradé clair vers foncé, contour blanc
    /// épais, reflet blanc sur le tiers haut, ombre pleine de la couleur foncée en bas.**
    /// C'est ce qui donne l'aspect plastique verni de Dog Hotel, et c'est ce qui manquait
    /// aux premiers écrans, faits de rectangles beiges.
    ///
    /// Tout est construit avec le sprite arrondi intégré à Unity : aucune image à
    /// produire, et les bords restent nets à n'importe quelle définition.
    /// </summary>
    public static class UIKit
    {
        public static readonly Color Teal = new Color(0.18f, 0.71f, 0.77f);
        public static readonly Color TealDark = new Color(0.09f, 0.50f, 0.56f);
        public static readonly Color TealLight = new Color(0.35f, 0.83f, 0.87f);
        public static readonly Color Gold = new Color(1f, 0.79f, 0.24f);
        public static readonly Color GoldDark = new Color(0.82f, 0.56f, 0.07f);
        public static readonly Color Coral = new Color(0.95f, 0.38f, 0.24f);
        public static readonly Color Ink = new Color(0.11f, 0.16f, 0.14f);
        public static readonly Color Cream = new Color(1f, 0.97f, 0.91f);

        private static Sprite _rounded;
        private static Font _font;

        /// <summary>
        /// Sprite arrondi, **fabriqué à la volée**.
        ///
        /// La ressource intégrée « UI/Skin/UISprite.psd » n'existe que dans l'éditeur :
        /// à l'exécution elle échoue silencieusement et l'interface se retrouve nue,
        /// avec une erreur par élément. Elle aurait de toute façon cassé le build Android.
        /// On dessine donc le coin arrondi une fois, en 9 tranches.
        /// </summary>
        public static Sprite Rounded => _rounded ??= BuildRoundedSprite();

        private static Sprite BuildRoundedSprite(int size = 64, int radius = 22)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "UIKit_Rounded",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color32[size * size];

            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    // Distance au rectangle intérieur : nulle au centre, elle ne grandit
                    // que dans les coins, ce qui donne exactement un rectangle arrondi.
                    var cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    var cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    var d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));

                    // Un pixel de transition : sans lui les coins sont en escalier.
                    var alpha = Mathf.Clamp01(radius - d + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();

            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
        }

        /// <summary>
        /// Police ronde et grasse. On passe par une police système plutôt que la police
        /// héritée d'Unity, qui est une Arial fine et donne à tout un air de maquette.
        /// La police définitive sera embarquée dans l'APK (Fredoka), voir l'identité.
        /// </summary>
        /// <summary>
        /// La police du jeu, **livrée avec lui**.
        ///
        /// Elle allait chercher Verdana, Trebuchet MS, Segoe UI ou Arial dans les polices
        /// du système. Aucune des quatre n'existe sur Android : ce sont des polices
        /// Windows. Un jeu mobile ne peut pas emprunter la police de la machine qui l'a
        /// compilé, il doit emporter la sienne.
        ///
        /// Nunito, sous licence SIL Open Font, arrondie et lisible en petit — ce que
        /// demande une interface au pouce. La licence est à côté du fichier.
        ///
        /// Les polices du système restent en secours, et le secours du secours est la
        /// police intégrée de Unity : à ce stade, on préfère un texte laid à pas de texte
        /// du tout.
        /// </summary>
        public static Font Font
        {
            get
            {
                if (_font != null)
                {
                    return _font;
                }

                _font = UnityEngine.Resources.Load<Font>("Polices/Nunito");

                if (_font == null)
                {
                    Debug.LogWarning("[UI] Nunito introuvable dans Resources/Polices : " +
                                     "on retombe sur une police du système.");

                    _font = Font.CreateDynamicFontFromOSFont(
                        new[] { "Verdana", "Trebuchet MS", "Segoe UI", "Roboto", "Arial" }, 32);
                }

                return _font ?? UnityEngine.Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            return rect;
        }

        private static Image Sliced(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var image = go.AddComponent<Image>();
            image.sprite = Rounded;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static void Stretch(RectTransform rect, float inset = 0f, Vector2 offset = default)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset) + offset;
            rect.offsetMax = new Vector2(-inset, -inset) + offset;
        }

        /// <summary>
        /// Une surface du jeu : ombre portée, contour blanc, remplissage, reflet.
        /// Renvoie le rectangle **intérieur**, où l'on met le contenu.
        /// </summary>
        public static RectTransform Surface(Transform parent, string name, Vector2 size,
            Color fill, Color shadow, float border = 5f, bool gloss = true)
        {
            var root = Rect(parent, name, size);

            // Ombre pleine et non floue : c'est ce qui donne l'aspect autocollant.
            var shadowImage = Sliced(root, "Ombre", shadow);
            Stretch(shadowImage.rectTransform, 0f, new Vector2(0f, -6f));

            var borderImage = Sliced(root, "Contour", Color.white);
            Stretch(borderImage.rectTransform);

            var fillImage = Sliced(root, "Fond", fill);
            Stretch(fillImage.rectTransform, border);

            if (gloss)
            {
                // Reflet sur le tiers haut, comme sur un objet verni.
                var glossImage = Sliced(root, "Reflet", new Color(1f, 1f, 1f, 0.28f));
                var g = glossImage.rectTransform;
                g.anchorMin = new Vector2(0f, 0.55f);
                g.anchorMax = new Vector2(1f, 1f);
                g.offsetMin = new Vector2(border + 4f, 0f);
                g.offsetMax = new Vector2(-border - 4f, -border - 3f);
            }

            var content = Rect(root, "Contenu", size);
            Stretch(content, border + 6f);
            return content;
        }

        public static Text Label(Transform parent, string content, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Bold)
        {
            var go = new GameObject("Texte", typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var text = go.AddComponent<Text>();
            text.font = Font;
            text.text = content;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>Bouton pastille. L'or est réservé à l'action principale, une par écran.</summary>
        public static Button PillButton(Transform parent, string label, Vector2 size,
            Color fill, Color shadow, Color textColor, UnityEngine.Events.UnityAction action)
        {
            var content = Surface(parent, $"Bouton {label}", size, fill, shadow);
            var root = content.parent.GetComponent<RectTransform>();

            var text = Label(content, label, Mathf.RoundToInt(size.y * 0.42f), textColor, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);

            // La cible de clic est posée sur la racine, pas sur le contenu : sinon les
            // bords arrondis ne réagissent pas au doigt.
            var hit = root.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;

            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;

            // Le son de tape est posé ici et nulle part ailleurs : **tous** les boutons du
            // jeu passent par cette fabrique, donc aucun ne peut être oublié. L'écrire à
            // chaque appel aurait garanti l'inverse.
            //
            // Avant l'action, pas après : une action qui change de scène ne rendrait
            // jamais la main, et le bouton du bain resterait muet.
            button.onClick.AddListener(() => Audio.GameAudio.Play(Audio.GameSound.Tape));
            button.onClick.AddListener(action);
            return button;
        }

        /// <summary>
        /// Jauge segmentée. Les crans comptent : on lit une progression bien mieux
        /// qu'avec une barre lisse, et c'est la signature visuelle de la référence.
        /// </summary>
        public static Image Gauge(Transform parent, Vector2 size, Color fill)
        {
            var root = Rect(parent, "Jauge", size);

            var border = Sliced(root, "Contour", Color.white);
            Stretch(border.rectTransform);

            var track = Sliced(root, "Fond", new Color(0.09f, 0.33f, 0.37f));
            Stretch(track.rectTransform, 4f);

            var bar = Sliced(root, "Remplissage", fill);
            var rect = bar.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.offsetMin = new Vector2(6f, 6f);
            rect.offsetMax = new Vector2(-6f, -6f);

            bar.type = Image.Type.Filled;
            bar.fillMethod = Image.FillMethod.Horizontal;
            bar.fillOrigin = (int)Image.OriginHorizontal.Left;
            bar.fillAmount = 1f;
            return bar;
        }
    }
}
