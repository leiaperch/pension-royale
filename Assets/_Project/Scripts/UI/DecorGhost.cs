using PensionRoyale.Menu;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PensionRoyale.UI
{
    /// <summary>
    /// La pose d'une décoration dans la pièce, à la manière des Sims : l'objet suit le
    /// doigt sur le sol, on le tourne, on valide.
    ///
    /// Le geste est copié sur <see cref="Interactions.WorldToolTray"/>, qui a déjà payé le
    /// prix de ce genre de manipulation : projection sur le plan du sol plutôt que rayon
    /// physique — il n'y a rien à heurter au milieu d'une pièce vide — et caméra sourde
    /// pendant toute la pose, sinon le glissé fait orbiter la pièce au lieu de déplacer
    /// l'objet.
    ///
    /// Le « fantôme » est le vrai prefab, sans ses colliders. Un matériau translucide
    /// obligerait à créer et détruire un matériau par pose, et surtout la joueuse doit voir
    /// **l'objet tel qu'il sera** : c'est toute la demande.
    /// </summary>
    public class DecorGhost : MonoBehaviour
    {
        /// <summary>
        /// Demi-côté utile d'une pièce, en mètres. Les pièces font cinq mètres et leur
        /// ancrage n'est pas tout à fait au centre : on borne un peu en deçà pour qu'un
        /// meuble ne finisse jamais dans une cloison ni derrière la caméra.
        /// </summary>
        private const float HalfExtent = 2.2f;

        private Camera _camera;
        private CameraRig _rig;
        private RectTransform[] _blockers = System.Array.Empty<RectTransform>();

        private Transform _ghost;
        private Transform _anchor;
        private float _rotationY;

        /// <summary>
        /// L'exemplaire déjà posé de l'objet qu'on reprend en main, éteint le temps de la
        /// pose. Sans ça on déplace un fantôme pendant que l'original reste affiché à son
        /// ancienne place, et on croit avoir dupliqué le meuble.
        /// </summary>
        private GameObject _hidden;

        public bool IsPosing => _ghost != null;

        /// <summary>Objet en cours de pose, pour que l'écran sache quoi valider.</summary>
        public string ItemId { get; private set; }

        /// <summary>Vrai si l'objet était déjà dans la pièce : on le déplace, on ne le pose pas.</summary>
        public bool IsMoving { get; private set; }

        public float RotationY => _rotationY;

        /// <summary>Position du fantôme dans le repère de la pièce, bornée à la pièce.</summary>
        public Vector3 LocalPosition
        {
            get
            {
                if (_ghost == null || _anchor == null)
                {
                    return Vector3.zero;
                }

                var local = _anchor.InverseTransformPoint(_ghost.position);
                return new Vector3(
                    Mathf.Clamp(local.x, -HalfExtent, HalfExtent),
                    0f,
                    Mathf.Clamp(local.z, -HalfExtent, HalfExtent));
            }
        }

        public void Configure(Camera worldCamera, CameraRig rig, RectTransform[] blockers)
        {
            _camera = worldCamera != null ? worldCamera : Camera.main;
            _rig = rig;
            _blockers = blockers ?? System.Array.Empty<RectTransform>();
        }

        /// <param name="existing">
        /// L'objet déjà instancié dans la pièce quand on reprend une décoration posée, à
        /// éteindre le temps de la pose. Null pour une première pose.
        /// </param>
        public bool Begin(GameObject prefab, Transform anchor, string itemId,
            Vector3 localPosition, float rotationY, GameObject existing)
        {
            if (prefab == null || anchor == null || _camera == null)
            {
                return false;
            }

            End();

            _anchor = anchor;
            ItemId = itemId;
            IsMoving = existing != null;
            _rotationY = rotationY;

            _hidden = existing;

            if (_hidden != null)
            {
                _hidden.SetActive(false);
            }

            var instance = Instantiate(prefab, anchor);
            instance.name = $"Fantôme {itemId}";
            instance.transform.localPosition = localPosition;
            instance.transform.localRotation = Quaternion.Euler(0f, rotationY, 0f);

            foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
            }

            _ghost = instance.transform;

            if (_rig != null)
            {
                _rig.InputLocked = true;
            }

            return true;
        }

        /// <summary>Fait pivoter l'objet. Par crans : au doigt, viser un angle au degré près
        /// est impossible, et un meuble de travers se remarque tout de suite.</summary>
        public void Turn(float degrees)
        {
            if (_ghost == null)
            {
                return;
            }

            _rotationY = Mathf.Repeat(_rotationY + degrees, 360f);
            _ghost.localRotation = Quaternion.Euler(0f, _rotationY, 0f);
        }

        /// <summary>
        /// Range le fantôme, quelle que soit l'issue. L'exemplaire d'origine est rallumé
        /// même après une validation : c'est <see cref="Rooms.RoomFurnishing"/> qui le
        /// reconstruira, et il ne le fait que si l'aménagement a réellement changé —
        /// reposer un meuble exactement où il était ne déclenche donc rien, et le laisser
        /// éteint le ferait disparaître pour de bon.
        /// </summary>
        public void End()
        {
            if (_ghost != null)
            {
                Destroy(_ghost.gameObject);
                _ghost = null;
            }

            if (_hidden != null)
            {
                _hidden.SetActive(true);
                _hidden = null;
            }

            ItemId = null;
            IsMoving = false;
            _anchor = null;

            if (_rig != null)
            {
                _rig.InputLocked = false;
            }
        }

        private void OnDisable() => End();

        private void Update()
        {
            if (_ghost == null)
            {
                return;
            }

            var pointer = Pointer.current;

            if (pointer == null || !pointer.press.isPressed)
            {
                return;
            }

            var screen = pointer.position.ReadValue();

            // Les barres de l'écran d'aménagement ne doivent pas déplacer l'objet : le
            // doigt qui appuie sur « Tourner » tombe sinon aussi sur le plan du sol, et le
            // meuble saute sous le bouton.
            for (var i = 0; i < _blockers.Length; i++)
            {
                // Une barre masquée ne bloque rien : le catalogue s'efface pendant la pose,
                // et son rectangle continuerait sinon d'interdire tout le bas de l'écran.
                if (_blockers[i] != null && _blockers[i].gameObject.activeInHierarchy
                    && RectTransformUtility.RectangleContainsScreenPoint(_blockers[i], screen, null))
                {
                    return;
                }
            }

            var plane = new Plane(Vector3.up, _anchor.position);
            var ray = _camera.ScreenPointToRay(screen);

            if (!plane.Raycast(ray, out var distance))
            {
                return;
            }

            var local = _anchor.InverseTransformPoint(ray.GetPoint(distance));
            _ghost.localPosition = new Vector3(
                Mathf.Clamp(local.x, -HalfExtent, HalfExtent),
                0f,
                Mathf.Clamp(local.z, -HalfExtent, HalfExtent));
        }
    }
}
