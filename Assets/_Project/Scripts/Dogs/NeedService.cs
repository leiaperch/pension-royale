using System.Collections.Generic;
using PensionRoyale.Core;
using UnityEngine;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Fait vivre les besoins de tous les chiens présents. Ticket J1-06.
    ///
    /// N'évalue pas à chaque image : les besoins se comptent en heures, les rafraîchir
    /// soixante fois par seconde ne changerait rien à l'écran et coûterait du GC pour
    /// rien. Un passage toutes les deux secondes suffit largement.
    ///
    /// **Réservé au banc d'essai `BancChiens`, à ne jamais poser dans la pension.**
    /// La partie fait décroître les besoins par <c>PensionGame.Tick</c>, qui applique en
    /// plus les traits, le confort de la chambre et la règle du résident. Les deux
    /// écrivent <c>LastEvaluatedUtc</c> : le premier à passer consomme le temps écoulé et
    /// l'autre n'applique rien. Les faire cohabiter revient donc à tirer au sort, à chaque
    /// image, si le caractère du chien compte ou pas. Vérifié le 2026-08-07 : ce composant
    /// n'est présent que dans `BancChiens.unity`, et le pool de la pension ne le référence
    /// pas.
    /// </summary>
    public class NeedService : MonoBehaviour
    {
        [SerializeField] private NeedSettings settings;
        [SerializeField] private BreedDatabase breeds;

        [SerializeField, Tooltip("Intervalle entre deux évaluations, en secondes de jeu.")]
        private float tickInterval = 2f;

        private readonly List<DogView> _tracked = new List<DogView>();
        private IGameClock _clock = new SystemGameClock();
        private float _nextTick;

        public NeedSettings Settings => settings;

        /// <summary>Remplace l'horloge. Réservé aux tests et aux outils de débogage.</summary>
        public void SetClock(IGameClock clock)
        {
            _clock = clock ?? new SystemGameClock();
        }

        public void Track(DogView view)
        {
            if (view != null && !_tracked.Contains(view))
            {
                _tracked.Add(view);
                EvaluateOne(view, _clock.UtcNow);
            }
        }

        public void Untrack(DogView view)
        {
            _tracked.Remove(view);
        }

        private void Update()
        {
            if (Time.time < _nextTick)
            {
                return;
            }

            _nextTick = Time.time + tickInterval;
            EvaluateAll();
        }

        /// <summary>
        /// Au retour d'une mise en veille, on rattrape immédiatement plutôt que
        /// d'attendre le prochain tick : la joueuse doit voir l'état à jour dès qu'elle
        /// revient, pas deux secondes après.
        /// </summary>
        private void OnApplicationPause(bool paused)
        {
            if (!paused)
            {
                EvaluateAll();
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused)
            {
                EvaluateAll();
            }
        }

        public void EvaluateAll()
        {
            if (settings == null)
            {
                return;
            }

            var now = _clock.UtcNow;

            for (var i = _tracked.Count - 1; i >= 0; i--)
            {
                if (_tracked[i] == null)
                {
                    _tracked.RemoveAt(i);
                    continue;
                }

                EvaluateOne(_tracked[i], now);
            }
        }

        private void EvaluateOne(DogView view, System.DateTime now)
        {
            if (!view.IsBound || settings == null)
            {
                return;
            }

            var breed = view.Breed;

            // Une vue peut avoir été liée avant que sa race soit résolue depuis une
            // sauvegarde : on retombe alors sur le catalogue.
            if (breed == null && breeds != null)
            {
                breeds.TryGet(view.Instance.BreedId, out breed);
            }

            if (breed == null)
            {
                return;
            }

            NeedDecay.Evaluate(view.Instance, breed, settings, now);
        }
    }
}
