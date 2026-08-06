using System.Collections;
using System.Collections.Generic;
using PensionRoyale.Dogs;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PensionRoyale.Interactions
{
    public enum BathPhase
    {
        Idle,
        Soaping,
        Rinsing,
        Shaking,
        Done
    }

    /// <summary>
    /// Le bain. Ticket J1-09.
    ///
    /// Déroulé : on savonne au doigt jusqu'à ce que toutes les taches soient parties, on
    /// rince, le chien se secoue, il ressort propre.
    ///
    /// La propreté est écrite dans <see cref="DogInstance"/> **à chaque frottement**, pas
    /// à la fin : quitter le bain au milieu conserve tout ce qui a été gagné, ce qui est
    /// un critère explicite du ticket.
    /// </summary>
    public class BathController : MonoBehaviour
    {
        [Header("Références")]
        [SerializeField] private DogView dog;
        [SerializeField] private Camera bathCamera;
        [SerializeField] private DirtSpot dirtSpotPrefab;
        [SerializeField] private ParticleSystem waterBurst;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip shakeClip;
        [SerializeField] private RuntimeAnimatorController shakeController;

        [Header("Réglages")]
        [SerializeField, Tooltip("Nombre de taches sur un chien totalement sale. " +
                                 "Un chien à moitié propre en reçoit deux fois moins.")]
        private int maxDirtSpots = 14;

        [SerializeField] private float spotScale = 0.12f;
        [SerializeField] private Color dirtColor = new Color(0.36f, 0.26f, 0.15f, 0.95f);

        [SerializeField, Tooltip("Vitesse de nettoyage sous le doigt, par seconde de contact.")]
        private float scrubSpeed = 2.2f;

        [SerializeField, Tooltip("Rayon de la brosse en unités monde.")]
        private float brushRadius = 0.16f;

        [SerializeField] private float rinseDuration = 1.4f;

        public BathPhase Phase { get; private set; } = BathPhase.Idle;
        public ScrubProgress Progress { get; private set; }

        /// <summary>Levée à chaque gain de propreté, pour rafraîchir l'interface.</summary>
        public event System.Action<float> CleanlinessChanged;

        public event System.Action Finished;

        private readonly List<DirtSpot> _spots = new List<DirtSpot>();
        private RuntimeAnimatorController _previousController;

        private void Awake()
        {
            if (bathCamera == null)
            {
                bathCamera = Camera.main;
            }
        }

        /// <summary>Prépare et démarre un bain sur le chien assigné.</summary>
        public void Begin()
        {
            if (dog == null || !dog.IsBound)
            {
                Debug.LogError($"[{name}] Aucun chien lié, bain impossible.", this);
                return;
            }

            ClearSpots();

            var start = dog.Instance.GetNeed(NeedType.Cleanliness);
            var count = Mathf.Max(3, Mathf.RoundToInt(maxDirtSpots * (1f - start)));

            Progress = new ScrubProgress(count, start);
            SpawnSpots(count);

            Phase = BathPhase.Soaping;
        }

        private void Update()
        {
            if (Phase != BathPhase.Soaping)
            {
                return;
            }

            var pointer = Pointer.current;

            if (pointer == null || !pointer.press.isPressed)
            {
                return;
            }

            Scrub(pointer.position.ReadValue());

            if (Progress.IsClean)
            {
                StartCoroutine(RinseThenShake());
            }
        }

        private void Scrub(Vector2 screenPosition)
        {
            if (bathCamera == null)
            {
                return;
            }

            var ray = bathCamera.ScreenPointToRay(screenPosition);
            var gained = 0f;

            // On ne cherche pas la tache la plus proche du rayon en 3D, on frotte toutes
            // celles qui tombent sous le rayon de la brosse : au doigt, une caresse large
            // est plus agréable qu'un pointage précis.
            for (var i = 0; i < _spots.Count; i++)
            {
                var spot = _spots[i];

                if (spot == null || Progress.GetSpot(spot.Index) >= 1f)
                {
                    continue;
                }

                var toSpot = spot.transform.position - ray.origin;
                var along = Vector3.Dot(toSpot, ray.direction);

                if (along <= 0f)
                {
                    continue;
                }

                var distance = Vector3.Distance(ray.origin + ray.direction * along, spot.transform.position);

                if (distance > brushRadius)
                {
                    continue;
                }

                // Plus le doigt est au centre de la tache, plus ça frotte vite.
                var strength = 1f - distance / brushRadius;
                gained += Progress.Scrub(spot.Index, scrubSpeed * strength * Time.deltaTime);
                spot.Apply(Progress.GetSpot(spot.Index));
            }

            if (gained <= 0f)
            {
                return;
            }

            // Écriture immédiate dans les données du chien : c'est ce qui rend
            // l'interruption sans perte.
            dog.Instance.SetNeed(NeedType.Cleanliness, Progress.Cleanliness);
            CleanlinessChanged?.Invoke(Progress.Cleanliness);
        }

        private IEnumerator RinseThenShake()
        {
            Phase = BathPhase.Rinsing;

            if (waterBurst != null)
            {
                waterBurst.Play();
            }

            yield return new WaitForSeconds(rinseDuration);

            Phase = BathPhase.Shaking;

            var animator = dog.GetComponent<Animator>();

            if (animator != null && shakeController != null)
            {
                _previousController = animator.runtimeAnimatorController;
                animator.runtimeAnimatorController = shakeController;
            }

            if (audioSource != null && shakeClip != null)
            {
                audioSource.PlayOneShot(shakeClip);
            }

            if (waterBurst != null)
            {
                waterBurst.Emit(60);
            }

            yield return new WaitForSeconds(1.6f);

            if (animator != null && _previousController != null)
            {
                animator.runtimeAnimatorController = _previousController;
            }

            dog.Instance.SetNeed(NeedType.Cleanliness, 1f);
            CleanlinessChanged?.Invoke(1f);

            ClearSpots();
            Phase = BathPhase.Done;
            Finished?.Invoke();
        }

        /// <summary>
        /// Quitte le bain en cours de route. Rien n'est annulé : la propriété a déjà été
        /// écrite au fil des frottements.
        /// </summary>
        public void Abort()
        {
            StopAllCoroutines();
            ClearSpots();
            Phase = BathPhase.Idle;
        }

        private void SpawnSpots(int count)
        {
            var skinned = dog.GetComponentInChildren<SkinnedMeshRenderer>();

            if (skinned == null || dirtSpotPrefab == null)
            {
                Debug.LogWarning($"[{name}] Pas de maillage ou pas de prefab de tache.", this);
                return;
            }

            // On cuit le maillage animé pour poser les taches sur de vraies facettes
            // plutôt qu'à l'aveugle dans la boîte englobante, ce qui les ferait flotter.
            var baked = new Mesh();
            skinned.BakeMesh(baked, true);

            var vertices = baked.vertices;
            var normals = baked.normals;
            var triangles = baked.triangles;
            var triangleCount = triangles.Length / 3;

            if (triangleCount == 0)
            {
                Object.Destroy(baked);
                return;
            }

            var step = Mathf.Max(1, triangleCount / count);

            for (var i = 0; i < count; i++)
            {
                var tri = (i * step + i * 7) % triangleCount;
                var a = triangles[tri * 3];
                var b = triangles[tri * 3 + 1];
                var c = triangles[tri * 3 + 2];

                var centre = (vertices[a] + vertices[b] + vertices[c]) / 3f;
                var normal = (normals[a] + normals[b] + normals[c]).normalized;

                var spot = Instantiate(dirtSpotPrefab, dog.transform);
                spot.transform.localPosition = centre + normal * 0.012f;
                spot.transform.localRotation = Quaternion.LookRotation(normal);
                spot.Initialise(i, spotScale, dirtColor);
                spot.Apply(0f);

                _spots.Add(spot);
            }

            Object.Destroy(baked);
        }

        private void ClearSpots()
        {
            for (var i = 0; i < _spots.Count; i++)
            {
                if (_spots[i] != null)
                {
                    Destroy(_spots[i].gameObject);
                }
            }

            _spots.Clear();
        }
    }
}
