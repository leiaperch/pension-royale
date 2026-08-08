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

        [SerializeField, Tooltip("Mètres de lancer par mètre par seconde de geste. C'est " +
                                 "le réglage qui décide si la balle part mollement ou " +
                                 "traverse la pièce.")]
        private float throwGain = 0.42f;

        [SerializeField, Tooltip("Portée maximale d'un lancer. Une chambre fait cinq " +
                                 "mètres : au-delà, la balle finit dans un mur.")]
        private float throwRange = 4.5f;

        private readonly Dictionary<Transform, Vector3> _restPositions = new Dictionary<Transform, Vector3>();
        private Transform _dragged;
        private ToolKind _draggedKind;
        private bool _visible;

        /// <summary>Vrai quand le chien choisi est au jardin : seule la balle est offerte.</summary>
        private bool _outdoorOnly;
        private int _unlockCountdown;

        // Position au sol et date de la dernière image du glisser, pour connaître la
        // vitesse du geste au moment où le doigt se lève. Sans cet historique, un lancer
        // n'a ni direction ni force : on ne saurait dire que « le doigt était là ».
        private Vector3 _lastGround;
        private Vector3 _groundVelocity;
        private bool _hasLastGround;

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

            // L'étagère apparaît dès qu'un chien est choisi.
            //
            // Elle exigeait en plus que la caméra soit « focalisée », un état hérité de
            // la vue d'ensemble : on survolait la pension et on plongeait sur un box. La
            // caméra est maintenant **dans** la pièce en permanence, donc cette condition
            // n'était plus jamais vraie qu'après un tapotement précis sur le chien, et
            // les outils restaient introuvables — la balle et les croquettes existaient
            // sans qu'on puisse jamais les attraper.
            var shouldShow = runner != null && runner.Selected != null;

            // Dehors, seule la balle a un sens : on ne verse pas des croquettes dans
            // l'herbe et on ne brosse pas un chien qui court. Le jardin est l'endroit où
            // l'on joue, et lui présenter les quatre outils dilue exactement ça.
            var outside = runner != null && runner.IsOutside(runner.Selected);

            if (shouldShow != _visible || outside != _outdoorOnly)
            {
                _outdoorOnly = outside;
                SetVisible(shouldShow);
            }

            if (!_visible)
            {
                return;
            }

            HandleDrag();
        }

        /// <summary>Cet outil a-t-il un sens là où l'on se trouve ?</summary>
        private bool Allowed(ToolKind kind) => !_outdoorOnly || kind == ToolKind.Balle;

        private void SetVisible(bool visible)
        {
            _visible = visible;

            foreach (var slot in slots)
            {
                if (slot.prop != null)
                {
                    slot.prop.gameObject.SetActive(visible && Allowed(slot.kind));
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
                    TrackGroundSpeed(world);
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

        /// <summary>
        /// Mémorise la vitesse du geste au sol, lissée sur deux images.
        ///
        /// Lissé parce qu'un doigt sur écran capacitif produit une image de bruit à
        /// l'arrêt : prendre la dernière image telle quelle donne des lancers qui partent
        /// de travers alors que le geste était droit.
        /// </summary>
        private void TrackGroundSpeed(Vector3 ground)
        {
            if (_hasLastGround && Time.deltaTime > 0f)
            {
                var instant = (ground - _lastGround) / Time.deltaTime;
                _groundVelocity = Vector3.Lerp(_groundVelocity, instant, 0.5f);
            }

            _lastGround = ground;
            _hasLastGround = true;
        }

        /// <summary>
        /// Lâcher la balle, c'est la lancer. Le point d'arrivée vient du geste : sa
        /// direction donne le cap, sa vitesse la distance. Un doigt immobile au moment du
        /// relâchement pose donc la balle à ses pieds, ce qui est exactement ce qu'on
        /// attend de quelqu'un qui ne lance pas.
        /// </summary>
        private bool TryThrow()
        {
            if (_draggedKind != ToolKind.Balle || runner == null || !_hasLastGround)
            {
                return false;
            }

            var flat = new Vector3(_groundVelocity.x, 0f, _groundVelocity.z);
            var landing = _lastGround + Vector3.ClampMagnitude(flat * throwGain, throwRange);

            if (!runner.ThrowBall(_dragged, landing, groundHeight))
            {
                return false;
            }

            // La balle redevient saisissable tout de suite : c'est ce qui fait la boucle.
            // On la relance sans repasser par l'étagère, y compris pendant que le chien
            // court — il changera de cap, comme un vrai chien à qui on relance trop tôt.
            SetGrabbable(_dragged, true);
            return true;
        }

        private void Drop(Vector2 screen)
        {
            // La balle part avant tout examen de ce qu'il y a dessous : un lancer se juge
            // au geste, pas à ce qui se trouve sous le doigt au moment du relâchement.
            if (TryThrow())
            {
                _dragged = null;
                _hasLastGround = false;
                _groundVelocity = Vector3.zero;
                _unlockCountdown = 2;
                return;
            }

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
            _hasLastGround = false;
            _groundVelocity = Vector3.zero;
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
