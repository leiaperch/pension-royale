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

        [SerializeField, Tooltip("Allure sur un agrès qui se monte : une passerelle se " +
                                 "parcourt au trot, pas au galop.")]
        private float climbSpeed = 2.2f;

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
            int weaveCount = 0, Action onDone = null, GardenPlaySpot climbOn = null)
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
            }

            _routine = StartCoroutine(
                CrossRoutine(entry, exit, height, weave, weaveCount, onDone, climbOn));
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
            float weave, int weaveCount, Action onDone, GardenPlaySpot climbOn = null)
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

            // On ne monte pas une passerelle au galop. Le trot du clip de marche, poussé
            // à 2,2 m/s, tient la patte au sol et laisse voir la montée ; le clip de
            // course, animé pour 4,93 m/s, tournerait à 0,45 de sa cadence — au ralenti.
            var climbing = climbOn != null && climbOn.Climbs;
            var pace = climbing ? climbSpeed : speed;

            if (climbing)
            {
                _view.PlayWalk();
            }
            else
            {
                _view.PlayRun();
            }

            var travelled = 0f;
            var stride = _view.GetStrideSpeed(!climbing);
            _view.SetStrideRate(stride > 0.01f ? pace / stride : 1f);

            var previous = transform.position;

            // Le saut se cale sur le clip, et non l'inverse.
            //
            // C'est le renversement qui règle le « saut bizarre ». Jusqu'ici le code
            // décidait d'une portion sautée en mètres, soulevait le chien sur une parabole
            // de son cru, et lançait un clip par-dessus en espérant que ça tombe juste. Ça
            // ne tombait jamais juste, et pour deux raisons mesurées : le clip joué ne
            // décollait pas d'un centimètre, et il faisait glisser le corps de 6,45 m vers
            // l'avant dans sa propre coque.
            //
            // Maintenant le clip fournit l'élévation, et le code ne complète que ce qui
            // manque pour passer au-dessus de l'agrès. Sur les petits agrès il ne complète
            // rien du tout : le chien saute pour de vrai, sans un gramme de lévitation.
            // Lequel des deux sauts ? Celui dont le sommet ne **dépasse pas** ce qu'il faut
            // franchir. Le grand soulève de 1,30 m à lui seul : parfait pour une haie de
            // 1,52, absurde pour un cerceau dont le trou est à 87 cm, où le chien
            // survolait l'anneau entier. L'élévation vient du clip, pas du code, et la
            // seule chose qu'on puisse faire est de choisir.
            var scale = transform.localScale.y;
            var bigApex = Dogs.DogView.JumpApexHeight * scale;
            var small = height > 0.001f && bigApex > height + 0.10f;

            var clipAir = small ? Dogs.DogView.HopAir : Dogs.DogView.JumpAir;
            var takeoff = small ? Dogs.DogView.HopTakeoff : Dogs.DogView.JumpTakeoff;
            var landAt = small ? Dogs.DogView.HopLanding : Dogs.DogView.JumpLanding;


            // Combien de trajet consacrer au vol. Plus de la moitié et le chien décolle
            // avant d'avoir pris son élan ; au-delà de 2,4 m le vol s'étire en planeur.
            var wantedAir = Mathf.Min(2.4f, total * 0.55f);
            var rate = Mathf.Clamp(speed * clipAir / Mathf.Max(0.1f, wantedAir), 0.8f, 2.2f);
            var airDistance = speed * clipAir / rate;

            var jumpFrom = Mathf.Max(0f, total * 0.5f - airDistance * 0.5f);

            // Le clip commence par un ramassé : il faut le lancer **avant** le décollage,
            // exactement du temps que dure ce ramassé. C'est ce qui donne l'élan visible.
            var callAt = Mathf.Max(0f, jumpFrom - speed * takeoff / rate);

            var jumps = height > 0.001f && !climbing;
            var hopping = false;
            var called = false;
            var landed = false;
            var clipTime = 0f;

            while (travelled < total)
            {
                travelled = Mathf.Min(total, travelled + pace * Time.deltaTime);

                var t = travelled / total;
                var position = entry + axis * travelled;

                // Sur un agrès qui se monte, le chien suit le dessus relevé de l'agrès.
                // Pas de parabole : la hauteur ne vient pas de son saut, elle vient de ce
                // sur quoi il marche.
                if (climbing)
                {
                    position.y = ground + climbOn.HeightAtWorld(position);

                    // L'animation suit la pente, elle ne se décide pas d'avance : sur une
                    // rampe le chien trotte, sur le bord d'une table il bondit. C'est la
                    // vitesse verticale qui départage, et elle est déjà calculée.
                    var rise = (position.y - previous.y) / Mathf.Max(0.0001f, Time.deltaTime);
                    var wantsHop = Mathf.Abs(rise) > 0.7f;

                    if (wantsHop != hopping)
                    {
                        hopping = wantsHop;

                        if (hopping)
                        {
                            _view.PlayHop();
                            _view.SetStrideRate(1f);
                        }
                        else
                        {
                            _view.PlayWalk();
                            _view.SetStrideRate(stride > 0.01f ? pace / stride : 1f);
                        }
                    }
                }

                if (jumps && !landed)
                {
                    if (!called && travelled >= callAt)
                    {
                        called = true;

                        if (small)
                        {
                            _view.PlayHop();
                        }
                        else
                        {
                            _view.PlayJump();
                        }

                        _view.SetStrideRate(rate);
                    }

                    if (called)
                    {
                        clipTime += Time.deltaTime * rate;

                        var j = Mathf.Clamp01((clipTime - takeoff) / clipAir);

                        // Ce qu'il faudrait pour passer l'agrès, moins ce que le clip fait
                        // déjà. Jamais négatif : on ne plaque pas le chien au sol pendant
                        // qu'il saute, on se contente de ne rien ajouter.
                        var wanted = height * 4f * j * (1f - j);
                        position.y += Mathf.Max(0f, wanted -
                            (small ? _view.HopLiftAt(clipTime) : _view.JumpLiftAt(clipTime)));

                        if (clipTime >= landAt)
                        {
                            landed = true;
                            Audio.GameAudio.Play(Audio.GameSound.Reception, 0.8f);
                            _view.PlayRun();
                            _view.SetStrideRate(stride > 0.01f ? speed / stride : 1f);
                        }
                    }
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

                // La pente se lit sur le pas lui-même : en gardant sa composante verticale,
                // le chien se cabre en montant et pique du nez en descendant, sans qu'on
                // ait à calculer d'angle. Ailleurs on l'annule, sinon il plongerait vers le
                // sol pendant la retombée d'un saut.
                if (!climbing)
                {
                    step.y = 0f;
                }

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

            // Reposé au sol, quoi qu'il soit arrivé. Le calcul ci-dessus fait retomber la
            // réception bien avant la fin du trajet, mais un chien laissé en l'air par un
            // arrondi resterait en l'air jusqu'à son prochain déplacement.
            var landing = transform.position;
            landing.y = ground;
            transform.position = landing;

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
