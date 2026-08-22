using UnityEngine;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Réglages de la croissance des chiots (GDD §4.6). Backlog point 4 : un chiot
    /// naissait adulte, il traverse maintenant trois stades avant de l'être pour de vrai.
    ///
    /// Les durées et les facteurs d'échelle ci-dessous sont des choix de jeu, pas des
    /// mesures : contrairement à <see cref="BreedDefinition.GetScale"/>, rien ici ne vient
    /// d'un relevé sur un modèle. Ils sont réglables ici plutôt qu'écrits en dur dans
    /// <see cref="DogGrowth"/>, exactement comme <see cref="NeedSettings"/> l'est déjà pour
    /// la dégradation des besoins.
    /// </summary>
    [CreateAssetMenu(
        fileName = "GrowthSettings",
        menuName = "Pension Royale/Réglages de croissance",
        order = 4)]
    public class GrowthSettings : ScriptableObject
    {
        [SerializeField, Tooltip(
            "Choix de jeu : durée du stade chiot, en heures réelles. Une portée met 12 à " +
            "24 h à naître (GDD §4.6) ; 24 h ici pour que le chiot le reste au moins un " +
            "jour complet après sa naissance, quelle que soit l'heure où la portée arrive.")]
        private float puppyDurationHours = 24f;

        [SerializeField, Tooltip(
            "Choix de jeu : durée du stade jeune, en heures réelles, après la fin du " +
            "stade chiot. Passé ce délai, le chien est adulte.")]
        private float youngDurationHours = 48f;

        [SerializeField, Range(0.1f, 1f), Tooltip(
            "Choix de jeu : facteur multiplié à BreedDefinition.GetScale() au stade chiot. " +
            "Sous 1 : un chiot doit se voir plus petit qu'un adulte de la même race.")]
        private float puppyScaleFactor = 0.45f;

        [SerializeField, Range(0.1f, 1f), Tooltip(
            "Choix de jeu : facteur multiplié à BreedDefinition.GetScale() au stade jeune.")]
        private float youngScaleFactor = 0.75f;

        /// <summary>Âge total, en heures, à partir duquel le chien passe jeune.</summary>
        public float YoungThresholdHours => Mathf.Max(0f, puppyDurationHours);

        /// <summary>Âge total, en heures, à partir duquel le chien est adulte.</summary>
        public float AdultThresholdHours => YoungThresholdHours + Mathf.Max(0f, youngDurationHours);

        /// <summary>Facteur à appliquer par-dessus BreedDefinition.GetScale() pour ce stade.</summary>
        public float GetScaleFactor(GrowthStage stage)
        {
            switch (stage)
            {
                case GrowthStage.Puppy: return puppyScaleFactor;
                case GrowthStage.Young: return youngScaleFactor;
                default:                return 1f;
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (puppyDurationHours < 0f)
            {
                puppyDurationHours = 0f;
            }

            if (youngDurationHours < 0f)
            {
                youngDurationHours = 0f;
            }
        }
#endif
    }
}
