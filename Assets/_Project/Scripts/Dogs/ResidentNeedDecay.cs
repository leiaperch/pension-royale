using System;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Réglages de décroissance des besoins d'un résident. Ticket J3-01, GDD §2.1.
    ///
    /// Un résident ne doit jamais culpabiliser : ses besoins descendent bien plus
    /// lentement que ceux d'un pensionnaire, et se posent haut. Pas de second calcul de
    /// dégradation pour autant : <see cref="NeedDecay.Evaluate"/> accepte déjà un
    /// multiplicateur par besoin pour la vitesse, et republier le plancher haut après
    /// coup suffit à couvrir le reste, y compris un rattrapage hors ligne d'un coup.
    /// </summary>
    public static class ResidentNeedDecay
    {
        /// <summary>Vitesse relative à un pensionnaire du même besoin, sur la même race.</summary>
        public const float RateMultiplier = 0.35f;

        /// <summary>
        /// Plancher haut d'un résident, nettement au-dessus du seuil d'alerte des
        /// pensionnaires (voir <see cref="NeedSettings.AlertThreshold"/>) : ses jauges ne
        /// passent donc jamais dans la zone qui déclencherait une icône d'alerte.
        ///
        /// NeedDecay.Evaluate applique le plancher des pensionnaires, bien plus bas : un
        /// rattrapage hors ligne d'un coup (NeedSettings.MaxCatchUpHours) peut donc
        /// pousser un besoin sous ce plancher-ci en une seule évaluation. Republier ce
        /// plancher juste après, avec <see cref="ApplyFloor"/>, corrige ça sans ajouter
        /// de second calcul de dégradation.
        /// </summary>
        public const float Floor = 0.6f;

        /// <summary>Multiplicateur à passer en extraMultiplier de NeedDecay.Evaluate.</summary>
        public static float GetMultiplier(NeedType need) => RateMultiplier;

        /// <summary>À appeler juste après NeedDecay.Evaluate pour un résident.</summary>
        public static void ApplyFloor(DogInstance dog)
        {
            if (dog == null)
            {
                return;
            }

            foreach (NeedType need in Enum.GetValues(typeof(NeedType)))
            {
                if (dog.GetNeed(need) < Floor)
                {
                    dog.SetNeed(need, Floor);
                }
            }
        }
    }
}
