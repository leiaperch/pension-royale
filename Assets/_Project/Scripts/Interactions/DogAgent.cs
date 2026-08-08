using System;
using System.Collections;
using PensionRoyale.Dogs;
using UnityEngine;

namespace PensionRoyale.Interactions
{
    /// <summary>
    /// Fait marcher un chien jusqu'à un point. Sans ça, on ne peut pas l'appeler, et
    /// « nourrir » se réduit à un bouton qui remplit une jauge.
    ///
    /// Pas de navigation calculée d'avance : le cap est repris à chaque image, et
    /// <see cref="DogNavigation"/> l'écarte de ce qui barre la route. C'est ce qui
    /// distingue un chien d'un objet qui glisse — il traversait jusqu'ici le lit, la niche
    /// et les cloisons sans les voir.
    /// </summary>
    [RequireComponent(typeof(DogView))]
    public class DogAgent : MonoBehaviour
    {
        [SerializeField, Tooltip("Vitesse de marche d'un chien de taille moyenne. La " +
                                 "cadence des pattes se cale dessus, pas l'inverse.")]
        private float walkSpeed = 1.3f;

        [SerializeField, Tooltip("Vitesse de course, après une balle. Volontairement en " +
                                 "deçà du clip, animé pour 4,93 m/s : une chambre fait " +
                                 "cinq mètres, et la traverser en une seconde ne se lit pas.")]
        private float runSpeed = 3.2f;

        [SerializeField, Tooltip("Vitesse de rotation. 540°/s faisait pivoter le chien en " +
                                 "un tiers de seconde, ce qui se lit comme un pivot de " +
                                 "tourelle : à 240 le virage se voit.")]
        private float turnSpeed = 240f;

        [SerializeField, Tooltip("Distance à laquelle le chien considère qu'il est arrivé.")]
        private float arriveDistance = 0.45f;

        [SerializeField, Tooltip("Mètres par seconde carrée. À 4, le chien atteint son " +
                                 "allure de croisière en un tiers de seconde : assez pour " +
                                 "que le départ se voie, assez peu pour qu'il n'ait pas " +
                                 "l'air de patiner au démarrage.")]
        private float acceleration = 4f;

        /// <summary>
        /// En deçà, on vise la cible directement au lieu de suivre son cap. Une distance
        /// où plus aucun obstacle ne peut s'intercaler, le sondage étant lui-même borné
        /// par la distance restante.
        /// </summary>
        private const float ApproachDistance = 1f;

        private DogView _view;
        private Coroutine _routine;

        public bool IsMoving { get; private set; }

        private void Awake() => _view = GetComponent<DogView>();

        /// <summary>
        /// Appelle le chien. Il se tourne, marche, et prévient quand il est arrivé.
        /// Un nouvel appel annule le précédent : la joueuse a toujours le dernier mot.
        /// </summary>
        /// <param name="faceAfter">
        /// Point vers lequel se tourner une fois arrivé. Sans lui, le chien garde le cap
        /// de sa marche et se retrouve **dos à sa gamelle** au moment de manger : le
        /// point d'usage est derrière l'objet, donc marcher vers lui, c'est lui tourner
        /// le dos.
        /// </param>
        /// <param name="running">
        /// Course plutôt que marche. Le chien qui part chercher une balle doit détaler :
        /// c'est ce qui distingue « il obéit » de « il en a envie ».
        /// </param>
        public void GoTo(Vector3 target, Action onArrive = null, Vector3? faceAfter = null,
            bool running = false)
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
            }

            _routine = StartCoroutine(WalkRoutine(target, onArrive, faceAfter, running));
        }

        public void Stop()
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }

            IsMoving = false;
            _view.SetStrideRate(1f);
            _view.PlayIdle();
        }

        private IEnumerator WalkRoutine(Vector3 target, Action onArrive, Vector3? faceAfter,
            bool running)
        {
            IsMoving = true;
            target.y = transform.position.y;

            if (running)
            {
                _view.PlayRun();
            }
            else
            {
                _view.PlayWalk();
            }

            // Deux vitesses distinctes, et c'est tout l'intérêt. Celle du déplacement est
            // choisie pour le jeu : le clip de course est animé pour 4,93 m/s, ce qui
            // ferait traverser une chambre de cinq mètres en une seconde, illisible.
            // Celle des pattes est ensuite calée sur la première, pour que le pas colle au
            // sol quelle que soit l'allure retenue.
            var cruise = (running ? runSpeed : walkSpeed) * transform.localScale.x;
            var stride = _view.GetStrideSpeed(running);

            // Vitesse courante, qui monte et descend au lieu de sauter.
            var speed = 0f;

            // Sécurité : un chien qui n'arrive jamais, parce qu'on lui a donné un point
            // inatteignable, doit finir par abandonner plutôt que marcher indéfiniment.
            var timeout = 12f;

            while (Vector3.Distance(transform.position, target) > arriveDistance && timeout > 0f)
            {
                timeout -= Time.deltaTime;

                var toTarget = target - transform.position;
                toTarget.y = 0f;

                var remaining = toTarget.magnitude;

                // Le cap voulu, puis le cap possible. Les deux se confondent tant que
                // rien ne barre la route, ce qui est le cas courant.
                // En fin de course on vise la cible directement, pour ne pas tourner
                // autour d'elle (voir plus bas) — mais seulement si la ligne droite est
                // libre. Sinon on continue de contourner : un chien qui rejoint sa gamelle
                // à un mètre d'un pot de fleurs doit encore passer à côté du pot.
                var direction = Vector3.zero;
                var clearance = remaining;
                var straightToTarget = false;

                if (remaining > 0.0001f)
                {
                    var heading = toTarget / remaining;

                    if (remaining < ApproachDistance)
                    {
                        clearance = DogNavigation.ClearanceAhead(transform, heading, remaining);
                        straightToTarget = clearance >= remaining;
                    }

                    direction = straightToTarget
                        ? heading
                        : DogNavigation.Steer(transform, heading, remaining, out clearance);
                }

                if (direction.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.RotateTowards(
                        transform.rotation,
                        Quaternion.LookRotation(direction),
                        turnSpeed * Time.deltaTime);
                }

                // On n'avance qu'à proportion de l'alignement : de dos à sa cible, le
                // chien pivote presque sur place, puis reprend de la vitesse en se
                // redressant. Sans ça il partait en crabe, à pleine vitesse et de
                // travers, ce qui est le geste que rien ne fait dans la nature.
                var alignment = direction.sqrMagnitude > 0.0001f
                    ? Mathf.Clamp01(Vector3.Dot(transform.forward, direction.normalized))
                    : 1f;

                // L'alignement décide de l'allure, mais il ne descend jamais sous un
                // tiers : à 0,15 le chien avançait au ralenti dans chaque virage, ce qui
                // se lisait comme un à-coup et non comme un tournant.
                var wanted = cruise * Mathf.Max(0.35f, alignment);

                // Et la vitesse s'installe au lieu de s'imposer. Le chien démarrait à
                // pleine allure sur une image et s'arrêtait net sur une autre : la marche
                // n'avait ni départ ni arrivée, seulement un interrupteur.
                speed = Mathf.MoveTowards(speed, wanted, acceleration * Time.deltaTime);

                // On avance là où l'on regarde, et non vers la cible : sinon le
                // contournement n'aurait aucun effet sur la position, le chien pivoterait
                // en glissant vers l'obstacle.
                //
                // Sauf en fin de course, où l'on reprend la ligne droite. Le rayon de
                // braquage vaut la vitesse divisée par la vitesse de rotation : 0,31 m en
                // marchant, mais 0,76 m au galop, soit plus que les 45 cm du seuil
                // d'arrivée. Un chien lancé tournerait donc autour de sa balle sans jamais
                // l'atteindre, jusqu'au temps mort.
                //
                // Et le pas est borné par ce qui est libre devant : sans ça, un chien
                // acculé finit par entrer dans la cloison, et un rayon lancé de l'intérieur
                // d'un volume n'en rapporte pas les faces arrière — il ressortirait de
                // l'autre côté sans jamais rien voir. Mesuré : la traversée d'une chambre
                // à l'autre passait au travers du mur, avec évitement comme sans.
                var step = DogNavigation.Advance(clearance, speed * Time.deltaTime);

                transform.position = straightToTarget
                    ? Vector3.MoveTowards(transform.position, target, step)
                    : transform.position + transform.forward * step;

                // Rapport entre la distance réellement parcourue et celle que le clip
                // prétend parcourir : c'est lui qui supprime le patinage, virages compris.
                // Il se calcule sur le pas **réellement fait**, et non sur l'allure voulue :
                // un chien arrêté par un obstacle pédalerait sur place à pleine cadence.
                var travelled = Time.deltaTime > 0.0001f ? step / Time.deltaTime : 0f;
                _view.SetStrideRate(stride > 0.01f ? travelled / stride : 1f);

                yield return null;
            }

            IsMoving = false;

            // La cadence revient à la normale avant le repos : sinon un chien arrêté au
            // milieu d'un virage garderait des pattes au ralenti.
            _view.SetStrideRate(1f);

            if (faceAfter.HasValue)
            {
                yield return TurnTowards(faceAfter.Value);
            }

            _view.PlayIdle();
            _routine = null;
            onArrive?.Invoke();
        }

        /// <summary>
        /// Pivote sur place. Le demi-tour se voit, contrairement à une orientation posée
        /// d'un coup, et il occupe le temps qu'il faut pour que le chien ait l'air de
        /// chercher sa gamelle plutôt que d'être téléporté face à elle.
        /// </summary>
        private IEnumerator TurnTowards(Vector3 point)
        {
            var direction = point - transform.position;
            direction.y = 0f;

            if (direction.sqrMagnitude < 0.0001f)
            {
                yield break;
            }

            var wanted = Quaternion.LookRotation(direction);

            while (Quaternion.Angle(transform.rotation, wanted) > 2f)
            {
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, wanted, turnSpeed * Time.deltaTime);
                yield return null;
            }

            transform.rotation = wanted;
        }
    }
}
