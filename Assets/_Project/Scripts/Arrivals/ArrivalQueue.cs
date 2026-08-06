using System;
using System.Collections.Generic;
using UnityEngine;

namespace PensionRoyale.Arrivals
{
    /// <summary>
    /// Un chien qui attend à l'accueil. Ticket J1-13.
    ///
    /// On ne stocke pas le chien lui-même : tant qu'il n'est pas accepté, il n'existe
    /// pas. Une graine suffit à reconstruire son passé à l'identique (voir
    /// <c>BackgroundComposer</c>), ce qui garde la file très légère en sauvegarde.
    /// </summary>
    [Serializable]
    public class ArrivalCandidate
    {
        [SerializeField] private string candidateId;
        [SerializeField] private string breedId;
        [SerializeField] private string dogName;
        [SerializeField] private int backgroundSeed;
        [SerializeField] private int coatIndex;
        [SerializeField] private float requestedDays = 3f;
        [SerializeField] private long arrivedAtUtcTicks;

        public ArrivalCandidate() { }

        public ArrivalCandidate(string breedId, string dogName, int backgroundSeed,
            int coatIndex, float requestedDays, DateTime arrivedAtUtc)
        {
            candidateId = Guid.NewGuid().ToString("N");
            this.breedId = breedId;
            this.dogName = dogName;
            this.backgroundSeed = backgroundSeed;
            this.coatIndex = coatIndex;
            this.requestedDays = Mathf.Max(0.5f, requestedDays);
            arrivedAtUtcTicks = arrivedAtUtc.Ticks;
        }

        public string CandidateId => candidateId;
        public string BreedId => breedId;
        public string DogName => dogName;
        public int BackgroundSeed => backgroundSeed;
        public int CoatIndex => coatIndex;
        public float RequestedDays => requestedDays;
        public DateTime ArrivedAtUtc => new DateTime(arrivedAtUtcTicks, DateTimeKind.Utc);
    }

    /// <summary>
    /// La file d'attente de l'accueil. Ticket J1-13.
    ///
    /// Trois candidats au maximum, y compris après une longue absence : revenir au bout
    /// d'une semaine ne doit pas noyer la joueuse sous quarante chiens. C'est le pendant
    /// du plancher des besoins, même principe de conception.
    /// </summary>
    [Serializable]
    public class ArrivalQueue
    {
        public const int MaxCandidates = 3;

        [SerializeField] private List<ArrivalCandidate> candidates = new List<ArrivalCandidate>();
        [SerializeField] private long lastRefillUtcTicks;

        [SerializeField, Tooltip("Délai entre deux arrivées, en minutes de temps réel.")]
        private float refillMinutes = 12f;

        public IReadOnlyList<ArrivalCandidate> Candidates => candidates;
        public int Count => candidates.Count;
        public bool IsFull => candidates.Count >= MaxCandidates;
        public float RefillMinutes => refillMinutes;

        public DateTime LastRefillUtc
        {
            get => new DateTime(lastRefillUtcTicks, DateTimeKind.Utc);
            set => lastRefillUtcTicks = value.Ticks;
        }

        /// <summary>
        /// Complète la file en fonction du temps écoulé. Renvoie le nombre de candidats
        /// réellement ajoutés.
        ///
        /// La fabrique reçoit l'index d'arrivée ; elle peut renvoyer null si aucune race
        /// n'est disponible, auquel cas on s'arrête proprement.
        /// </summary>
        public int Refill(DateTime nowUtc, Func<int, ArrivalCandidate> factory)
        {
            if (factory == null)
            {
                return 0;
            }

            if (lastRefillUtcTicks == 0)
            {
                LastRefillUtc = nowUtc;
            }

            var elapsedMinutes = (nowUtc - LastRefillUtc).TotalMinutes;

            // Horloge reculée : on recale sans rien produire.
            if (elapsedMinutes < 0d)
            {
                LastRefillUtc = nowUtc;
                return 0;
            }

            var due = Mathf.FloorToInt((float)(elapsedMinutes / refillMinutes));

            if (due <= 0)
            {
                return 0;
            }

            var added = 0;

            for (var i = 0; i < due && !IsFull; i++)
            {
                var candidate = factory(candidates.Count);

                if (candidate == null)
                {
                    break;
                }

                candidates.Add(candidate);
                added++;
            }

            // On avance l'horloge de la file du temps réellement consommé, pas jusqu'à
            // maintenant : sinon une file pleine mangerait le crédit accumulé et il
            // faudrait tout réattendre après avoir accepté un chien.
            LastRefillUtc = IsFull
                ? nowUtc
                : LastRefillUtc.AddMinutes(due * refillMinutes);

            return added;
        }

        public ArrivalCandidate Find(string candidateId)
        {
            for (var i = 0; i < candidates.Count; i++)
            {
                if (candidates[i].CandidateId == candidateId)
                {
                    return candidates[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Retire un candidat, qu'il ait été accepté ou refusé. Le prochain arrivera au
        /// délai normal : refuser ne punit pas, ça fait juste attendre.
        /// </summary>
        public bool Remove(string candidateId)
        {
            for (var i = 0; i < candidates.Count; i++)
            {
                if (candidates[i].CandidateId == candidateId)
                {
                    candidates.RemoveAt(i);
                    return true;
                }
            }

            return false;
        }

        public void Clear() => candidates.Clear();
    }
}
