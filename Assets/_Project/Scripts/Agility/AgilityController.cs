using System;
using System.Collections;
using System.Collections.Generic;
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

        [SerializeField, Tooltip("Hauteur du saut, en mètres.")]
        private float jumpHeight = 0.9f;

        private float _speed;
        private float _countdown;
        private float _jumpLeft;
        private float _jumpSpan;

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

            var placed = new List<AgilityObstacle>();

            foreach (var marker in obstacles)
            {
                if (marker == null)
                {
                    continue;
                }

                var distance = track.DistanceOf(marker.transform.position);
                marker.SetDistance(distance);
                placed.Add(new AgilityObstacle(marker.Kind, distance));
            }

            Run = new AgilityRun(placed, track.Length);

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

            // Un raté se voit : le chien bute, l'allure retombe, et l'animation suit.
            if (Run.Misses > before)
            {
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

            if (_jumpLeft > 0f)
            {
                _jumpLeft = Mathf.Max(0f, _jumpLeft - Time.deltaTime);

                // Une parabole, pas une montée linéaire : un saut à vitesse constante
                // ressemble à un ascenseur.
                var t = _jumpSpan > 0.0001f ? 1f - _jumpLeft / _jumpSpan : 1f;
                position.y += jumpHeight * 4f * t * (1f - t);
            }

            dog.transform.position = position;
            dog.transform.rotation = Quaternion.LookRotation(direction);

            // La cadence des pattes suit l'allure réelle, ralentissement compris : c'est
            // ce qui fait qu'un chien qui trébuche ne pédale pas à pleine vitesse.
            var stride = dog.GetStrideSpeed(true);
            dog.SetStrideRate(stride > 0.01f ? _speed * Run.SpeedMultiplier / stride : 1f);
        }

        private void Jump()
        {
            // La durée du saut se prend sur la distance de franchissement, pas sur une
            // constante : à allure lente, un saut de 0,4 s laisserait le chien retomber
            // avant la haie.
            _jumpSpan = Mathf.Clamp(2.2f / Mathf.Max(0.5f, _speed), 0.3f, 0.9f);
            _jumpLeft = _jumpSpan;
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
