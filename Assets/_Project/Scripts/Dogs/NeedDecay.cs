using System;
using UnityEngine;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Calcul de la dégradation des besoins. Ticket J1-06.
    ///
    /// Volontairement statique et sans dépendance à Unity au-delà de Mathf : c'est du
    /// calcul pur, donc testable sans lancer de scène.
    ///
    /// **Un seul chemin de code pour le jeu en cours et pour l'absence.** Chaque chien
    /// retient la date de sa dernière évaluation ; qu'il se soit écoulé deux secondes ou
    /// trois jours, on applique la même formule sur l'écart. Il n'y a pas de « mode hors
    /// ligne » à maintenir en parallèle, donc pas de risque que les deux divergent.
    /// </summary>
    public static class NeedDecay
    {
        /// <summary>
        /// Met les besoins à jour jusqu'à <paramref name="now"/>. Renvoie le nombre
        /// d'heures effectivement appliquées, utile pour l'écran de retour (J4-05).
        /// </summary>
        /// <param name="extraMultiplier">
        /// Facteur supplémentaire par besoin, par-dessus celui de la race : traits du
        /// background et confort de la chambre. Null = aucun.
        /// </param>
        public static double Evaluate(DogInstance dog, BreedDefinition breed, NeedSettings settings,
            DateTime now, Func<NeedType, float> extraMultiplier = null)
        {
            if (dog == null || breed == null || settings == null)
            {
                Debug.LogError("[NeedDecay] Argument nul, aucune dégradation appliquée.");
                return 0d;
            }

            var last = dog.LastEvaluatedUtc;

            // Premier passage, ou sauvegarde écrite avant l'ajout du champ.
            if (last.Ticks == 0)
            {
                dog.LastEvaluatedUtc = now;
                return 0d;
            }

            var elapsedHours = (now - last).TotalHours;

            // Horloge reculée : changement de fuseau, correction NTP, ou joueuse qui
            // triche. On ne rend pas les besoins, on se contente de recaler la date.
            if (elapsedHours <= 0d)
            {
                dog.LastEvaluatedUtc = now;
                return 0d;
            }

            var applied = Math.Min(elapsedHours, settings.MaxCatchUpHours);

            for (var i = 0; i < NeedTypeCount; i++)
            {
                var need = (NeedType)i;
                var rate = settings.GetBaseRate(need) * breed.GetDecayMultiplier(need);

                if (extraMultiplier != null)
                {
                    rate *= Mathf.Max(0f, extraMultiplier(need));
                }

                var value = dog.GetNeed(need) - (float)(rate * applied);

                dog.SetNeed(need, Mathf.Max(value, settings.Floor));
            }

            dog.LastEvaluatedUtc = now;
            return applied;
        }

        /// <summary>
        /// Le besoin le plus bas, et sa valeur. C'est ce qui décide de l'humeur affichée
        /// et de ce que le chien réclame en priorité.
        /// </summary>
        public static NeedType GetMostUrgent(DogInstance dog, out float value)
        {
            var worst = NeedType.Cleanliness;
            value = float.MaxValue;

            for (var i = 0; i < NeedTypeCount; i++)
            {
                var need = (NeedType)i;
                var current = dog.GetNeed(need);

                if (current < value)
                {
                    value = current;
                    worst = need;
                }
            }

            return worst;
        }

        private static readonly int NeedTypeCount = Enum.GetValues(typeof(NeedType)).Length;
    }
}
