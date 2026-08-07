using System;
using System.Collections;
using UnityEngine;

namespace PensionRoyale.Interactions
{
    /// <summary>
    /// Une balle lancée, qui vole puis reste au sol. Ticket J1-11.
    ///
    /// Trajectoire calculée plutôt que physique : le reste du jeu n'utilise aucun
    /// Rigidbody, et les balles du pack Synty n'ont même pas de collider. Une parabole
    /// écrite à la main donne exactement le même rendu à l'écran, se règle sans toucher
    /// aux couches de collision, et surtout **atterrit toujours où on l'a prévu** — ce
    /// qui compte quand un chien doit aller la chercher dans une chambre de cinq mètres.
    ///
    /// Le rebond est amorti en deux fois. Un seul rebond fait crayon qui tombe, aucun fait
    /// caillou : deux suffisent à lire « c'est une balle » sans coûter une simulation.
    /// </summary>
    public class ThrownBall : MonoBehaviour
    {
        [SerializeField, Tooltip("Hauteur du sommet de l'arc, en mètres, pour un lancer " +
                                 "de force moyenne.")]
        private float arcHeight = 0.9f;

        [SerializeField, Tooltip("Durée de vol par mètre parcouru. Une balle qui traverse " +
                                 "la pièce doit mettre plus longtemps qu'une posée devant soi.")]
        private float secondsPerMetre = 0.22f;

        [SerializeField] private float groundHeight;

        /// <summary>Position de repos, une fois la balle immobile. Là où le chien va.</summary>
        public Vector3 RestPosition { get; private set; }

        /// <summary>Vrai tant que la balle vole : le chien attend qu'elle se pose.</summary>
        public bool InFlight { get; private set; }

        private Coroutine _flight;

        /// <summary>
        /// Lance la balle depuis sa position courante vers <paramref name="landing"/>.
        /// Le rappel part quand elle s'immobilise, pas quand elle touche le sol : un chien
        /// qui démarre sur une balle encore roulante la rate.
        /// </summary>
        public void Throw(Vector3 landing, Action onSettled = null)
        {
            landing.y = groundHeight;
            RestPosition = landing;
            InFlight = true;

            if (_flight != null)
            {
                StopCoroutine(_flight);
            }

            _flight = StartCoroutine(FlightRoutine(landing, onSettled));
        }

        private IEnumerator FlightRoutine(Vector3 landing, Action onSettled)
        {
            var start = transform.position;
            var distance = Vector3.Distance(start, landing);

            // Plancher sur la durée : un lancer très court, calculé au prorata, se
            // téléporterait en deux images et ne se lirait pas comme un lancer.
            var duration = Mathf.Max(0.25f, distance * secondsPerMetre);
            var height = arcHeight * Mathf.Clamp01(distance / 3f);

            yield return Arc(start, landing, height, duration);

            // Deux rebonds amortis, sur place : la balle a déjà parcouru sa distance.
            yield return Arc(landing, landing, height * 0.28f, duration * 0.34f);
            yield return Arc(landing, landing, height * 0.09f, duration * 0.2f);

            transform.position = landing;
            InFlight = false;
            _flight = null;
            onSettled?.Invoke();
        }

        private IEnumerator Arc(Vector3 from, Vector3 to, float height, float duration)
        {
            var elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.Clamp01(elapsed / duration);

                // 4t(1-t) vaut 0 aux deux bouts et 1 au milieu : c'est la parabole, sans
                // avoir à intégrer une gravité.
                var position = Vector3.Lerp(from, to, t);
                position.y += height * 4f * t * (1f - t);
                transform.position = position;

                // La rotation n'a aucun effet de jeu, mais une balle qui vole sans tourner
                // a l'air d'un objet traîné à l'écran.
                transform.Rotate(Vector3.right, 540f * Time.deltaTime, Space.Self);
                yield return null;
            }

            transform.position = to;
        }

        public void Configure(float ground)
        {
            groundHeight = ground;
        }

        /// <summary>
        /// Repose la balle au sol là où elle se trouve, après que le chien l'a lâchée.
        /// Sans ça elle reste à la hauteur de sa gueule et flotte en l'air.
        /// </summary>
        public void Settle()
        {
            var position = transform.position;
            position.y = groundHeight;
            transform.position = position;
            RestPosition = position;
            InFlight = false;
        }
    }
}
