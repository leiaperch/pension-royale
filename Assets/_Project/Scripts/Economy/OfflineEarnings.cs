using System;
using PensionRoyale.Stays;
using UnityEngine;

namespace PensionRoyale.Economy
{
    /// <summary>
    /// Détail du gain accumulé pendant que le jeu était fermé. Comme <see cref="StayPayment"/>,
    /// chaque terme est conservé séparément : l'écran de retour doit montrer d'où vient la
    /// somme, pas l'afficher toute faite.
    /// </summary>
    [Serializable]
    public struct OfflineEarningsResult
    {
        public int guestCount;
        public float coinsPerGuestPerHour;
        public double hoursApplied;
        public float prestigeMultiplier;
        public int total;

        public override string ToString()
        {
            return $"{guestCount} pensionnaire(s) × {coinsPerGuestPerHour:0.#}/h × " +
                   $"{hoursApplied:0.#} h × {prestigeMultiplier:0.00} = {total}";
        }
    }

    /// <summary>
    /// Calcule ce que la pension a rapporté pendant l'absence de la joueuse.
    ///
    /// Volontairement statique et sans dépendance à Unity au-delà de Mathf : comme
    /// <see cref="Dogs.NeedDecay"/>, c'est du calcul pur, testable sans lancer de scène.
    ///
    /// Le calcul se fait sur le **temps réel écoulé**, jamais sur le temps de jeu : c'est
    /// justement ce que mesure l'écart entre deux horodatages UTC, indépendamment de la
    /// vitesse à laquelle la partie tourne quand elle est ouverte.
    /// </summary>
    public static class OfflineEarningsCalculator
    {
        /// <summary>
        /// Pièces par pensionnaire et par heure d'absence. Décision de jeu, pas une mesure :
        /// un séjour actif rapporte 40 à 60 pièces par jour selon la race (voir
        /// <see cref="Dogs.BreedDefinition.BaseDailyFee"/>), soit 1,7 à 2,5 pièces par heure
        /// quand la joueuse s'occupe vraiment de ses chiens. Ce taux reste nettement en
        /// dessous, pour que jouer reste toujours plus payant qu'attendre.
        /// </summary>
        public const float CoinsPerGuestPerHour = 1f;

        /// <summary>
        /// Plafond d'absence pris en compte, en heures. Décision de jeu, pas une mesure :
        /// au-delà, revenir une fois par jour rapporterait autant que revenir plusieurs
        /// fois dans la journée, ce qui tuerait la boucle de retour — la joueuse n'aurait
        /// plus aucune raison de rouvrir le jeu avant le lendemain. Huit heures couvrent une
        /// nuit de sommeil ou une journée de travail, pas un abandon complet de la pension.
        /// </summary>
        public const float MaxHours = 8f;

        /// <summary>
        /// Calcule le gain hors ligne. Renvoie un total nul, jamais négatif, si la pension
        /// était vide ou si l'horloge a reculé (changement de fuseau, correction NTP,
        /// triche) — même garde que <see cref="Dogs.NeedDecay.Evaluate"/> face à une
        /// horloge qui recule.
        /// </summary>
        /// <param name="elapsed">Temps réel écoulé depuis la dernière session.</param>
        /// <param name="guestCount">Nombre de pensionnaires en séjour au moment du calcul.</param>
        /// <param name="prestige">
        /// Prestige courant de la pension : même multiplicateur que
        /// <see cref="StayPaymentCalculator.GetPrestigeMultiplier"/>, pour ne pas faire
        /// vivre une seconde formule de revenus à côté de celle des séjours.
        /// </param>
        public static OfflineEarningsResult Compute(TimeSpan elapsed, int guestCount, int prestige)
        {
            var multiplier = StayPaymentCalculator.GetPrestigeMultiplier(prestige);
            var safeGuestCount = Mathf.Max(0, guestCount);

            if (safeGuestCount <= 0 || elapsed.TotalHours <= 0d)
            {
                return new OfflineEarningsResult
                {
                    guestCount = safeGuestCount,
                    coinsPerGuestPerHour = CoinsPerGuestPerHour,
                    hoursApplied = 0d,
                    prestigeMultiplier = multiplier,
                    total = 0
                };
            }

            var applied = Math.Min(elapsed.TotalHours, MaxHours);
            var raw = safeGuestCount * CoinsPerGuestPerHour * applied * multiplier;

            return new OfflineEarningsResult
            {
                guestCount = safeGuestCount,
                coinsPerGuestPerHour = CoinsPerGuestPerHour,
                hoursApplied = applied,
                prestigeMultiplier = multiplier,
                // Arrondi en double puis converti, et non `Mathf.RoundToInt` : la durée
                // écoulée se compte en `TotalHours`, qui est un double, et tout le calcul
                // le reste. Le passer par un float pour l'arrondir ne gagne rien et ne
                // compile pas.
                total = (int)Math.Round(raw)
            };
        }
    }
}
