using System;
using UnityEngine;

namespace PensionRoyale.Breeding
{
    /// <summary>
    /// Une portée en cours. GDD §4.6 : un délai réel de 12 à 24 h, réductible.
    ///
    /// C'est une **date d'échéance** et non un compte à rebours. Un compteur qui ne tourne
    /// que pendant qu'on joue obligerait à laisser le téléphone allumé douze heures ; une
    /// échéance se compare simplement à l'horloge au retour, et c'est déjà comme ça que
    /// les besoins des chiens traversent une nuit.
    ///
    /// La graine est tirée à la conception et gardée : les chiots existent donc dès cet
    /// instant, même si on ne les voit qu'à la naissance. Sans elle, fermer et rouvrir
    /// l'application relancerait les dés jusqu'à obtenir la robe voulue.
    /// </summary>
    [Serializable]
    public class Litter
    {
        [SerializeField] private string motherId;
        [SerializeField] private string fatherId;
        [SerializeField] private long dueUtcTicks;
        [SerializeField] private int seed;

        public string MotherId => motherId;
        public string FatherId => fatherId;
        public int Seed => seed;

        public DateTime DueUtc => new DateTime(dueUtcTicks, DateTimeKind.Utc);

        /// <summary>Constructeur sans argument requis par la désérialisation JSON.</summary>
        public Litter() { }

        public Litter(string motherId, string fatherId, DateTime dueUtc, int seed)
        {
            this.motherId = motherId;
            this.fatherId = fatherId;
            dueUtcTicks = dueUtc.Ticks;
            this.seed = seed;
        }

        public bool IsReady(DateTime nowUtc) => nowUtc >= DueUtc;

        /// <summary>Ce qu'il reste à attendre, jamais négatif.</summary>
        public TimeSpan Remaining(DateTime nowUtc)
        {
            var left = DueUtc - nowUtc;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }

        public bool Involves(string dogId) => dogId == motherId || dogId == fatherId;

        /// <summary>
        /// Avance l'échéance, pour la réduction payante prévue au GDD §4.6. Ne peut que
        /// rapprocher : accepter un décalage négatif permettrait de rallonger une portée,
        /// ce qui n'a aucun sens et ouvrirait un bug de sauvegarde.
        /// </summary>
        public void Hasten(TimeSpan amount)
        {
            if (amount <= TimeSpan.Zero)
            {
                return;
            }

            dueUtcTicks -= amount.Ticks;
        }
    }
}
