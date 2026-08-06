using UnityEngine;

namespace PensionRoyale.Dogs
{
    public enum MoodLevel
    {
        Anxieux,
        Neutre,
        Ravi
    }

    /// <summary>
    /// Humeur d'un chien, réduite à une seule valeur. Ticket J1-01d.
    ///
    /// Le pack Synty anime séparément les oreilles, la queue et la tête. Pour que les
    /// trois racontent la même chose, elles doivent être pilotées par **une seule**
    /// grandeur : trois réglages indépendants finissent toujours par se contredire, et
    /// on obtient un chien aux oreilles joyeuses et à la queue rentrée.
    /// </summary>
    public struct DogMood
    {
        /// <summary>De -1 (accablé) à 1 (ravi). 0 = neutre.</summary>
        public float value;

        public MoodLevel Level =>
            value <= -0.25f ? MoodLevel.Anxieux :
            value >= 0.3f ? MoodLevel.Ravi : MoodLevel.Neutre;

        /// <summary>Oreilles : 0 = plaquées en arrière, 1 = dressées.</summary>
        public float Ears => Mathf.InverseLerp(-1f, 1f, value);

        /// <summary>Queue : 0 = rentrée, 0,5 = neutre, 1 = haute et qui bat.</summary>
        public float Tail => Mathf.InverseLerp(-1f, 1f, value);

        /// <summary>Tête : négatif = baissée, positif = relevée.</summary>
        public float Head => Mathf.Clamp(value, -1f, 1f);

        /// <summary>Vitesse du battement de queue, nulle en dessous de l'humeur neutre.</summary>
        public float WagSpeed => value <= 0f ? 0f : Mathf.Lerp(0f, 3f, value);

        /// <summary>
        /// Calcule l'humeur à partir de l'état du chien.
        ///
        /// Le besoin **le plus bas** pèse plus lourd que la moyenne : un chien nourri,
        /// brossé et propre mais qui n'a pas joué depuis six heures n'est pas « aux
        /// trois quarts content », il est malheureux. C'est aussi ce qui rend l'humeur
        /// utile à lire : elle pointe le problème.
        /// </summary>
        public static DogMood Compute(DogInstance dog)
        {
            if (dog == null)
            {
                return new DogMood { value = 0f };
            }

            var average = dog.GetAverageNeed();
            NeedDecay.GetMostUrgent(dog, out var worst);

            var blended = Mathf.Lerp(average, worst, 0.6f);

            // L'affinité remonte l'humeur : un chien attaché à la pension supporte mieux
            // un besoin en retard qu'un chien arrivé le matin même.
            var comforted = blended + dog.Affinity * 0.15f;

            return new DogMood { value = Mathf.Clamp(comforted * 2f - 1f, -1f, 1f) };
        }
    }
}
