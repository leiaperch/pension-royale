using System;
using System.Collections;
using PensionRoyale.Dogs;
using UnityEngine;

namespace PensionRoyale.Interactions
{
    /// <summary>
    /// Fait franchir un agrès à un chien : il s'élance, passe **par-dessus ou à travers**,
    /// et ressort de l'autre côté.
    ///
    /// Ça ne peut pas passer par <see cref="DogAgent"/>, et c'est tout l'enjeu : l'agent
    /// évite les obstacles, c'est son métier. Lui demander de traverser une haie revient à
    /// lui demander d'oublier la seule chose qu'il sait faire. Le franchissement pilote
    /// donc la position directement, sur un trajet court et connu d'avance — comme le fait
    /// le parcours d'agility, pour la même raison.
    ///
    /// Le saut est une parabole et non une montée à vitesse constante, qui ressemble à un
    /// ascenseur. Sa hauteur vient de l'agrès : une haie se saute, un tunnel se traverse à
    /// plat, une pataugeoire se patauge.
    /// </summary>
    [RequireComponent(typeof(DogView))]
    public class ObstacleCrossing : MonoBehaviour
    {
        [SerializeField, Tooltip("Vitesse de franchissement. Plus vive que la course " +
                                 "ordinaire : on ne franchit pas une haie en flânant.")]
        private float speed = 3.6f;

        [SerializeField, Tooltip("Vitesse de rotation pendant la mise en place.")]
        private float turnSpeed = 360f;

        private DogView _view;
        private Coroutine _routine;

        /// <summary>Vrai pendant un franchissement.</summary>
        public bool IsCrossing { get; private set; }

        private void Awake() => _view = GetComponent<DogView>();

        /// <summary>
        /// Franchit l'agrès en passant par son centre et en ressortant à l'opposé.
        /// </summary>
        /// <param name="centre">Le centre de l'agrès, qu'on traverse.</param>
        /// <param name="height">
        /// Hauteur du saut. Zéro pour ce qui se traverse à plat.
        /// </param>
        public void Cross(Vector3 centre, float height, Action onDone = null)
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
            }

            _routine = StartCoroutine(CrossRoutine(centre, height, onDone));
        }

        public void Stop()
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }

            IsCrossing = false;
        }

        private IEnumerator CrossRoutine(Vector3 centre, float height, Action onDone)
        {
            IsCrossing = true;

            var start = transform.position;
            var approach = centre - start;
            approach.y = 0f;

            if (approach.sqrMagnitude < 0.0001f)
            {
                IsCrossing = false;
                onDone?.Invoke();
                yield break;
            }

            approach.Normalize();

            // On ressort à la même distance de l'autre côté : le trajet est symétrique
            // autour de l'agrès, donc le sommet du saut tombe pile dessus.
            var span = Vector3.Distance(start, centre);
            var exit = centre + approach * span;

            start.y = transform.position.y;
            exit.y = transform.position.y;

            // Face à l'agrès avant de s'élancer. Un chien qui saute de travers a l'air de
            // glisser, et la mise en place se voit : elle dit « il prend son élan ».
            var facing = Quaternion.LookRotation(approach);

            while (Quaternion.Angle(transform.rotation, facing) > 3f)
            {
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, facing, turnSpeed * Time.deltaTime);
                yield return null;
            }

            transform.rotation = facing;
            _view.PlayRun();

            var total = span * 2f;
            var travelled = 0f;
            var stride = _view.GetStrideSpeed(true);
            _view.SetStrideRate(stride > 0.01f ? speed / stride : 1f);

            while (travelled < total)
            {
                travelled = Mathf.Min(total, travelled + speed * Time.deltaTime);

                var t = travelled / total;
                var position = Vector3.Lerp(start, exit, t);

                // Parabole : nulle aux deux bouts, maximale au passage de l'agrès.
                position.y += height * 4f * t * (1f - t);

                transform.position = position;
                yield return null;
            }

            _view.SetStrideRate(1f);
            _view.PlayIdle();

            IsCrossing = false;
            _routine = null;
            onDone?.Invoke();
        }
    }
}
