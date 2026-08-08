using System;
using System.Collections;
using PensionRoyale.Dogs;
using UnityEngine;

namespace PensionRoyale.Interactions
{
    /// <summary>
    /// Fait franchir un agrès à un chien, d'un bout à l'autre.
    ///
    /// Ça ne peut pas passer par <see cref="DogAgent"/>, et c'est tout l'enjeu : l'agent
    /// évite les obstacles, c'est son métier. Lui demander de traverser une haie revient à
    /// lui demander d'oublier la seule chose qu'il sait faire. Le franchissement pilote
    /// donc la position directement, sur un trajet court et connu d'avance — comme le fait
    /// le parcours d'agility, pour la même raison.
    ///
    /// Il ne choisit rien : ni le côté, ni l'axe, ni la hauteur. Tout lui est donné, parce
    /// que ces choses-là se mesurent sur l'agrès et non sur le chien. Un composant qui
    /// devine où passer finit toujours par deviner mal.
    /// </summary>
    [RequireComponent(typeof(DogView))]
    public class ObstacleCrossing : MonoBehaviour
    {
        [SerializeField, Tooltip("Vitesse de franchissement. Plus vive que la course " +
                                 "ordinaire : on ne franchit pas une haie en flânant.")]
        private float speed = 3.6f;

        [SerializeField, Tooltip("Vitesse de rotation pendant la mise en place.")]
        private float turnSpeed = 360f;

        [SerializeField, Tooltip("Longueur de la portion sautée, en mètres. À 3,6 m/s, " +
                                 "1,80 m font un demi-seconde en l'air.")]
        private float airborneMeters = 1.8f;

        private DogView _view;
        private Coroutine _routine;

        /// <summary>Vrai pendant un franchissement.</summary>
        public bool IsCrossing { get; private set; }

        private void Awake() => _view = GetComponent<DogView>();

        /// <summary>
        /// Franchit d'un point à l'autre.
        /// </summary>
        /// <param name="entry">Le pied de l'agrès, du côté où se tient le chien.</param>
        /// <param name="exit">L'autre bout.</param>
        /// <param name="height">Hauteur du saut. Zéro pour ce qui se traverse à plat.</param>
        /// <param name="weave">
        /// Amplitude du zigzag, en mètres de part et d'autre de l'axe. C'est ce qui fait
        /// un slalom : sans lui, le chien traverse la rangée de piquets en ligne droite,
        /// c'est-à-dire **à travers** les piquets.
        /// </param>
        /// <param name="weaveCount">Nombre de passages d'un côté à l'autre.</param>
        public void Cross(Vector3 entry, Vector3 exit, float height, float weave = 0f,
            int weaveCount = 0, Action onDone = null)
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
            }

            _routine = StartCoroutine(CrossRoutine(entry, exit, height, weave, weaveCount, onDone));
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

        private IEnumerator CrossRoutine(Vector3 entry, Vector3 exit, float height,
            float weave, int weaveCount, Action onDone)
        {
            IsCrossing = true;

            var ground = transform.position.y;
            entry.y = ground;
            exit.y = ground;

            var axis = exit - entry;
            var total = axis.magnitude;

            if (total < 0.05f)
            {
                IsCrossing = false;
                onDone?.Invoke();
                yield break;
            }

            axis /= total;
            var side = Vector3.Cross(Vector3.up, axis);

            // Face à l'agrès avant de s'élancer, et sur sa ligne. Un chien qui saute une
            // haie de biais a l'air de la contourner, et la mise en place se voit : elle
            // dit « il prend son élan », ce qui est la moitié du plaisir.
            yield return TurnTowards(entry);
            yield return WalkTo(entry);
            yield return TurnTowards(exit);

            _view.PlayRun();

            var travelled = 0f;
            var stride = _view.GetStrideSpeed(true);
            _view.SetStrideRate(stride > 0.01f ? speed / stride : 1f);

            var previous = transform.position;

            // Le saut se déclenche sur la distance, pas au milieu du trajet : c'est
            // l'approche de l'agrès qui commande, et la fin du clip doit tomber sur la
            // retombée. Le chien franchissait jusqu'ici en gardant sa foulée de course,
            // pattes au sol, pendant qu'un code le soulevait de terre : il n'avait pas
            // l'air de sauter, il avait l'air de léviter.
            var jumpSpan = airborneMeters;
            var jumpFrom = Mathf.Max(0f, total * 0.5f - jumpSpan * 0.5f);
            var jumpTo = Mathf.Min(total, jumpFrom + jumpSpan);
            var jumping = false;

            while (travelled < total)
            {
                travelled = Mathf.Min(total, travelled + speed * Time.deltaTime);

                var t = travelled / total;
                var position = entry + axis * travelled;

                // La hauteur ne s'applique que sur la portion sautée, et pas sur tout le
                // trajet : étalée d'un bout à l'autre, elle faisait décoller le chien dès
                // le départ et le posait au sol au dernier centimètre, ce qui se lit comme
                // une bosse et non comme un saut.
                if (height > 0.001f && travelled >= jumpFrom && travelled <= jumpTo)
                {
                    if (!jumping)
                    {
                        jumping = true;
                        _view.PlayJump();
                    }

                    var j = (travelled - jumpFrom) / Mathf.Max(0.01f, jumpTo - jumpFrom);

                    // Parabole : nulle aux deux bouts, maximale au passage de l'agrès. Une
                    // montée à vitesse constante ressemble à un ascenseur.
                    position.y += height * 4f * j * (1f - j);
                }
                else if (jumping && travelled > jumpTo)
                {
                    jumping = false;
                    Audio.GameAudio.Play(Audio.GameSound.Reception, 0.8f);
                    _view.PlayRun();
                    _view.SetStrideRate(stride > 0.01f ? speed / stride : 1f);
                }

                // Et le zigzag, s'il y en a un. Un sinus dont l'amplitude s'éteint aux
                // deux bouts : le chien entre et ressort dans l'axe, il ne débute pas sa
                // course déjà décalé d'un demi-mètre.
                if (weave > 0.001f && weaveCount > 0)
                {
                    var fade = Mathf.Sin(Mathf.PI * t);
                    position += side * (Mathf.Sin(t * Mathf.PI * weaveCount) * weave * fade);
                }

                transform.position = position;

                // Il regarde où il va, zigzag compris : c'est ce qui distingue un chien
                // qui slalome d'un chien qui glisse latéralement en regardant devant.
                var step = position - previous;
                step.y = 0f;

                if (step.sqrMagnitude > 0.000001f)
                {
                    transform.rotation = Quaternion.RotateTowards(
                        transform.rotation,
                        Quaternion.LookRotation(step),
                        turnSpeed * Time.deltaTime);
                }

                previous = position;
                yield return null;
            }

            _view.SetStrideRate(1f);
            _view.PlayIdle();

            IsCrossing = false;
            _routine = null;
            onDone?.Invoke();
        }

        /// <summary>
        /// Va se placer, en marchant. Court trajet et sans évitement : le point de départ
        /// est au pied de l'agrès, calculé pour être libre.
        /// </summary>
        private IEnumerator WalkTo(Vector3 target)
        {
            _view.PlayWalk();

            var stride = _view.GetStrideSpeed(false);
            var pace = Mathf.Min(speed, 1.6f);
            _view.SetStrideRate(stride > 0.01f ? pace / stride : 1f);

            while (Vector3.Distance(transform.position, target) > 0.08f)
            {
                transform.position = Vector3.MoveTowards(
                    transform.position, target, pace * Time.deltaTime);
                yield return null;
            }

            _view.SetStrideRate(1f);
        }

        private IEnumerator TurnTowards(Vector3 point)
        {
            var direction = point - transform.position;
            direction.y = 0f;

            if (direction.sqrMagnitude < 0.0001f)
            {
                yield break;
            }

            var wanted = Quaternion.LookRotation(direction);

            while (Quaternion.Angle(transform.rotation, wanted) > 3f)
            {
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, wanted, turnSpeed * Time.deltaTime);
                yield return null;
            }

            transform.rotation = wanted;
        }
    }
}
