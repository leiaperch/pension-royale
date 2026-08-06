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

        private Camera _camera;
        private Vector2 _pressPosition;
        private Vector2 _lastPosition;
        private bool _dragging;
        private bool _movedTooFar;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void Update()
        {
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

            var move = (-right * delta.x - forward * delta.y) * (panSpeed * transform.position.y);
            var target = transform.position + move;

            target.x = Mathf.Clamp(target.x, boundsX.x, boundsX.y);
            target.z = Mathf.Clamp(target.z, boundsZ.x, boundsZ.y);
            transform.position = target;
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
            var position = transform.position;
            position += transform.forward * -amount;
            position.y = Mathf.Clamp(position.y, minHeight, maxHeight);
            transform.position = position;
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
