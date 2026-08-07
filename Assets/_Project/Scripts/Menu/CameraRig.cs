using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PensionRoyale.Menu
{
    /// <summary>
    /// Caméra de la pension : glisser pour déplacer, pincer pour zoomer, taper pour
    /// sélectionner. Ticket J1-05.
    ///
    /// Le point délicat est la distinction entre un tap et un drag. Sans seuil, chaque
    /// déplacement de caméra sélectionne accidentellement ce qui se trouve sous le doigt
    /// au moment du relâché, et le jeu devient nerveux.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraRig : MonoBehaviour
    {
        [Header("Déplacement")]
        [SerializeField] private float panSpeed = 0.012f;
        [SerializeField] private Vector2 boundsX = new Vector2(-12f, 12f);
        [SerializeField] private Vector2 boundsZ = new Vector2(-12f, 12f);

        [Header("Zoom")]
        [SerializeField] private float zoomSpeed = 0.02f;
        [SerializeField] private float minHeight = 4f;
        [SerializeField] private float maxHeight = 14f;

        [Header("Tap")]
        [SerializeField, Tooltip("Au-delà de ce déplacement en pixels, le geste est un " +
                                 "glissé et ne sélectionne rien. Critère du ticket J1-05.")]
        private float tapThresholdPixels = 20f;

        [SerializeField] private LayerMask selectableLayers = ~0;
        [SerializeField] private float maxPickDistance = 60f;

        /// <summary>Levé sur un vrai tap, avec ce qui a été touché (null si le vide).</summary>
        public event Action<Collider> Tapped;

        [Header("Mise au point sur une chambre")]
        [SerializeField, Tooltip("Hauteur de la caméra quand elle plonge sur une chambre.")]
        private float focusHeight = 4.2f;

        [SerializeField, Tooltip("Recul par rapport au chien, pour le voir de trois quarts.")]
        private float focusDistance = 3.6f;

        [SerializeField] private float focusSpeed = 4.5f;

        private Camera _camera;
        private Vector2 _pressPosition;
        private Vector2 _lastPosition;
        private bool _dragging;
        private bool _movedTooFar;

        private bool _focused;
        private Vector3 _focusPosition;
        private Quaternion _focusRotation;
        private Vector3 _restPosition;
        private Quaternion _restRotation;

        /// <summary>Vrai tant que la caméra est posée sur une chambre.</summary>
        public bool IsFocused => _focused;

        /// <summary>
        /// Coupe la lecture du doigt sans figer la caméra. Posé pendant qu'on traîne un
        /// objet : sans ça le même geste déplace l'outil **et** fait glisser la vue, et
        /// le relâchement compte en plus comme un tapotement sur ce qui est dessous.
        /// </summary>
        public bool InputLocked { get; set; }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _restPosition = transform.position;
            _restRotation = transform.rotation;
        }

        /// <summary>
        /// Plonge sur un point précis, typiquement le chien qu'on vient de sélectionner.
        /// La vue d'ensemble est mémorisée pour qu'on y revienne exactement.
        /// </summary>
        public void FocusOn(Vector3 target)
        {
            if (!_focused)
            {
                _restPosition = transform.position;
                _restRotation = transform.rotation;
            }

            _focused = true;
            _focusPosition = target + new Vector3(0f, focusHeight, -focusDistance);
            _focusRotation = Quaternion.LookRotation(
                (target + Vector3.up * 0.5f) - _focusPosition, Vector3.up);
        }

        /// <summary>Revient à la vue d'ensemble mémorisée.</summary>
        public void ClearFocus()
        {
            _focused = false;
        }

        /// <summary>
        /// Change la vue de repos, celle vers laquelle la caméra revient.
        ///
        /// C'est ce qui permet de passer d'une chambre à l'autre : la référence ne survole
        /// pas un bâtiment ouvert, elle place la caméra **dans** une pièce fermée, et on
        /// change de pièce plutôt que de reculer. Le glissé de la caméra ne sert donc plus
        /// à parcourir la pension, seulement à ajuster la vue courante.
        /// </summary>
        public void SetRestView(Vector3 position, Quaternion rotation)
        {
            _restPosition = position;
            _restRotation = rotation;

            // Changer de pièce annule la mise au point sur un chien : sans ça la caméra
            // resterait accrochée à un chien qu'on ne regarde plus.
            _focused = false;
        }

        private void LateUpdate()
        {
            var targetPosition = _focused ? _focusPosition : _restPosition;
            var targetRotation = _focused ? _focusRotation : _restRotation;

            // Amorti indépendant du framerate : le même mouvement à 30 et à 60 images.
            var t = 1f - Mathf.Exp(-focusSpeed * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, targetPosition, t);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, t);
        }

        private void Update()
        {
            if (InputLocked)
            {
                return;
            }

            var touches = Touchscreen.current;

            if (touches != null && touches.touches.Count > 1 &&
                touches.touches[1].press.isPressed)
            {
                HandlePinch(touches);
                return;
            }

            HandlePointer();
        }

        private void HandlePointer()
        {
            var pointer = Pointer.current;

            if (pointer == null)
            {
                return;
            }

            var position = pointer.position.ReadValue();

            if (pointer.press.wasPressedThisFrame)
            {
                _pressPosition = position;
                _lastPosition = position;
                _dragging = true;
                _movedTooFar = false;
                return;
            }

            if (_dragging && pointer.press.isPressed)
            {
                var delta = position - _lastPosition;
                _lastPosition = position;

                if ((position - _pressPosition).sqrMagnitude > tapThresholdPixels * tapThresholdPixels)
                {
                    _movedTooFar = true;
                }

                // Glisser pendant qu'on est sur une chambre, c'est vouloir en sortir.
                if (_focused)
                {
                    ClearFocus();
                }

                Pan(delta);
                return;
            }

            if (_dragging && pointer.press.wasReleasedThisFrame)
            {
                _dragging = false;

                // Un glissé ne sélectionne jamais, même s'il se termine sur un chien.
                if (!_movedTooFar)
                {
                    Tapped?.Invoke(Pick(position));
                }
            }
        }

        private void Pan(Vector2 delta)
        {
            // On déplace dans le plan du sol, pas dans celui de l'écran : sinon la caméra
            // s'enfonce dans le décor dès qu'elle est inclinée.
            var forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            var right = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;

            var move = (-right * delta.x - forward * delta.y) * (panSpeed * _restPosition.y);
            var target = _restPosition + move;

            target.x = Mathf.Clamp(target.x, boundsX.x, boundsX.y);
            target.z = Mathf.Clamp(target.z, boundsZ.x, boundsZ.y);
            _restPosition = target;
        }

        private void HandlePinch(Touchscreen touches)
        {
            _dragging = false;

            var a = touches.touches[0];
            var b = touches.touches[1];

            var current = Vector2.Distance(a.position.ReadValue(), b.position.ReadValue());
            var previous = Vector2.Distance(
                a.position.ReadValue() - a.delta.ReadValue(),
                b.position.ReadValue() - b.delta.ReadValue());

            Zoom((previous - current) * zoomSpeed);
        }

        /// <summary>Zoom, positif pour s'éloigner. Aussi appelé par la molette en éditeur.</summary>
        public void Zoom(float amount)
        {
            ClearFocus();

            var position = _restPosition + _restRotation * Vector3.forward * -amount;
            position.y = Mathf.Clamp(position.y, minHeight, maxHeight);
            _restPosition = position;
        }

        private Collider Pick(Vector2 screenPosition)
        {
            var ray = _camera.ScreenPointToRay(screenPosition);

            return Physics.Raycast(ray, out var hit, maxPickDistance, selectableLayers)
                ? hit.collider
                : null;
        }
    }
}
