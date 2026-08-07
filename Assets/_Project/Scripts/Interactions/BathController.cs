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
        [Header("Rotation de la vue")]
        [SerializeField, Tooltip("Débattement de part et d'autre du cadrage d'origine.")]
        private float orbitRange = 85f;

        [SerializeField, Tooltip("Hauteur en deçà de laquelle une tache est cachée par la " +
                                 "paroi de la baignoire. Rebord mesuré à 0,74 m.")]
        private float reachableHeight = 0.78f;

        [SerializeField, Tooltip("Distance conservée entre la caméra et ce qu'elle " +
                                 "rencontre en tournant. En deçà, elle rentre dans le mur.")]
        private float wallMargin = 0.55f;

        private RuntimeAnimatorController _previousController;
        private Coroutine _orbit;
        private Coroutine _fidget;
        private float _orbited;

        /// <summary>Position de la caméra au démarrage, centre de l'arc atteignable.</summary>
        private Vector3 _viewAxis;

        private void Awake()
        {
            if (bathCamera == null)
            {
                bathCamera = Camera.main;
            }
        }

        /// <summary>
        /// Fait tourner la vue autour du chien, d'un quart de tour à la fois.
        ///
        /// Les taches sont projetées tout autour du pelage : sans rotation, la moitié
        /// d'entre elles sont de l'autre côté et le bain ne peut jamais se terminer.
        ///
        /// Par boutons et non au glissé : le glissé est déjà le geste du frottement, et
        /// c'est le seul de la scène. Lui ajouter un second sens aurait demandé de
        /// distinguer les deux à chaque image, sur le même doigt.
        ///
        /// Le pivot est le chien, pas la baignoire : c'est lui qu'on regarde, et tourner
        /// autour d'un point décalé le ferait dériver hors du cadre.
        /// </summary>
        public void OrbitView(float degrees)
        {
            if (bathCamera == null || dog == null || _orbit != null)
            {
                return;
            }

            // Débattement borné de part et d'autre du cadrage d'origine. La baignoire est
            // plaquée au mur du fond, robinet contre la cloison : il n'y a rien à voir
            // par-derrière, et le tour complet ferait forcément passer la caméra dehors.
            var wanted = Mathf.Clamp(_orbited + degrees, -orbitRange, orbitRange);

            if (Mathf.Abs(wanted - _orbited) < 1f)
            {
                return;
            }

            var step = wanted - _orbited;
            _orbited = wanted;
            _orbit = StartCoroutine(OrbitRoutine(step));
        }

        private IEnumerator OrbitRoutine(float degrees)
        {
            var pivot = dog.transform.position + Vector3.up * 0.45f;
            var start = bathCamera.transform.position;
            var startRotation = bathCamera.transform.rotation;

            var end = pivot + Quaternion.Euler(0f, degrees, 0f) * (start - pivot);

            // La pièce fait cinq mètres et la baignoire n'est pas au centre : une orbite à
            // rayon constant traverse le mur avant d'avoir fait un quart de tour. On tire
            // donc un rayon du chien vers l'arrivée, et si quelque chose est plus près que
            // la caméra, on la ramène en deçà. Elle se rapproche dans les angles étroits
            // au lieu de passer au travers.
            var flat = end - pivot;
            flat.y = 0f;
            var radius = flat.magnitude;

            if (radius > 0.01f && Physics.Raycast(pivot, flat.normalized, out var hit, radius))
            {
                var safe = Mathf.Max(1.1f, hit.distance - wallMargin);
                end = pivot + flat.normalized * safe + Vector3.up * (end.y - pivot.y);
            }

            var endRotation = Quaternion.LookRotation(pivot - end, Vector3.up);

            // Un quart de tour posé d'un coup se lit comme un saut de caméra. Trois
            // dixièmes de seconde suffisent à comprendre qu'on a tourné autour du chien.
            const float duration = 0.32f;
            var elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));

                bathCamera.transform.position = Vector3.Slerp(start - pivot, end - pivot, t) + pivot;
                bathCamera.transform.rotation = Quaternion.Slerp(startRotation, endRotation, t);
                yield return null;
            }

            bathCamera.transform.position = end;
            bathCamera.transform.rotation = endRotation;
            _orbit = null;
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

            // Mémorisé avant la première rotation : c'est le centre de l'arc que la
            // caméra peut parcourir, donc la référence pour savoir quelle face du chien
            // restera atteignable.
            _viewAxis = bathCamera != null ? bathCamera.transform.position : transform.position;

            // L'avancement est dimensionné sur le nombre de taches **réellement** posées :
            // certaines facettes sont écartées, et une case fantôme empêcherait le bain
            // de se terminer.
            var placed = SpawnSpots(count);
            Progress = new ScrubProgress(placed, start);

            Phase = BathPhase.Soaping;
            _fidget = StartCoroutine(FidgetRoutine());
        }

        /// <summary>
        /// Fait bouger le chien pendant qu'on le savonne.
        ///
        /// L'animation de repos ne remue que la queue : le corps ne bouge pas d'un poil et
        /// le chien a l'air posé là, éteint. On alterne donc avec la posture assise toutes
        /// les quelques secondes. Le changement de silhouette suffit à le rendre vivant,
        /// et les taches sont accrochées aux os : elles suivent le mouvement au lieu de
        /// glisser sur le pelage.
        /// </summary>
        private IEnumerator FidgetRoutine()
        {
            while (Phase == BathPhase.Soaping)
            {
                yield return new WaitForSeconds(Random.Range(3.5f, 6.5f));

                if (Phase != BathPhase.Soaping || dog == null || !dog.IsBound)
                {
                    yield break;
                }

                dog.PlayReaction(Random.Range(1.6f, 2.6f));
            }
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

                // Rien sous le rebord de la baignoire, mesuré à 0,74 m. La paroi cache
                // tout ce qui est en dessous : la tache existe, compte dans l'avancement,
                // et ne peut jamais être frottée. Le bain devient alors impossible à
                // terminer sans qu'on comprenne pourquoi.
                if (worldCentre.y < reachableHeight)
                {
                    continue;
                }

                // Rien non plus sur le flanc opposé à l'arc que la caméra peut atteindre.
                // La rotation ouvre 85° de part et d'autre du cadrage d'origine, pas le
                // tour complet : au-delà, la facette est derrière le chien pour toujours.
                var toStart = _viewAxis - worldCentre;
                toStart.y = 0f;

                var facing = worldNormal;
                facing.y = 0f;

                // Seuil positif, et non « pas trop de dos » : une facette perpendiculaire
                // au regard est déjà rasante, on la frotte de profil sans jamais la voir
                // franchement. Mesuré à -0,25, la moitié des taches restaient hors
                // d'atteinte ; il faut exiger qu'elles regardent vraiment vers l'arc.
                if (toStart.sqrMagnitude > 0.0001f && facing.sqrMagnitude > 0.0001f
                    && Vector3.Dot(facing.normalized, toStart.normalized) < 0.15f)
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
