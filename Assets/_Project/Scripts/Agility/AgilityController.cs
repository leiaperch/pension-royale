using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PensionRoyale.Dogs;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PensionRoyale.Agility
{
    /// <summary>
    /// Fait courir le chien sur le tracé, et transmet les tapes aux règles.
    ///
    /// Le partage des rôles tient en une phrase : <see cref="AgilityRun"/> décide, ce
    /// composant montre. Il ne juge rien, ne compte rien, et n'a aucune constante de
    /// barème — tout ça se teste hors du jeu, et devait donc en sortir.
    ///
    /// Il ne déplace pas le chien avec <c>DogAgent</c> non plus : sur un parcours, le
    /// chien ne va pas « vers un point en évitant les meubles », il suit un tracé. Lui
    /// donner un agent d'évitement ici le ferait contourner les haies qu'on veut lui
    /// faire sauter.
    /// </summary>
    public class AgilityController : MonoBehaviour
    {
        [SerializeField] private AgilityTrack track;
        [SerializeField] private DogView dog;

        [SerializeField, Tooltip("Obstacles posés sur le tracé, dans n'importe quel ordre.")]
        private AgilityObstacleMarker[] obstacles;

        [SerializeField, Tooltip("Allure d'un chien en pleine forme, en mètres par seconde. " +
                                 "À 4 m/s la fenêtre parfaite vaut 125 ms de part et d'autre.")]
        private float runSpeed = 4f;

        [SerializeField, Tooltip("Part de l'allure que garde un chien épuisé. Un chien " +
                                 "fatigué court moins vite, donc son parcours est plus facile.")]
        private float tiredSpeed = 0.7f;

        [SerializeField, Tooltip("Temps mort avant le départ, pour que la joueuse voie la " +
                                 "ligne et le premier obstacle avant que ça commence.")]
        private float countdownSeconds = 2.5f;

        // Les hauteurs de franchissement ne sont plus un réglage unique.
        //
        // Le parcours soulevait le chien sur une parabole de 90 cm, la même pour les cinq
        // agrès, **sans jouer le moindre clip de saut** : il traversait en courant, pattes
        // au sol, pendant qu'un code le portait. C'est exactement ce qui a été corrigé au
        // jardin, et le parcours avait son propre code, écrit avant.
        //
        // Les valeurs viennent du même relevé, sur les mêmes prefabs : voir
        // CrossHeightProbe et PensionSceneBuilder.SampleHoleCentre.
        // Relevé sur le parcours joué par le pilote automatique : à 1,52 les **pattes** du
        // chien passaient à 1,08 m pour une barre à 1,23, donc dedans. La hauteur visée
        // s'applique au pivot, alors que ce qui doit passer est le point le plus bas du
        // corps, et l'écart entre les deux dépend de la pose du clip à cet instant. Réglé
        // par mesure : 1,80 met les pattes à une bonne dizaine de centimètres au-dessus.
        private const float HaieHeight = 1.80f;
        private const float CerceauHeight = 0.87f; // centre du trou, ouverture 1,08 m
        private const float RampeTop = 0.94f;      // sommet du plan incliné
        private const float BasculeTop = 0.78f;    // plateau uni de la table

        [SerializeField, Tooltip("Vitesse de déport latéral. À 3,5 m/s le chien traverse " +
                                 "les 1,8 m d'une porte de slalom à l'autre en un demi-" +
                                 "seconde, soit le temps qui les sépare à pleine allure.")]
        private float lateralSpeed = 3.5f;

        [SerializeField, Tooltip("De combien le chien passe à côté du piquet. Le piquet " +
                                 "est à 55 cm du tracé, il faut donc passer de l'autre côté.")]
        private float weaveOffset = 0.85f;

        [SerializeField, Tooltip("De combien il s'écarte pour contourner ce qu'il refuse. " +
                                 "Une haie fait 1,2 m de large : en deçà il la traverserait.")]
        private float refusalOffset = 1.7f;

        [SerializeField, Tooltip("Distance avant un piquet à laquelle il commence à se déporter.")]
        private float weaveLead = 2.4f;

        private float _speed;
        private float _countdown;
        private AgilityObstacleKind _crossKind;
        private float _crossAt = float.NegativeInfinity;
        private bool _crossing;
        private bool _crossSmall;
        private bool _airborne;
        private bool _crossHopping;
        private bool _crossClipPlayed;
        private float _crossLastHeight;

        /// <summary>
        /// Demi-longueur de la portion sautée, en mètres.
        ///
        /// Elle valait 0,90 m, ce qui à quatre mètres par seconde fait 0,45 s en l'air
        /// alors que la phase aérienne du clip en dure 0,90 : le chien retombait au sol
        /// pendant que son animation le montrait encore en vol. C'est ce décalage qui
        /// faisait « le saut n'est pas bon », et il se règle en accordant la cadence du
        /// clip à la longueur parcourue plutôt qu'en espérant qu'elles coïncident.
        /// </summary>
        private const float AirHalfSpan = 1.6f;

        /// <summary>Les marqueurs rangés comme les règles les rangent : par distance.</summary>
        private AgilityObstacleMarker[] _ordered;

        /// <summary>Déport latéral courant, en mètres. Positif à droite du tracé.</summary>
        private float _lateral;

        /// <summary>Le marqueur refusé, et de quel côté on le contourne.</summary>
        private AgilityObstacleMarker _refused;
        private float _refusalSide;

        /// <summary>Vrai entre le départ et la ligne d'arrivée.</summary>
        public bool Running { get; private set; }

        public AgilityRun Run { get; private set; }

        /// <summary>Levé à chaque tape jugée, pour l'affichage.</summary>
        public event Action<AgilityJudgement> Judged;

        /// <summary>Levé une fois la ligne franchie.</summary>
        public event Action Finished;

        /// <summary>Levé chaque seconde du décompte, puis à zéro pour le départ.</summary>
        public event Action<int> Counting;

        /// <summary>
        /// Prépare la course. L'énergie du chien décide de son allure : c'est la seule
        /// difficulté variable du parcours, et elle a le bon sens — un chien reposé va
        /// vite, donc les fenêtres passent plus court.
        /// </summary>
        public void Begin(float energy)
        {
            if (track == null || !track.IsUsable)
            {
                Debug.LogError($"[{name}] Pas de tracé utilisable.", this);
                return;
            }

            _speed = Mathf.Lerp(runSpeed * tiredSpeed, runSpeed, Mathf.Clamp01(energy));

            foreach (var marker in obstacles)
            {
                if (marker != null)
                {
                    marker.SetDistance(track.DistanceOf(marker.transform.position));
                }
            }

            // Rangés par distance, comme les règles les rangent elles-mêmes. C'est ce qui
            // permet ensuite de retrouver le marqueur d'un obstacle par son index : sans
            // cet ordre commun, le chien slalomerait autour du mauvais piquet.
            _ordered = obstacles
                .Where(m => m != null)
                .OrderBy(m => m.Distance)
                .ToArray();

            var placed = _ordered
                .Select(m => new AgilityObstacle(m.Kind, m.Distance))
                .ToList();

            Run = new AgilityRun(placed, track.Length);

            _lateral = 0f;
            _refused = null;

            // Posé au départ avant le décompte : sans ça, le chien reste là où le
            // constructeur de scène l'a laissé pendant les deux secondes d'attente.
            Place();

            _countdown = countdownSeconds;
            Running = true;
            StartCoroutine(Countdown());
        }

        /// <summary>Arrête tout et rend ce qui a été fait. Le bouton « Abandonner ».</summary>
        public void Abort()
        {
            Running = false;
            StopAllCoroutines();
        }

        /// <summary>La joueuse tape. Appelé par l'écran comme par le clavier.</summary>
        public void Tap()
        {
            if (!Running || Run == null || _countdown > 0f)
            {
                return;
            }

            var judgement = Run.Tap();

            if (judgement == null)
            {
                return;
            }

            // Le saut est purement visuel : les règles ne connaissent que la distance, et
            // faire dépendre le franchissement d'une hauteur réelle rendrait le jeu
            // sensible à la taille du chien.
            if (judgement != AgilityJudgement.Rate)
            {
                Jump();
            }

            Judged?.Invoke(judgement.Value);
        }

        private void Update()
        {
            if (!Running || Run == null)
            {
                return;
            }

            if (_countdown > 0f)
            {
                return;
            }

            ReadTap();

            var before = Run.Misses;
            Run.Advance(Time.deltaTime, _speed);

            // Un refus se voit : le chien freine, s'écarte, et passe à côté.
            if (Run.Misses > before)
            {
                BeginRefusal();
                Judged?.Invoke(AgilityJudgement.Rate);
            }

            Place();

            if (Run.Finished)
            {
                Running = false;
                dog.SetStrideRate(1f);
                dog.PlayIdle();
                Finished?.Invoke();
            }
        }

        /// <summary>
        /// Pose le chien sur le tracé, à sa distance, tourné dans le sens de la marche.
        /// Le saut s'ajoute par-dessus, en hauteur seulement.
        /// </summary>
        private void Place()
        {
            track.Sample(Run.Distance, out var position, out var direction);

            // Le déport latéral, qui fait à la fois le slalom et le contournement. Il se
            // rejoint à vitesse bornée plutôt que d'un coup : un chien qui se téléporte
            // d'un côté à l'autre du tracé ne slalome pas, il clignote.
            var side = Vector3.Cross(Vector3.up, direction).normalized;
            var before = _lateral;

            _lateral = Mathf.MoveTowards(_lateral, WantedLateral(), lateralSpeed * Time.deltaTime);
            position += side * _lateral;

            // Et il regarde où il va. Un chien qui se déporte en gardant le cap du tracé
            // se déplace en crabe : c'est le geste qui trahit le plus sûrement un
            // personnage déplacé par du code plutôt que par ses pattes. La composante
            // latérale de son déplacement réel suffit à l'orienter.
            var drift = Time.deltaTime > 0.0001f ? (_lateral - before) / Time.deltaTime : 0f;
            direction = (direction * Mathf.Max(0.5f, _speed * Run.SpeedMultiplier)
                         + side * drift).normalized;

            if (_crossing)
            {
                var along = Run.Distance - _crossAt;
                var wanted = CrossProfile(_crossKind, along);

                if (_airborne)
                {
                    // L'instant du clip se **calcule** depuis la position, il ne s'accumule
                    // pas : c'est la seule façon que la phase aérienne du clip couvre
                    // exactement la portion sautée, quelle que soit l'allure du chien.
                    var air = _crossSmall ? DogView.HopAir : DogView.JumpAir;
                    var takeOff = _crossSmall ? DogView.HopTakeoff : DogView.JumpTakeoff;

                    var t = Mathf.Clamp01((along + AirHalfSpan) / (AirHalfSpan * 2f));
                    var clipTime = takeOff + t * air;

                    var lift = _crossSmall
                        ? dog.HopLiftAt(clipTime)
                        : dog.JumpLiftAt(clipTime);

                    position.y += Mathf.Max(0f, wanted - lift);

                    // Et la cadence de lecture suit la même règle : le clip doit parcourir
                    // sa phase aérienne pendant que le chien parcourt la portion sautée.
                    var pace = Mathf.Max(1f, _speed * Run.SpeedMultiplier);
                    dog.SetStrideRate(air * pace / (AirHalfSpan * 2f));
                }
                else
                {
                    position.y += wanted;

                    // Sur une rampe ou une table, l'animation suit la pente : le chien
                    // bondit sur les bords francs et trotte sur le plat. C'est la vitesse
                    // verticale qui départage, comme au jardin.
                    var rise = Time.deltaTime > 0.0001f
                        ? (wanted - _crossLastHeight) / Time.deltaTime
                        : 0f;

                    _crossLastHeight = wanted;

                    var wantsHop = Mathf.Abs(rise) > 0.7f;

                    if (wantsHop != _crossHopping)
                    {
                        _crossHopping = wantsHop;

                        if (_crossHopping)
                        {
                            dog.PlayHop();
                        }
                        else
                        {
                            dog.PlayRun();
                        }
                    }
                }

                // Fini une fois l'agrès dépassé et le chien revenu au sol.
                if (along > AirHalfSpan && wanted <= 0.001f)
                {
                    _crossing = false;
                    _crossHopping = false;
                    dog.PlayRun();
                }
            }

            dog.transform.position = position;
            dog.transform.rotation = Quaternion.LookRotation(direction);

            // La cadence des pattes suit l'allure réelle, ralentissement compris : c'est
            // ce qui fait qu'un chien qui trébuche ne pédale pas à pleine vitesse.
            // Pas pendant un franchissement : le clip de saut a sa propre durée, et la
            // caler sur l'allure au sol le jouerait au ralenti ou en accéléré.
            if (!_crossing)
            {
                var stride = dog.GetStrideSpeed(true);
                dog.SetStrideRate(stride > 0.01f ? _speed * Run.SpeedMultiplier / stride : 1f);
            }
        }

        /// <summary>
        /// De combien le chien doit être écarté du tracé, en ce point précis.
        ///
        /// Deux raisons de s'écarter, et une seule mécanique pour les deux : slalomer entre
        /// les piquets, et contourner ce qu'on vient de refuser. Le contournement l'emporte
        /// — un chien qui refuse au milieu du slalom doit d'abord passer à côté du piquet
        /// avant de reprendre le zigzag.
        /// </summary>
        private float WantedLateral()
        {
            if (_refused != null)
            {
                // On tient l'écart jusqu'à un mètre et demi après l'obstacle : rentrer
                // trop tôt ferait raser le montant, ce qui se lit comme une traversée.
                if (Run.Distance < _refused.Distance + 1.5f)
                {
                    return _refusalSide * refusalOffset;
                }

                _refused = null;
            }

            var next = Run.NextIndex < _ordered.Length ? _ordered[Run.NextIndex] : null;

            if (next == null || next.Kind != AgilityObstacleKind.Slalom ||
                Run.Distance < next.Distance - weaveLead)
            {
                return 0f;
            }

            // De l'autre côté du piquet, forcément : c'est la définition d'un slalom.
            return next.LateralOffset >= 0f ? -weaveOffset : weaveOffset;
        }

        /// <summary>
        /// Engage le contournement de l'obstacle qu'on vient de refuser.
        ///
        /// Le côté n'est pas tiré au hasard : on passe à l'opposé de l'obstacle quand il
        /// est décalé, et sinon du côté vers lequel le chien penche déjà. Traverser tout le
        /// tracé pour contourner par la gauche un obstacle qu'on longeait par la droite
        /// donnerait une embardée que rien ne justifie.
        /// </summary>
        private void BeginRefusal()
        {
            var index = Run.NextIndex - 1;

            if (index < 0 || index >= _ordered.Length)
            {
                return;
            }

            _refused = _ordered[index];

            if (Mathf.Abs(_refused.LateralOffset) > 0.01f)
            {
                _refusalSide = _refused.LateralOffset > 0f ? -1f : 1f;
            }
            else
            {
                _refusalSide = _lateral >= 0f ? 1f : -1f;
            }
        }

        /// <summary>
        /// Engage le franchissement de l'agrès qu'on vient de valider.
        ///
        /// Piloté par la **distance** le long du tracé et non par un compte à rebours :
        /// c'est la position de l'agrès qui dit où le chien doit être en l'air, et un
        /// chien ralenti par une faute doit rester en l'air plus longtemps, pas retomber
        /// avant l'obstacle. Même raisonnement que les fenêtres de tir, qui sont en mètres.
        /// </summary>
        private void Jump()
        {
            var index = Run.NextIndex - 1;

            if (index < 0 || index >= _ordered.Length)
            {
                return;
            }

            _crossKind = _ordered[index].Kind;
            _crossAt = _ordered[index].Distance;
            _crossing = _crossKind != AgilityObstacleKind.Slalom;
            _airborne = _crossKind == AgilityObstacleKind.Haie ||
                        _crossKind == AgilityObstacleKind.Cerceau;
            _crossSmall = _crossKind != AgilityObstacleKind.Haie;
            _crossHopping = false;
            _crossClipPlayed = false;
            _crossLastHeight = 0f;

            // La rampe et la table ne se sautent pas : on y monte et on les parcourt.
            // C'est ce qui les distingue d'une haie, et le parcours les traitait comme
            // tout le reste — un bond par-dessus, pattes repliées, sans jamais poser une
            // patte dessus.
            if (!_crossing || !_airborne)
            {
                return;
            }

            // Le clip se choisit sur la hauteur à franchir : le grand saut soulève de
            // 1,30 m à lui seul, ce qui convient à une haie et survole un cerceau dont le
            // trou est à 87 cm.
            if (_crossSmall)
            {
                dog.PlayHop();
            }
            else
            {
                dog.PlayJump();
            }

            _crossClipPlayed = true;
        }

        /// <summary>
        /// Le dessus de l'agrès à cette distance-là de son centre, en mètres.
        ///
        /// Une haie et un cerceau se franchissent en l'air, sur une parabole ; une rampe
        /// se gravit et se redescend ; une table se monte, se traverse à plat et se quitte
        /// de l'autre côté. Les quatre profils tiennent ici, seul endroit où la forme d'un
        /// agrès est décrite.
        /// </summary>
        public static float CrossProfile(AgilityObstacleKind kind, float along)
        {
            switch (kind)
            {
                case AgilityObstacleKind.Haie:
                case AgilityObstacleKind.Cerceau:
                {
                    if (Mathf.Abs(along) > AirHalfSpan)
                    {
                        return 0f;
                    }

                    var t = (along + AirHalfSpan) / (AirHalfSpan * 2f);
                    var peak = kind == AgilityObstacleKind.Haie ? HaieHeight : CerceauHeight;

                    return peak * 4f * t * (1f - t);
                }

                case AgilityObstacleKind.Rampe:
                    return Plateau(along, RampeTop, 0.5f, 1.5f);

                case AgilityObstacleKind.Bascule:
                    return Plateau(along, BasculeTop, 0.6f, 1.1f);

                default:
                    return 0f;
            }
        }

        /// <summary>
        /// Un plateau plat entre deux pentes adoucies : plat jusqu'à
        /// <paramref name="flat"/> de part et d'autre du centre, puis descente jusqu'à
        /// <paramref name="foot"/>.
        /// </summary>
        private static float Plateau(float along, float top, float flat, float foot)
        {
            var d = Mathf.Abs(along);

            if (d >= foot)
            {
                return 0f;
            }

            return d <= flat
                ? top
                : top * Mathf.SmoothStep(1f, 0f, (d - flat) / (foot - flat));
        }

        private void ReadTap()
        {
            var touch = Touchscreen.current;

            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
            {
                Tap();
                return;
            }

            var mouse = Mouse.current;

            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                Tap();
                return;
            }

            var keyboard = Keyboard.current;

            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
            {
                Tap();
            }
        }

        private IEnumerator Countdown()
        {
            dog.PlayIdle();

            while (_countdown > 0f)
            {
                Counting?.Invoke(Mathf.CeilToInt(_countdown));
                yield return null;
                _countdown -= Time.deltaTime;
            }

            _countdown = 0f;
            Counting?.Invoke(0);
            dog.PlayRun();
        }
    }
}
