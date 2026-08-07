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
    /// Déplacement volontairement rudimentaire : pas de navigation, pas d'évitement. Une
    /// chambre fait cinq mètres sur cinq et ne contient aucun obstacle entre la gamelle
    /// et le panier, une ligne droite suffit et coûte mille fois moins cher.
    /// </summary>
    [RequireComponent(typeof(DogView))]
    public class DogAgent : MonoBehaviour
    {
        [SerializeField] private float walkSpeed = 1.4f;

        [SerializeField, Tooltip("Vitesse quand le chien court, après une balle. Un chien " +
                                 "qui rapporte au pas de promenade n'a l'air de rien vouloir.")]
        private float runSpeed = 3.6f;

        [SerializeField] private float turnSpeed = 540f;

        [SerializeField, Tooltip("Distance à laquelle le chien considère qu'il est arrivé.")]
        private float arriveDistance = 0.45f;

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
            _view.PlayIdle();
        }

        private IEnumerator WalkRoutine(Vector3 target, Action onArrive, Vector3? faceAfter,
            bool running)
        {
            IsMoving = true;
            target.y = transform.position.y;

            var speed = running ? runSpeed : walkSpeed;

            if (running)
            {
                _view.PlayRun();
            }
            else
            {
                _view.PlayWalk();
            }

            // Sécurité : un chien qui n'arrive jamais, parce qu'on lui a donné un point
            // inatteignable, doit finir par abandonner plutôt que marcher indéfiniment.
            var timeout = 12f;

            while (Vector3.Distance(transform.position, target) > arriveDistance && timeout > 0f)
            {
                timeout -= Time.deltaTime;

                var direction = target - transform.position;
                direction.y = 0f;

                if (direction.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.RotateTowards(
                        transform.rotation,
                        Quaternion.LookRotation(direction),
                        turnSpeed * Time.deltaTime);
                }

                transform.position = Vector3.MoveTowards(
                    transform.position, target, speed * Time.deltaTime);

                yield return null;
            }

            IsMoving = false;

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
