using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>
    /// Le bouton qui remplace trois portes par une seule : carnet, boutique, élevage.
    ///
    /// Chacune avait sa propre pastille, plantée dans un coin de l'écran en permanence,
    /// alors qu'on n'ouvre l'une d'elles que de temps en temps — bien moins souvent qu'on
    /// ne regarde ses chiens. Trois portes toujours là pour trois gestes occasionnels,
    /// c'est trois boutons de trop en permanence. Un seul bouton « Menu », en bas à droite,
    /// déplie un petit choix des portes qui ont un sens à cet instant ; en choisir une
    /// ferme le choix et ouvre l'écran visé, exactement comme <see cref="CodexUI"/> et
    /// <see cref="FurnishingUI"/> le faisaient déjà pour leur propre porte.
    ///
    /// Les trois écrans gardent toute leur logique : ce composant ne fait qu'appeler leurs
    /// points d'entrée publics (<see cref="CodexUI.Open"/>, <see cref="FurnishingUI.Open"/>,
    /// <see cref="BreedingUI.Enter"/>). Il ne construit ni ne referme rien d'autre — un
    /// écran à la fois reste la règle de chacun de ces trois écrans, pas la sienne.
    /// </summary>
    public class PensionMenuUI : MonoBehaviour
    {
        [SerializeField] private PensionRunner runner;
        [SerializeField, Tooltip("Le carnet de collection.")]
        private CodexUI codex;
        [SerializeField, Tooltip("L'aménagement et la boutique.")]
        private FurnishingUI shop;

        [SerializeField, Tooltip("Facultatif. La porte de l'élevage, en mode « porte » " +
                                 "(le champ runner de son propre inspecteur est renseigné, " +
                                 "pas son champ starter). Absente des scènes qui n'ont pas " +
                                 "de salle d'élevage.")]
        private BreedingUI breedingDoor;

        private RectTransform _button;
        private RectTransform _popup;
        private GameObject _breedingRow;
        private bool _open;
        private float _nextPoll;

        private void Awake() => Build();

        private void OnEnable()
        {
            if (runner != null)
            {
                runner.ModeChanged += Refresh;
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (runner != null)
            {
                runner.ModeChanged -= Refresh;
            }
        }

        private void Update()
        {
            // L'entrée « Élevage » dépend de la pièce où l'on se tient, qui change sans
            // rien signaler : même battement que la porte d'élevage elle-même, tant que
            // le menu est ouvert. Fermé, il ne coûte rien de la laisser rafraîchir aussi
            // : le menu s'ouvrira alors toujours sur un état à jour.
            if (Time.time < _nextPoll)
            {
                return;
            }

            _nextPoll = Time.time + 0.25f;
            RefreshBreedingRow();
        }

        private void Toggle()
        {
            _open = !_open;
            _popup.gameObject.SetActive(_open);

            if (_open)
            {
                RefreshBreedingRow();
            }
        }

        private void Choose(System.Action open)
        {
            _open = false;
            _popup.gameObject.SetActive(false);
            open();
        }

        /// <summary>
        /// Le bouton s'efface pendant qu'un autre écran plein est ouvert : le carnet et
        /// l'aménagement ferment déjà tout le reste à leur ouverture, et la fiche du chien
        /// recouvre justement ce coin de l'écran. Même critère que la navigation entre
        /// pièces.
        /// </summary>
        private void Refresh()
        {
            if (runner == null)
            {
                return;
            }

            var busy = runner.IsFurnishing || runner.IsSheetOpen;

            if (busy)
            {
                _open = false;
                _popup.gameObject.SetActive(false);
            }

            _button.gameObject.SetActive(!busy);
        }

        private void RefreshBreedingRow()
        {
            if (_breedingRow != null)
            {
                _breedingRow.SetActive(breedingDoor != null && breedingDoor.IsAvailable);
            }
        }

        // ---------------------------------------------------------------- montage

        private void Build()
        {
            var canvas = GetComponentInParent<Canvas>();
            var parent = canvas != null ? canvas.transform : transform;

            BuildButton(parent);
            BuildPopup(parent);
        }

        /// <summary>
        /// Bas droite : le coin qu'occupaient « Boutique » et « Élevage », l'un au-dessus
        /// de l'autre. Un seul bouton y tient désormais leur place, et celle du carnet.
        /// </summary>
        private void BuildButton(Transform parent)
        {
            var button = UIKit.PillButton(parent, "Menu", new Vector2(200f, 72f),
                UIKit.Teal, UIKit.TealDark, Color.white, Toggle);

            button.gameObject.name = "Bouton Menu";
            _button = button.GetComponent<RectTransform>();
            _button.anchorMin = new Vector2(1f, 0f);
            _button.anchorMax = new Vector2(1f, 0f);
            _button.pivot = new Vector2(1f, 0f);
            _button.anchoredPosition = new Vector2(-32f, 32f);
        }

        /// <summary>
        /// Le choix déplié, juste au-dessus du bouton qui l'ouvre — comme la file
        /// d'accueil se déplie au-dessus de sa pastille.
        /// </summary>
        private void BuildPopup(Transform parent)
        {
            var content = UIKit.Surface(parent, "Menu déplié", new Vector2(240f, 256f),
                UIKit.Teal, UIKit.TealDark);

            _popup = content.parent.GetComponent<RectTransform>();
            _popup.anchorMin = new Vector2(1f, 0f);
            _popup.anchorMax = new Vector2(1f, 0f);
            _popup.pivot = new Vector2(1f, 0f);
            _popup.anchoredPosition = new Vector2(-32f, 116f);

            var blocker = _popup.gameObject.AddComponent<Image>();
            blocker.color = Color.clear;
            blocker.raycastTarget = true;

            var list = UIKit.Rect(content, "Liste", Vector2.zero);
            list.anchorMin = Vector2.zero;
            list.anchorMax = Vector2.one;
            list.offsetMin = Vector2.zero;
            list.offsetMax = Vector2.zero;

            var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.padding = new RectOffset(8, 8, 8, 8);
            layout.childForceExpandWidth = false;
            layout.childControlWidth = false;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = false;
            layout.childAlignment = TextAnchor.UpperCenter;

            AddEntry(list, "Carnet", () => Choose(codex.Open));
            AddEntry(list, "Boutique", () => Choose(shop.Open));

            _breedingRow = AddEntry(list, "Élevage",
                () => Choose(() => breedingDoor.Enter()));
            _breedingRow.SetActive(false);

            _popup.gameObject.SetActive(false);
        }

        private GameObject AddEntry(Transform parent, string label,
            UnityEngine.Events.UnityAction action)
        {
            var button = UIKit.PillButton(parent, label, new Vector2(200f, 64f),
                UIKit.Cream, new Color(0.72f, 0.66f, 0.55f), UIKit.Ink, action);

            return button.gameObject;
        }
    }
}
