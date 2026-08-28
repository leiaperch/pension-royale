using System.Text;
using PensionRoyale.Agility;
using UnityEngine;

namespace PensionRoyale.Diagnostics
{
    /// <summary>
    /// Joue le parcours d'agility tout seul, et relève ce qu'il voit.
    ///
    /// Le parcours n'a jamais été joué : il faut ouvrir la fiche d'un chien, taper
    /// « Concours », puis taper au bon moment devant douze obstacles. Aucune capture
    /// automatique ne pouvait donc en montrer un seul franchissement, et tout ce qui s'y
    /// passe n'a été vérifié que par lecture du code — c'est précisément là que les
    /// défauts se sont accumulés.
    ///
    /// Le pilote tape à l'instant idéal, celui que les règles elles-mêmes désignent. Il ne
    /// juge pas le jeu : il le fait avancer assez loin pour qu'une capture montre un chien
    /// en l'air au-dessus d'une haie.
    /// </summary>
    public class AgilityAutopilot : MonoBehaviour
    {
        private AgilityController _course;
        private Dogs.DogView _dog;
        private readonly StringBuilder _log = new StringBuilder();
        private int _taps;

        /// <summary>Le plus haut que le chien soit monté depuis la dernière tape.</summary>
        private float _peak;
        private float _ground;
        private AgilityObstacleKind _lastKind;
        private bool _watching;
        private float _crossedAt;
        private float _obstacleAt;
        private float _closest;
        private string _clip = "";
        private float _clipTime;

        private void Update()
        {
            if (_course == null)
            {
                _course = FindFirstObjectByType<AgilityController>();
                return;
            }

            if (!_course.Running || _course.Run == null)
            {
                return;
            }

            if (_dog == null)
            {
                _dog = FindFirstObjectByType<Dogs.DogView>();
                return;
            }

            // La hauteur atteinte est la seule chose qui dise si le franchissement est
            // bon : une haie mesure 1,27 m, donc un chien qui la passe doit monter
            // au-dessus, et un cerceau se traverse à 87 cm, ni plus ni moins.
            if (_watching)
            {
                // Le **point le plus bas du corps**, et non la position du pivot.
                //
                // L'élévation du chien vient pour l'essentiel du clip, qui bouge les os
                // sans toucher au transform : mesurer le pivot donnait 36 cm sur une haie
                // qui en fait 123, et laissait croire qu'il la traversait. Ce qui compte
                // est de savoir si son ventre passe au-dessus de la barre.
                // Sur les **os**, et non sur les bornes du maillage.
                //
                // `SkinnedMeshRenderer.bounds` ne suit pas la pose : ce sont les bornes de
                // repos, simplement déplacées par le transform. La sonde donnait donc à peu
                // près la hauteur du pivot, quelle que soit l'animation — et faisait croire
                // que le chien traversait la haie alors que le clip le portait bien au-
                // dessus. Les os, eux, sont là où le chien est vraiment.
                var body = _dog.GetComponentInChildren<SkinnedMeshRenderer>();

                if (body != null && body.bones != null && body.bones.Length > 0)
                {
                    var here = Mathf.Abs(_course.Run.Distance - _obstacleAt);

                    if (here < _closest)
                    {
                        _closest = here;
                        var lowest = float.MaxValue;

                        foreach (var bone in body.bones)
                        {
                            if (bone != null)
                            {
                                lowest = Mathf.Min(lowest, bone.position.y);
                            }
                        }

                        _peak = lowest;

                        var animator = _dog.GetComponent<Animator>();

                        if (animator != null && animator.runtimeAnimatorController != null)
                        {
                            var clips = animator.GetCurrentAnimatorClipInfo(0);
                            _clip = clips.Length > 0 ? clips[0].clip.name : "(aucun)";
                            _clipTime = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                        }
                    }
                }

                if (_course.Run.Distance > _crossedAt + 3.5f)
                {
                    _watching = false;
                    _log.AppendLine($"      {_lastKind,-8} bas du corps {_peak:0.00} m, " +
                                    $"clip « {_clip} » à {_clipTime:0.00} tour(s)");
                }
            }

            var next = _course.Run.Next;

            if (next == null)
            {
                return;
            }

            // À l'instant idéal, celui que la règle désigne elle-même : l'impulsion se
            // prend à une distance donnée avant l'obstacle, et cette distance dépend du
            // type d'agrès. Taper au hasard ne prouverait rien.
            if (_course.Run.Distance < next.Value.IdealDistance)
            {
                return;
            }

            _course.Tap();
            _taps++;

            _lastKind = next.Value.Kind;
            _crossedAt = _course.Run.Distance;
            _obstacleAt = next.Value.Distance;
            _closest = float.MaxValue;
            _ground = 0f;
            _peak = 0f;
            _watching = true;

            _log.AppendLine($"  tape {_taps,2} sur {next.Value.Kind,-8} " +
                            $"à {_course.Run.Distance:0.0} m " +
                            $"(idéal {next.Value.IdealDistance:0.0} m), " +
                            $"chien à {_dog.transform.position.y:0.00} m");
        }

        /// <summary>Ce qui s'est passé pendant la course.</summary>
        public string Describe()
        {
            var report = new StringBuilder();
            report.AppendLine($"[Parcours] {_taps} obstacle(s) tapé(s).");
            report.Append(_log);

            if (_course != null && _course.Run != null)
            {
                report.AppendLine($"  distance {_course.Run.Distance:0.0} m, " +
                                  $"{_course.Run.Misses} raté(s), {_course.Run.Perfects} parfait(s), " +
                                  $"{_course.Run.Tickets} ticket(s)");
            }

            return report.ToString();
        }
    }
}
