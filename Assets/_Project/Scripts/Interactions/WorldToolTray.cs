using System;
using System.Collections.Generic;
using PensionRoyale.Dogs;
using PensionRoyale.Menu;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PensionRoyale.Interactions
{
    public enum ToolKind
    {
        Croquettes,
        Eau,
        Brosse,
        Balle
    }

    /// <summary>
    /// L'étagère d'outils, en vrais objets 3D qu'on **détache** pour s'en servir.
    ///
    /// Ce n'est pas une barre de boutons : on attrape le sac de croquettes, on le
    /// traîne jusqu'à la gamelle, on lâche. Le geste ressemble à ce qu'il représente,
    /// et c'est ce qui manquait à la version précédente.
    ///
    /// L'étagère est accrochée à la caméra et **n'apparaît que dans un box** : dans la
    /// vue d'ensemble on choisit un chien, on ne le soigne pas.
    /// </summary>
    public class WorldToolTray : MonoBehaviour
    {
        [Serializable]
        public class ToolSlot
        {
            public ToolKind kind;
            public Transform prop;
        }

        [SerializeField] private PensionRunner runner;
        [SerializeField] private CameraRig cameraRig;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private ToolSlot[] slots;

        [SerializeField, Tooltip("Hauteur du plan de dépose, au niveau du sol des chambres.")]
        private float groundHeight;

        private readonly Dictionary<Transform, Vector3> _restPositions = new Dictionary<Transform, Vector3>();
        private Transform _dragged;
        private ToolKind _draggedKind;
        private bool _visible;
        private int _unlockCountdown;

        private void Awake()
        {
            if (worldCamera == null)
            {
                worldCamera = Camera.main;
            }

            foreach (var slot in slots)
            {
                if (slot.prop != null)
                {
                    _restPositions[slot.prop] = slot.prop.localPosition;
                }
            }

            SetVisible(false);
        }

        private void Update()
        {
            // La caméra reste sourde une image de plus après le lâcher, sinon elle
            // interprète ce relâchement comme un tapotement sur ce qu'il y a dessous.
            if (_unlockCountdown > 0 && --_unlockCountdown == 0 && cameraRig != null)
            {
                cameraRig.InputLocked = false;
            }

            // L'étagère suit l'état de la caméra : visible dans un box, rangée dehors.
            var shouldShow = cameraRig != null && cameraRig.IsFocused
                             && runner != null && runner.Selected != null;

            if (shouldShow != _visible)
            {
                SetVisible(shouldShow);
            }

            if (!_visible)
            {
                return;
            }

            HandleDrag();
        }

        private void SetVisible(bool visible)
        {
            _visible = visible;

            foreach (var slot in slots)
            {
                if (slot.prop != null)
                {
                    slot.prop.gameObject.SetActive(visible);
                }
            }

            if (!visible && _dragged != null)
            {
                ReturnToShelf();
            }
        }

        private void HandleDrag()
        {
            var pointer = Pointer.current;

            if (pointer == null || worldCamera == null)
            {
                return;
            }

            var screen = pointer.position.ReadValue();

            if (pointer.press.wasPressedThisFrame)
            {
                TryGrab(screen);
                return;
            }

            if (_dragged == null)
            {
                return;
            }

            if (pointer.press.isPressed)
            {
                // L'objet suit le doigt sur le plan du sol, en flottant un peu au-dessus :
                // posé à ras, il disparaît sous le mobilier.
                if (ProjectToGround(screen, out var world))
                {
                    var target = world + Vector3.up * 0.35f;
                    var movement = target - _dragged.position;
                    _dragged.position = target;
                    DragOver(screen, movement);
                }

                return;
            }

            Drop(screen);
        }

        private void TryGrab(Vector2 screen)
        {
            var ray = worldCamera.ScreenPointToRay(screen);

            if (!Physics.Raycast(ray, out var hit, 30f))
            {
                return;
            }

            foreach (var slot in slots)
            {
                if (slot.prop == null || !hit.transform.IsChildOf(slot.prop))
                {
                    continue;
                }

                _dragged = slot.prop;
                _draggedKind = slot.kind;

                // On sort l'objet de l'étagère pour qu'il cesse de suivre la caméra
                // pendant qu'on le déplace dans le monde.
                _dragged.SetParent(null, true);

                // L'objet traîné doit cesser d'être touchable, sinon le rayon de dépose
                // le heurte lui-même : il est toujours pile sous le doigt.
                SetGrabbable(_dragged, false);

                if (cameraRig != null)
                {
                    cameraRig.InputLocked = true;
                }

                return;
            }
        }

        /// <summary>
        /// Signale que l'outil passe sur quelque chose, pendant le glisser.
        ///
        /// Certains gestes se jouent en chemin et pas au lâcher : la brosse se **passe**
        /// sur le pelage. Attendre le relâchement en ferait un bouton de plus, ce qui est
        /// exactement ce qu'on cherche à éviter.
        /// </summary>
        private void DragOver(Vector2 screen, Vector3 movement)
        {
            if (runner == null || movement.sqrMagnitude < 1e-8f)
            {
                return;
            }

            var ray = worldCamera.ScreenPointToRay(screen);

            if (!Physics.Raycast(ray, out var hit, 30f))
            {
                return;
            }

            var dog = hit.collider.GetComponentInParent<DogView>();

            if (dog != null)
            {
                runner.DragOverDog(_draggedKind, dog, movement);
            }
        }

        private void Drop(Vector2 screen)
        {
            var ray = worldCamera.ScreenPointToRay(screen);
            if (Physics.Raycast(ray, out var hit, 30f) && runner != null)
            {
                var fixture = hit.collider.GetComponentInParent<RoomFixture>();

                if (fixture != null)
                {
                    runner.DropOnFixture(_draggedKind, fixture);
                }
                else
                {
                    var dog = hit.collider.GetComponentInParent<DogView>();

                    if (dog != null)
                    {
                        runner.DropOnDog(_draggedKind, dog);
                    }
                }
            }

            // Qu'on ait réussi ou non, l'objet revient à sa place : ne rien signaler dit
            // « pas ici » plus vite qu'un message d'erreur.
            ReturnToShelf();
            _unlockCountdown = 2;
        }

        private void ReturnToShelf()
        {
            if (_dragged == null)
            {
                return;
            }

            _dragged.SetParent(transform, false);
            SetGrabbable(_dragged, true);

            if (_restPositions.TryGetValue(_dragged, out var rest))
            {
                _dragged.localPosition = rest;
                _dragged.localRotation = Quaternion.identity;
            }

            _dragged = null;
        }

        private static void SetGrabbable(Transform prop, bool grabbable)
        {
            foreach (var collider in prop.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = grabbable;
            }
        }

        private bool ProjectToGround(Vector2 screen, out Vector3 world)
        {
            var plane = new Plane(Vector3.up, new Vector3(0f, groundHeight, 0f));
            var ray = worldCamera.ScreenPointToRay(screen);

            if (plane.Raycast(ray, out var distance))
            {
                world = ray.GetPoint(distance);
                return true;
            }

            world = Vector3.zero;
            return false;
        }
    }
}
