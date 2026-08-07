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

        [SerializeField, Tooltip("Brosse tenue par la joueuse. Suit le doigt et se pose " +
                                 "sur le chien : sans objet visible, frotter revient à " +
                                 "passer un curseur invisible sur un modèle.")]
        private Transform brush;

        [Header("Réglages")]
        [SerializeField, Tooltip("Nombre de taches sur un chien totalement sale. " +
                                 "Un chien à moitié propre en reçoit deux fois moins.")]
        private int maxDirtSpots = 14;

        [SerializeField, Tooltip("Taille d'une tache en unités monde. Le chien fait environ " +
                                 "1,2 m de long : au-delà de 0,12 ça ressemble à du carton collé.")]
        private float spotScale = 0.09f;

        [SerializeField, Tooltip("Boue claire volontairement : une saleté brun foncé " +
                                 "disparaît complètement sur un husky noir ou un dobermann.")]
        private Color dirtColor = new Color(0.62f, 0.48f, 0.30f, 1f);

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

            // Le chien reste animé pendant le bain.
            //
            // Il était figé à vitesse nulle, pour que les taches ne bougent pas sous le
            // doigt. Le résultat était une statue dans une baignoire : plus rien ne
            // bougeait à l'écran, et la scène avait l'air cassée. Les taches sont
            // accrochées aux os, donc elles suivent le pelage — c'était le seul vrai
            // motif de le figer, et il ne tient pas.
            var animator = dog.GetComponent<Animator>();

            if (animator != null)
            {
                animator.speed = 1f;

                // Une image évaluée avant de projeter les taches. Sans elle, on les pose
                // sur la pose de bind du maillage alors que l'écran affiche déjà la
                // première image du repos : elles atterrissent à côté du pelage.
                animator.Update(0f);
            }

            // L'avancement est dimensionné sur le nombre de taches **réellement** posées :
            // certaines facettes sont écartées, et une case fantôme empêcherait le bain
            // de se terminer.
            var placed = SpawnSpots(count);
            Progress = new ScrubProgress(placed, start);

            Phase = BathPhase.Soaping;
        }

        private void Update()
        {
            if (Phase != BathPhase.Soaping)
            {
                return;
            }

            var pointer = Pointer.current;

            if (pointer == null)
            {
                return;
            }

            var pressed = pointer.press.isPressed;
            MoveBrush(pointer.position.ReadValue(), pressed);

            if (!pressed)
            {
                return;
            }

            Scrub(pointer.position.ReadValue());

            if (Progress.IsClean)
            {
                StartCoroutine(RinseThenShake());
            }
        }

        /// <summary>
        /// Pose la brosse sous le doigt, sur le plan du chien face à la caméra. Un léger
        /// balancement quand on frotte, et elle se relève quand on lâche : c'est ce qui
        /// donne l'impression de tenir un objet plutôt que de pointer un curseur.
        /// </summary>
        private void MoveBrush(Vector2 screenPosition, bool pressed)
        {
            if (brush == null || bathCamera == null)
            {
                return;
            }

            var ray = bathCamera.ScreenPointToRay(screenPosition);
            var centre = dog.transform.position + Vector3.up * 0.45f;
            var plane = new Plane(-bathCamera.transform.forward, centre);

            if (!plane.Raycast(ray, out var distance))
            {
                return;
            }

            var target = ray.GetPoint(distance) - bathCamera.transform.forward * 0.12f;
            brush.position = Vector3.Lerp(brush.position, target, 1f - Mathf.Exp(-25f * Time.deltaTime));

            var tilt = pressed ? Mathf.Sin(Time.time * 22f) * 9f : 0f;
            var lift = pressed ? 0f : 22f;

            var wanted = Quaternion.LookRotation(-bathCamera.transform.forward, Vector3.up)
                         * Quaternion.Euler(70f + lift, 0f, tilt);

            brush.rotation = Quaternion.Slerp(brush.rotation, wanted, 1f - Mathf.Exp(-18f * Time.deltaTime));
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

            if (animator != null)
            {
                animator.speed = 1f;

                if (shakeController != null)
                {
                    _previousController = animator.runtimeAnimatorController;
                    animator.runtimeAnimatorController = shakeController;
                }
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

            // Le chien est figé à vitesse nulle pendant le savonnage. Sortir sans la
            // remettre laissait une statue : seul le chemin du rinçage la restaurait, et
            // c'est précisément celui qu'on ne prend pas ici.
            var animator = dog != null ? dog.GetComponent<Animator>() : null;

            if (animator != null)
            {
                animator.speed = 1f;

                if (_previousController != null)
                {
                    animator.runtimeAnimatorController = _previousController;
                }
            }

            Phase = BathPhase.Idle;
        }

        /// <summary>Pose les taches et renvoie combien ont réellement été placées.</summary>
        private int SpawnSpots(int count)
        {
            var skinned = dog.GetComponentInChildren<SkinnedMeshRenderer>();

            if (skinned == null || dirtSpotPrefab == null)
            {
                Debug.LogWarning($"[{name}] Pas de maillage ou pas de prefab de tache.", this);
                return 0;
            }

            // On cuit le maillage dans sa pose courante pour poser les taches sur de
            // vraies facettes. Deux pièges, tous deux payés en direct :
            //   1. BakeMesh rend des positions dans l'espace du renderer, pas dans celui
            //      de la racine du chien. Sans conversion, les taches atterrissent dans
            //      le corps et deviennent invisibles.
            //   2. Le chien est animé. Une tache accrochée à la racine ne suit pas la
            //      déformation, donc on la rattache à l'os le plus proche.
            var baked = new Mesh();
            skinned.BakeMesh(baked, true);

            var vertices = baked.vertices;
            var normals = baked.normals;
            var triangles = baked.triangles;
            var triangleCount = triangles.Length / 3;
            var bones = skinned.bones;

            if (triangleCount == 0)
            {
                Destroy(baked);
                return 0;
            }

            var step = Mathf.Max(1, triangleCount / (count * 3));
            var placed = 0;

            for (var scan = 0; scan < triangleCount && placed < count; scan++)
            {
                var tri = (scan * step + scan * 7) % triangleCount;
                var a = triangles[tri * 3];
                var b = triangles[tri * 3 + 1];
                var c = triangles[tri * 3 + 2];

                var localCentre = (vertices[a] + vertices[b] + vertices[c]) / 3f;
                var localNormal = (normals[a] + normals[b] + normals[c]).normalized;

                var worldCentre = skinned.transform.TransformPoint(localCentre);
                var worldNormal = skinned.transform.TransformDirection(localNormal).normalized;

                // On écarte les facettes qui regardent vers le bas : une tache sous le
                // ventre n'est ni visible ni atteignable au doigt, elle donne juste
                // l'impression que le chien n'est pas sale.
                if (worldNormal.y < -0.15f)
                {
                    continue;
                }

                var parent = NearestBone(bones, worldCentre);
                var spot = Instantiate(dirtSpotPrefab, parent != null ? parent : dog.transform);

                spot.transform.position = worldCentre + worldNormal * 0.02f;

                // Un Quad Unity présente sa face visible du côté -Z. Pointer son +Z le
                // long de la normale tourne donc la tache vers l'intérieur du corps, et
                // le back-face culling la fait disparaître. D'où le signe.
                spot.transform.rotation = Quaternion.LookRotation(-worldNormal);
                spot.Initialise(placed, spotScale, dirtColor);
                spot.Apply(0f);

                _spots.Add(spot);
                placed++;
            }

            if (placed < count)
            {
                Debug.LogWarning($"[{name}] Seulement {placed} taches posées sur {count} demandées.", this);
            }

            Destroy(baked);
            return placed;
        }

        private static Transform NearestBone(Transform[] bones, Vector3 worldPosition)
        {
            Transform best = null;
            var bestDistance = float.MaxValue;

            for (var i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null)
                {
                    continue;
                }

                var distance = (bones[i].position - worldPosition).sqrMagnitude;

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = bones[i];
                }
            }

            return best;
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
