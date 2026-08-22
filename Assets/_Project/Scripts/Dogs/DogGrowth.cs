using System;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Déduit le stade de croissance d'un chien à partir de son âge réel. Backlog point 4,
    /// GDD §4.6 : un chiot naissait adulte.
    ///
    /// Volontairement statique et sans dépendance à Unity au-delà de <see cref="DogInstance"/>
    /// et <see cref="GrowthSettings"/>, sur le modèle de <see cref="NeedDecay"/> : le stade
    /// ne vit jamais sur le chien lui-même, seule sa date de naissance y est écrite, pour
    /// n'avoir qu'une seule source de vérité. Ce calcul compare cette date au même temps
    /// réel que <see cref="NeedDecay.Evaluate"/> (voir <c>PensionRoyale.Core.IGameClock</c>) :
    /// aucune seconde horloge n'est introduite.
    /// </summary>
    public static class DogGrowth
    {
        /// <summary>
        /// Stade actuel du chien. Un chien sans date de naissance connue (acheté à la
        /// file d'attente, ou sauvegarde antérieure à ce champ) est traité comme adulte :
        /// c'est le repli déjà en vigueur pour tout champ manquant dans ce projet, voir
        /// <see cref="DogInstance.BirthUtc"/>.
        /// </summary>
        public static GrowthStage GetStage(DogInstance dog, GrowthSettings settings, DateTime now)
        {
            if (dog == null || settings == null || dog.BirthUtc == null)
            {
                return GrowthStage.Adult;
            }

            // Horloge reculée (fuseau, correction NTP) : on ne fait pas rajeunir un chien,
            // on se contente de ne pas le vieillir. Même choix que NeedDecay.Evaluate.
            var ageHours = Math.Max(0d, (now - dog.BirthUtc.Value).TotalHours);

            if (ageHours < settings.YoungThresholdHours)
            {
                return GrowthStage.Puppy;
            }

            if (ageHours < settings.AdultThresholdHours)
            {
                return GrowthStage.Young;
            }

            return GrowthStage.Adult;
        }

        /// <summary>
        /// Facteur à appliquer par-dessus <see cref="BreedDefinition.GetScale"/> pour
        /// obtenir l'échelle affichée. Vaut 1 (aucun effet) sans réglages.
        /// </summary>
        public static float GetScaleFactor(DogInstance dog, GrowthSettings settings, DateTime now)
        {
            return settings != null ? settings.GetScaleFactor(GetStage(dog, settings, now)) : 1f;
        }

        /// <summary>Libellé affiché sur la fiche du chien.</summary>
        public static string Describe(GrowthStage stage)
        {
            switch (stage)
            {
                case GrowthStage.Puppy: return "Chiot";
                case GrowthStage.Young: return "Jeune";
                default:                return "Adulte";
            }
        }
    }
}
