using System;
using PensionRoyale.Dogs;
using UnityEngine;

namespace PensionRoyale.Stays
{
    /// <summary>
    /// Détail du paiement d'un séjour. Chaque terme est conservé séparément parce que
    /// l'écran de départ doit **montrer la formule**, pas un nombre sorti de nulle part
    /// (critère du ticket J1-15).
    /// </summary>
    [Serializable]
    public struct StayPayment
    {
        public int baseFee;
        public float days;
        public float satisfaction;
        public float prestigeMultiplier;
        public int perfectBonus;
        public int total;

        public bool IsPerfect => perfectBonus > 0;

        public override string ToString()
        {
            return $"{baseFee} × {days:0.#} j × {satisfaction:P0} × {prestigeMultiplier:0.00}" +
                   (perfectBonus > 0 ? $" + {perfectBonus} (séjour parfait)" : string.Empty) +
                   $" = {total}";
        }
    }

    /// <summary>Calcul du paiement de fin de séjour. Ticket J1-15.</summary>
    public static class StayPaymentCalculator
    {
        /// <summary>Un séjour parfait rapporte un quart de plus.</summary>
        public const float PerfectBonusRate = 0.25f;

        /// <summary>
        /// Un séjour raté rapporte quand même quelque chose. À zéro, échouer une fois
        /// bloquerait la joueuse sans argent et sans moyen d'en gagner.
        /// </summary>
        public const float MinimumSatisfactionPaid = 0.25f;

        public static float GetPrestigeMultiplier(int prestige)
        {
            // Linéaire et douce : +8 % par palier. Les revenus suivent le prestige, mais
            // ce sont les prix des chambres qui montent vite (GDD §5).
            return 1f + Mathf.Max(0, prestige) * 0.08f;
        }

        public static StayPayment Compute(BreedDefinition breed, StayRecord stay, int prestige)
        {
            if (breed == null || stay == null)
            {
                Debug.LogError("[StayPayment] Race ou séjour nul, paiement à zéro.");
                return default;
            }

            var satisfaction = Mathf.Max(stay.Satisfaction, MinimumSatisfactionPaid);
            var multiplier = GetPrestigeMultiplier(prestige);

            var raw = breed.BaseDailyFee * stay.RequestedDays * satisfaction * multiplier;
            var bonus = stay.IsPerfect ? Mathf.RoundToInt(raw * PerfectBonusRate) : 0;

            return new StayPayment
            {
                baseFee = breed.BaseDailyFee,
                days = stay.RequestedDays,
                satisfaction = stay.Satisfaction,
                prestigeMultiplier = multiplier,
                perfectBonus = bonus,
                total = Mathf.RoundToInt(raw) + bonus
            };
        }
    }
}
