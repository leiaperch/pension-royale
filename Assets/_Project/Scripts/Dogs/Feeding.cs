using UnityEngine;

namespace PensionRoyale.Dogs
{
    /// <summary>Une nourriture posée dans la gamelle. Ticket J1-10.</summary>
    [CreateAssetMenu(
        fileName = "Food_",
        menuName = "Pension Royale/Nourriture",
        order = 7)]
    public class FoodDefinition : ScriptableObject
    {
        [SerializeField] private string foodId = "croquettes";
        [SerializeField] private string displayName = "Croquettes";
        [SerializeField] private GameObject prefab;

        [SerializeField, Range(0.2f, 1f), Tooltip("Part de la faim comblée par une portion.")]
        private float satiation = 0.5f;

        [SerializeField, Tooltip("Prix d'une portion. 0 = nourriture de base, toujours disponible.")]
        private int price;

        public string FoodId => foodId;
        public string DisplayName => displayName;
        public GameObject Prefab => prefab;
        public float Satiation => satiation;
        public int Price => price;
    }

    /// <summary>Ce qui s'est passé quand on a servi la gamelle.</summary>
    public struct FeedingOutcome
    {
        public bool refused;
        public float hungerGained;
        public float affinityDelta;
        public float satisfactionPenalty;
        public string message;
    }

    /// <summary>
    /// Sert la gamelle. Ticket J1-10.
    ///
    /// Une race peut avoir une nourriture préférée et une nourriture interdite. C'est ce
    /// qui donne une raison de lire le Dex avant de remplir une gamelle au hasard, et ça
    /// fait de la nourriture premium un vrai choix plutôt qu'un achat toujours gagnant.
    /// </summary>
    public static class Feeding
    {
        /// <summary>Affinité gagnée en servant la nourriture préférée d'un chien.</summary>
        public const float PreferredAffinity = 0.08f;

        /// <summary>Satisfaction perdue en servant une nourriture interdite.</summary>
        public const float ForbiddenPenalty = 0.15f;

        public static FeedingOutcome Serve(DogInstance dog, BreedDefinition breed, FoodDefinition food)
        {
            if (dog == null || breed == null || food == null)
            {
                Debug.LogError("[Feeding] Chien, race ou nourriture nul.");
                return new FeedingOutcome { refused = true, message = "Rien à servir." };
            }

            // Interdite : le chien y touche quand même, et le regrette. On ne bloque pas
            // le geste, sinon la joueuse ne comprendrait pas ce qu'elle a fait de mal.
            if (breed.ForbiddenFoodId == food.FoodId)
            {
                dog.AddNeed(NeedType.Hunger, food.Satiation * 0.4f);
                dog.AddAffinity(-PreferredAffinity);

                return new FeedingOutcome
                {
                    hungerGained = food.Satiation * 0.4f,
                    affinityDelta = -PreferredAffinity,
                    satisfactionPenalty = ForbiddenPenalty,
                    message = $"{dog.DisplayName} ne digère pas {food.DisplayName}."
                };
            }

            var preferred = breed.PreferredFoodId == food.FoodId;
            var gained = food.Satiation * (preferred ? 1.2f : 1f);

            dog.AddNeed(NeedType.Hunger, gained);

            if (preferred)
            {
                dog.AddAffinity(PreferredAffinity);
            }

            return new FeedingOutcome
            {
                hungerGained = gained,
                affinityDelta = preferred ? PreferredAffinity : 0f,
                message = preferred
                    ? $"{dog.DisplayName} adore {food.DisplayName} !"
                    : $"{dog.DisplayName} a mangé."
            };
        }
    }
}
