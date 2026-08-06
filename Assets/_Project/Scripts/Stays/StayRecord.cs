using System;
using System.Collections.Generic;
using UnityEngine;

namespace PensionRoyale.Stays
{
    /// <summary>
    /// Le séjour d'un pensionnaire, du dépôt à la reprise. Ticket J1-15.
    ///
    /// Point important du ticket : la satisfaction est une **moyenne pondérée sur toute
    /// la durée**, pas l'état des jauges à l'instant du départ. Sinon il suffirait de
    /// tout remplir dans la dernière minute, et laisser un chien dépérir trois jours ne
    /// coûterait rien.
    ///
    /// On accumule donc, à chaque évaluation, la moyenne des besoins multipliée par le
    /// temps écoulé. La satisfaction est le quotient de cette somme par le temps total.
    /// </summary>
    [Serializable]
    public class StayRecord
    {
        [SerializeField] private string dogId;
        [SerializeField] private long startUtcTicks;
        [SerializeField] private float requestedDays = 3f;
        [SerializeField] private double weightedSum;
        [SerializeField] private double accumulatedHours;

        [SerializeField, Tooltip("Graine du background. Le texte n'est pas sauvegardé : " +
                                 "il se recompose à l'identique à partir d'elle.")]
        private int backgroundSeed;

        [SerializeField] private List<StayTask> tasks = new List<StayTask>();

        public StayRecord() { }

        public StayRecord(string dogId, DateTime startUtc, float requestedDays, int backgroundSeed = 0)
        {
            this.dogId = dogId;
            startUtcTicks = startUtc.Ticks;
            this.requestedDays = Mathf.Max(0.5f, requestedDays);
            this.backgroundSeed = backgroundSeed;
        }

        public int BackgroundSeed => backgroundSeed;
        public List<StayTask> Tasks => tasks;

        /// <summary>
        /// Le séjour peut se conclure : soit la durée est écoulée, soit toutes les tâches
        /// sont faites. C'est la formulation de Lou, « quand tu finis les trucs à faire
        /// ils partent », et elle prime sur le calendrier.
        /// </summary>
        public bool CanConclude(DateTime nowUtc) =>
            StayTaskGenerator.AllDone(tasks) || IsOver(nowUtc);

        public string DogId => dogId;
        public float RequestedDays => requestedDays;
        public DateTime StartUtc => new DateTime(startUtcTicks, DateTimeKind.Utc);
        public DateTime EndUtc => StartUtc.AddDays(requestedDays);
        public double AccumulatedHours => accumulatedHours;

        /// <summary>
        /// Satisfaction du séjour, entre 0 et 1. Avant toute accumulation, on renvoie 1
        /// plutôt que 0 : un séjour qui vient de commencer n'est pas un échec.
        /// </summary>
        public float Satisfaction =>
            accumulatedHours <= 0d ? 1f : Mathf.Clamp01((float)(weightedSum / accumulatedHours));

        /// <summary>Séjour parfait au sens du GDD §3.2, qui donne droit au bonus.</summary>
        public bool IsPerfect => Satisfaction >= 0.95f;

        public bool IsOver(DateTime nowUtc) => nowUtc >= EndUtc;

        public float GetProgress(DateTime nowUtc)
        {
            var total = (EndUtc - StartUtc).TotalHours;

            if (total <= 0d)
            {
                return 1f;
            }

            return Mathf.Clamp01((float)((nowUtc - StartUtc).TotalHours / total));
        }

        /// <summary>
        /// Enregistre une tranche de temps passée à un niveau de besoin donné.
        /// Appelée par le service des besoins à chaque évaluation.
        /// </summary>
        public void Accumulate(float averageNeed, double hours)
        {
            if (hours <= 0d)
            {
                return;
            }

            weightedSum += Mathf.Clamp01(averageNeed) * hours;
            accumulatedHours += hours;
        }
    }
}
