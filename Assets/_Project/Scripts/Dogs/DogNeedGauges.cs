using System;
using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Les quatre jauges affichées au-dessus du chien. Ticket J1-06.
    ///
    /// Toujours dans l'ordre de <see cref="NeedType"/>, jamais réordonnées : la joueuse
    /// doit pouvoir lire « la troisième est dans le rouge » sans réfléchir.
    ///
    /// L'interface est construite en code plutôt que par un prefab, parce qu'elle vit
    /// sur des coques recyclées par le pool : la construire au réveil garantit qu'elle
    /// suit toujours la coque, même après un aller-retour en réserve.
    /// </summary>
    [RequireComponent(typeof(DogView))]
    public class DogNeedGauges : MonoBehaviour
    {
        [SerializeField, Tooltip("Hauteur de la barrette au-dessus du sol du chien.")]
        private float heightAboveDog = 0.95f;

        [SerializeField] private float width = 0.7f;
        [SerializeField] private float barHeight = 0.075f;
        [SerializeField] private float spacing = 0.028f;

        [Header("Couleurs, voir l'identité visuelle")]
        [SerializeField] private Color okColor = new Color(1f, 0.79f, 0.24f);
        [SerializeField] private Color alertColor = new Color(0.89f, 0.38f, 0.24f);
        [SerializeField] private Color trackColor = new Color(0.09f, 0.33f, 0.37f, 0.85f);

        private DogView _view;
        private NeedService _service;
        private Image[] _fills;
        private RectTransform _root;
        private Camera _camera;
        private float[] _shown;

        private static readonly int NeedCount = Enum.GetValues(typeof(NeedType)).Length;

        public void Initialise(NeedService service)
        {
            _service = service;
        }

        private void Awake()
        {
            _view = GetComponent<DogView>();
            Build();
        }

        private void OnEnable()
        {
            _camera = Camera.main;
            Refresh(true);
        }

        private void LateUpdate()
        {
            if (_root == null)
            {
                return;
            }

            if (!_view.IsBound)
            {
                _root.gameObject.SetActive(false);
                return;
            }

            _root.gameObject.SetActive(true);

            if (_camera == null)
            {
                _camera = Camera.main;
            }

            if (_camera != null)
            {
                // Panneau publicitaire : la barrette fait toujours face à la caméra,
                // sinon elle disparaît dès que celle-ci tourne autour de la chambre.
                _root.forward = _camera.transform.forward;
            }

            Refresh(false);
        }

        private void Refresh(bool force)
        {
            if (_fills == null || !_view.IsBound)
            {
                return;
            }

            var alert = _service != null && _service.Settings != null
                ? _service.Settings.AlertThreshold
                : 0.3f;

            for (var i = 0; i < _fills.Length; i++)
            {
                var value = _view.Instance.GetNeed((NeedType)i);

                // On ne touche au visuel que si la valeur a bougé de façon perceptible :
                // reconstruire un Canvas à chaque image pour un dixième de pixel coûte
                // cher et ne se voit pas.
                if (!force && Mathf.Abs(value - _shown[i]) < 0.005f)
                {
                    continue;
                }

                _shown[i] = value;
                _fills[i].fillAmount = value;
                _fills[i].color = value <= alert ? alertColor : okColor;
            }
        }

        private void Build()
        {
            var canvasObject = new GameObject("Jauges", typeof(RectTransform));
            _root = canvasObject.GetComponent<RectTransform>();
            _root.SetParent(transform, false);
            _root.localPosition = new Vector3(0f, heightAboveDog, 0f);

            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 10;

            var totalHeight = NeedCount * barHeight + (NeedCount - 1) * spacing;
            _root.sizeDelta = new Vector2(width, totalHeight);
            _root.localScale = Vector3.one;

            _fills = new Image[NeedCount];
            _shown = new float[NeedCount];

            for (var i = 0; i < NeedCount; i++)
            {
                var y = totalHeight * 0.5f - barHeight * 0.5f - i * (barHeight + spacing);

                var track = MakeBar($"Fond {(NeedType)i}", _root, y, trackColor);
                var fill = MakeBar("Remplissage", track, 0f, okColor);

                var fillImage = fill.GetComponent<Image>();
                fillImage.type = Image.Type.Filled;
                fillImage.fillMethod = Image.FillMethod.Horizontal;
                fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
                fillImage.fillAmount = 1f;

                _fills[i] = fillImage;
                _shown[i] = -1f;
            }
        }

        private RectTransform MakeBar(string barName, RectTransform parent, float y, Color color)
        {
            var go = new GameObject(barName, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);

            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;

            if (parent == _root)
            {
                rect.sizeDelta = new Vector2(width, barHeight);
                rect.anchoredPosition = new Vector2(0f, y);
            }
            else
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(0.01f, 0.01f);
                rect.offsetMax = new Vector2(-0.01f, -0.01f);
            }

            return rect;
        }
    }
}
