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
        // Les bornes de déplacement de l'ancienne vue d'ensemble. La caméra ne se
        // promène plus dans la pension, elle tourne autour de la pièce où elle est
        // posée : ces champs ne sont gardés que parce que le constructeur de scène les
        // écrit encore, et pour ne pas casser les scènes déjà enregistrées.
        [SerializeField, HideInInspector] private Vector2 boundsX = new Vector2(-12f, 12f);
        [SerializeField, HideInInspector] private Vector2 boundsZ = new Vector2(-12f, 12f);

        [Header("Rotation")]
        [SerializeField, Tooltip("Degrés de pivot par pixel de glissé horizontal.")]
        private float orbitSpeed = 0.22f;

        [SerializeField, Tooltip("Débattement de part et d'autre du cadrage de la pièce. " +
                                 "Borné : la pièce n'a que trois murs, tourner au-delà " +
                                 "montre le vide derrière la caméra.")]
        private float orbitRange = 55f;

        [Header("Zoom")]
        [SerializeField] private float zoomSpeed = 0.02f;

        [SerializeField, Tooltip("Distance minimale au point regardé, en mètres.")]
        private float minDistance = 1.6f;

        [SerializeField, Tooltip("Distance maximale au point regardé.")]
        private float maxDistance = 6.5f;

        [SerializeField, Tooltip("Distance de repos, celle du cadrage d'origine d'une pièce.")]
        private float defaultDistance = 3.4f;

        [Header("Tap")]
        [SerializeField, Tooltip("Au-delà de ce déplacement en pixels, le geste est un " +
                                 "glissé et ne sélectionne rien. Critère du ticket J1-05.")]
        private float tapThresholdPixels = 20f;

        [SerializeField, Tooltip("Délai maximum entre deux tapes pour qu'elles comptent " +
                                 "pour une double. 0,35 s est la valeur des systèmes " +
                                 "tactiles : plus court, on rate la double tape ; plus " +
                                 "long, deux gestes distincts finissent par se coller.")]
        private float doubleTapSeconds = 0.35f;

        [SerializeField] private LayerMask selectableLayers = ~0;
        [SerializeField] private float maxPickDistance = 60f;

        /// <summary>Le dernier objet tapé, et quand. Sert à reconnaître la double tape.</summary>
        private Collider _lastTapped;
        private float _lastTapTime;

        /// <summary>Levé sur un vrai tap, avec ce qui a été touché (null si le vide).</summary>
        public event Action<Collider> Tapped;

        /// <summary>
        /// Deux tapes rapprochées sur le même objet.
        ///
        /// La simple tape part quand même la première fois : la double tape s'ajoute à
        /// l'action simple au lieu de la remplacer. Attendre le délai avant d'agir rendrait
        /// **toutes** les tapes du jeu molles d'un quart de seconde, ce qui est le prix le
        /// plus cher qu'on puisse payer sur un jeu au doigt, et pour une seule action.
        /// </summary>
        public event Action<Collider> DoubleTapped;

        [Header("Mise au point sur un chien")]
        [SerializeField, Tooltip("Hauteur de la caméra au-dessus du chien qu'elle regarde. " +
                                 "Réglée pour une caméra qui est déjà dans la pièce : à " +
                                 "4,20 m, l'ancienne valeur de la vue d'ensemble, choisir " +
                                 "un chien faisait bondir la caméra au-dessus des murs.")]
        private float focusHeight = 1.5f;

        [SerializeField, Tooltip("Recul par rapport au chien, pour le voir de trois quarts.")]
        private float focusDistance = 2.6f;

        [SerializeField] private float focusSpeed = 4.5f;

        private Camera _camera;
        private Vector2 _pressPosition;
        private Vector2 _lastPosition;
        private bool _dragging;
        private bool _movedTooFar;

        private bool _focused;
        private Vector3 _focusPosition;
        private Quaternion _focusRotation;

        // La vue de repos n'est plus une position figée mais une orbite : un point
        // regardé, un cap, un piqué, une distance. C'est ce qui permet de tourner autour
        // de la pièce sans sortir du décor, ce qu'un simple glissé de position ne
        // pouvait pas faire — il emmenait la caméra à travers les murs.
        private Vector3 _pivot;
        private float _baseYaw;
        private float _yaw;
        private float _pitch;
        private float _distance = 3.4f;

        /// <summary>Vrai tant que la caméra est posée sur une chambre.</summary>
        public bool IsFocused => _focused;

        /// <summary>
        /// Coupe la lecture du doigt sans figer la caméra. Posé pendant qu'on traîne un
        /// objet : sans ça le même geste déplace l'outil **et** fait glisser la vue, et
        /// le relâchement compte en plus comme un tapotement sur ce qui est dessous.
        /// </summary>
        public bool InputLocked { get; set; }

        /// <summary>Position de repos, recalculée depuis l'orbite.</summary>
        private Vector3 RestPosition =>
            _pivot - RestRotation * Vector3.forward * _distance;

        private Quaternion RestRotation => Quaternion.Euler(_pitch, _yaw, 0f);

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            SetRestView(transform.position, transform.rotation);
        }

        /// <summary>
        /// Plonge sur un point précis, typiquement le chien qu'on vient de sélectionner.
        /// La vue d'ensemble est mémorisée pour qu'on y revienne exactement.
        /// </summary>
        public void FocusOn(Vector3 target)
        {
            // L'orbite courante est la vue de repos : elle survit à la mise au point sans
            // qu'on ait à la mémoriser à part. On y revient en relâchant, exactement.
            _focused = true;

            // Le recul se prend dans l'axe où la caméra regarde déjà, pas sur -Z du monde.
            // En dur, plonger sur un chien du chenil, dont le point de vue regarde vers
            // le fond, plaçait la caméra derrière lui et cadrait un mur.
            var back = Quaternion.Euler(0f, _yaw, 0f) * Vector3.back * focusDistance;

            _focusPosition = target + new Vector3(0f, focusHeight, 0f) + back;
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
            var angles = rotation.eulerAngles;
            _pitch = Mathf.DeltaAngle(0f, angles.x);
            _baseYaw = angles.y;
            _yaw = _baseYaw;
            _distance = defaultDistance;

            // Le point d'orbite est ce que le point de vue regarde, à sa distance de
            // repos. Tourner autour de lui garde le sujet au centre de l'image, alors
            // que pivoter sur soi-même le balaierait hors du cadre au premier geste.
            _pivot = position + rotation * Vector3.forward * _distance;

            // Changer de pièce annule la mise au point sur un chien : sans ça la caméra
            // resterait accrochée à un chien qu'on ne regarde plus.
            _focused = false;

            // Et on coupe, on ne voyage pas.
            //
            // L'amorti de LateUpdate amenait la caméra à sa nouvelle vue en glissant, donc
            // en ligne droite d'un point de vue à l'autre. Mesuré sur la scène : de la
            // salle d'élevage au chenil, ce segment fait 21,6 m et traverse **deux**
            // cloisons ; du chenil au jardin, une. On voyait l'intérieur des murs défiler.
            //
            // Une pension ne se parcourt pas, elle se feuillette : chaque pièce est une
            // vue fermée, et passer de l'une à l'autre est une coupe, comme on tourne une
            // page. L'amorti garde tout son sens pour la mise au point sur un chien, qui
            // se fait à l'intérieur d'une même pièce et ne traverse rien.
            transform.SetPositionAndRotation(RestPosition, RestRotation);
        }

        private void LateUpdate()
        {
            var targetPosition = _focused ? _focusPosition : RestPosition;
            var targetRotation = _focused ? _focusRotation : RestRotation;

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

                Orbit(delta);
                return;
            }

            if (_dragging && pointer.press.wasReleasedThisFrame)
            {
                _dragging = false;

                // Un glissé ne sélectionne jamais, même s'il se termine sur un chien.
                if (!_movedTooFar)
                {
                    var hit = Pick(position);

                    // Deux tapes rapprochées sur le **même** objet valent une double tape.
                    // Le même objet, et pas seulement le même endroit : taper deux fois de
                    // suite au même pixel pendant qu'un chien passe dessous ne veut rien
                    // dire, alors que taper deux fois un objet en veut un.
                    var doubled = hit != null && hit == _lastTapped &&
                                  Time.unscaledTime - _lastTapTime <= doubleTapSeconds;

                    if (doubled)
                    {
                        // On oublie la trace : sans ça une troisième tape formerait une
                        // seconde double tape avec la deuxième, et rester le doigt collé
                        // à l'écran déclencherait en rafale.
                        _lastTapped = null;
                        DoubleTapped?.Invoke(hit);
                        return;
                    }

                    _lastTapped = hit;
                    _lastTapTime = Time.unscaledTime;
                    Tapped?.Invoke(hit);
                }
            }
        }

        /// <summary>
        /// Tourne autour de la pièce. Le glissé horizontal fait pivoter, le vertical
        /// relève ou abaisse le regard.
        ///
        /// Le débattement est borné de part et d'autre du cadrage d'origine : une pièce
        /// n'a que trois murs, et une rotation libre finit toujours par montrer le vide
        /// derrière la caméra. Le piqué est borné plus court encore — plonger à la
        /// verticale sur un chien ne ressemble à rien, et remonter montre le plafond.
        /// </summary>
        private void Orbit(Vector2 delta)
        {
            _yaw = _baseYaw + Mathf.Clamp(
                Mathf.DeltaAngle(_baseYaw, _yaw + delta.x * orbitSpeed),
                -orbitRange, orbitRange);

            _pitch = Mathf.Clamp(_pitch - delta.y * orbitSpeed * 0.6f, -5f, 38f);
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

        /// <summary>
        /// Zoom, positif pour s'éloigner. Aussi appelé par la molette en éditeur.
        ///
        /// C'est une distance au sujet, plus une altitude. L'ancienne version bornait la
        /// hauteur entre 4 et 14 m alors que les points de vue sont à 2,6 : le premier
        /// pincement arrachait donc la caméra hors de la pièce, par le plafond.
        /// </summary>
        public void Zoom(float amount)
        {
            ClearFocus();
            _distance = Mathf.Clamp(_distance + amount, minDistance, maxDistance);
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
