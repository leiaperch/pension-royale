using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>Outils que la joueuse peut prendre en main.</summary>
    public enum CareTool
    {
        Aucun,
        Croquettes,
        Eau,
        Brosse,
        Balle
    }

    /// <summary>
    /// Le plateau d'outils, en bas de l'écran. Ticket J1-20, inspiré directement de la
    /// référence.
    ///
    /// C'est ce qui transforme les soins en gestes : on **sort** les croquettes, puis on
    /// les pose dans la gamelle, puis on appelle le chien. Un bouton qui remplit une
    /// jauge d'un coup n'est pas s'occuper d'un animal.
    ///
    /// L'outil tenu reste visible et sélectionné : sans ça on ne sait plus ce qu'on a en
    /// main entre deux gestes.
    /// </summary>
    public class ToolTrayUI : MonoBehaviour
    {
        [SerializeField] private PensionRunner runner;

        public CareTool Current { get; private set; } = CareTool.Aucun;
        public event Action<CareTool> ToolChanged;

        private readonly Dictionary<CareTool, RectTransform> _highlights =
            new Dictionary<CareTool, RectTransform>();

        private Text _hint;

        private static readonly (CareTool tool, string label)[] Tools =
        {
            (CareTool.Croquettes, "Croquettes"),
            (CareTool.Eau, "Eau"),
            (CareTool.Brosse, "Brosse"),
            (CareTool.Balle, "Balle")
        };

        private void Awake() => Build();

        public void Select(CareTool tool)
        {
            // Retaper sur l'outil qu'on tient déjà le repose : c'est le geste naturel
            // pour annuler, et ça évite un bouton « annuler » de plus.
            Current = Current == tool ? CareTool.Aucun : tool;

            foreach (var pair in _highlights)
            {
                pair.Value.gameObject.SetActive(pair.Key == Current);
            }

            _hint.text = Hint(Current);
            ToolChanged?.Invoke(Current);
        }

        private static string Hint(CareTool tool)
        {
            switch (tool)
            {
                case CareTool.Croquettes: return "Touche la gamelle pour la remplir";
                case CareTool.Eau:        return "Touche l'écuelle pour la remplir";
                case CareTool.Brosse:     return "Touche le chien pour le brosser";
                case CareTool.Balle:      return "Touche le chien pour jouer";
                default:                  return "Choisis un objet, ou caresse un chien";
            }
        }

        private void Build()
        {
            var canvas = GetComponentInParent<Canvas>();
            var parent = canvas != null ? canvas.transform : transform;

            var width = Tools.Length * 132f + 40f;
            var content = UIKit.Surface(parent, "Plateau", new Vector2(width, 150f),
                UIKit.Teal, UIKit.TealDark);

            var root = content.parent.GetComponent<RectTransform>();
            root.anchorMin = new Vector2(0.5f, 0f);
            root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.anchoredPosition = new Vector2(0f, 28f);

            var row = UIKit.Rect(content, "Outils", new Vector2(0f, 96f));
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = Vector2.zero;

            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childForceExpandWidth = false;
            layout.childControlWidth = false;
            layout.childAlignment = TextAnchor.MiddleCenter;

            foreach (var (tool, label) in Tools)
            {
                var captured = tool;
                var button = UIKit.PillButton(row, label, new Vector2(122f, 92f),
                    UIKit.Cream, new Color(0.72f, 0.66f, 0.55f), UIKit.Ink,
                    () => Select(captured));

                // Le liseré doré signale l'outil en main. Il est éteint au départ et
                // n'apparaît que sur celui qu'on tient.
                var highlight = UIKit.Rect(button.transform, "Sélection", new Vector2(122f, 92f));
                var image = highlight.gameObject.AddComponent<Image>();
                image.sprite = UIKit.Rounded;
                image.type = Image.Type.Sliced;
                image.color = new Color(1f, 0.79f, 0.24f, 0.55f);
                image.raycastTarget = false;
                highlight.anchorMin = Vector2.zero;
                highlight.anchorMax = Vector2.one;
                highlight.offsetMin = new Vector2(-4f, -4f);
                highlight.offsetMax = new Vector2(4f, 4f);
                highlight.SetAsFirstSibling();
                highlight.gameObject.SetActive(false);

                _highlights[tool] = highlight;
            }

            _hint = UIKit.Label(content, Hint(CareTool.Aucun), 19, Color.white, TextAnchor.MiddleCenter);
            _hint.rectTransform.anchorMin = new Vector2(0f, 0f);
            _hint.rectTransform.anchorMax = new Vector2(1f, 0f);
            _hint.rectTransform.pivot = new Vector2(0.5f, 0f);
            _hint.rectTransform.sizeDelta = new Vector2(0f, 30f);
            _hint.rectTransform.anchoredPosition = Vector2.zero;
        }
    }
}
