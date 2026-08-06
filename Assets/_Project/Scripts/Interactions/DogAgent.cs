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
        public void GoTo(Vector3 target, Action onArrive = null)
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
            }

            _routine = StartCoroutine(WalkRoutine(target, onArrive));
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

        private IEnumerator WalkRoutine(Vector3 target, Action onArrive)
        {
            IsMoving = true;
            target.y = transform.position.y;

            _view.PlayWalk();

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
                    transform.position, target, walkSpeed * Time.deltaTime);

                yield return null;
            }

            IsMoving = false;
            _view.PlayIdle();
            _routine = null;
            onArrive?.Invoke();
        }
    }
}
