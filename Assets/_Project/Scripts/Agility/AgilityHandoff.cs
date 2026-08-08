namespace PensionRoyale.Agility
{
    /// <summary>
    /// Ce qui traverse le changement de scène entre la pension et le parcours.
    ///
    /// Même dispositif que le bain, et pour la même raison : le parcours a sa caméra qui
    /// suit, son cadrage large et son tempo, et le faire cohabiter avec la vue d'ensemble
    /// reviendrait à écrire deux jeux dans une scène. Un état statique suffit, la partie
    /// étant sauvegardée avant le départ.
    ///
    /// Ce qui revient du parcours n'est pas un score mais des **tickets** : le score est
    /// l'affaire du mini-jeu, la pension n'a besoin que de ce qu'il rapporte.
    /// </summary>
    public static class AgilityHandoff
    {
        public const string PensionScene = "Pension";
        public const string AgilityScene = "Agility";

        /// <summary>Chien envoyé au parcours, nul si la scène tourne toute seule.</summary>
        public static string DogId { get; private set; }

        public static string BreedId { get; private set; }
        public static string DogName { get; private set; }
        public static int CoatIndex { get; private set; }

        /// <summary>
        /// L'énergie du chien au départ, de 0 à 1. Elle décide de son allure : un chien
        /// vidé court moins vite, donc les fenêtres de tir lui laissent plus de temps. Un
        /// parcours est plus facile avec un chien fatigué, et c'est voulu — c'est la
        /// contrepartie d'un score plus faible, le barème étant en points par obstacle.
        /// </summary>
        public static float Energy { get; private set; } = 1f;

        /// <summary>Vrai entre la fin du parcours et sa prise en compte par la pension.</summary>
        public static bool HasResult { get; private set; }

        public static int Tickets { get; private set; }
        public static AgilityMedal Medal { get; private set; }
        public static int Score { get; private set; }

        public static bool IsPending => DogId != null;

        public static void Request(string dogId, string breedId, string dogName,
            int coatIndex, float energy)
        {
            DogId = dogId;
            BreedId = breedId;
            DogName = dogName;
            CoatIndex = coatIndex;
            Energy = energy;
            HasResult = false;
            Tickets = 0;
            Medal = AgilityMedal.Aucune;
            Score = 0;
        }

        /// <summary>
        /// Enregistre le résultat. Appelé même quand la joueuse quitte en cours de route :
        /// ce qui est franchi est acquis, comme au bain. Abandonner en tête de parcours ne
        /// donne rien, mais abandonner après trois obstacles réussis donne le bronze.
        /// </summary>
        public static void Complete(int score, AgilityMedal medal, int tickets)
        {
            HasResult = true;
            Score = score;
            Medal = medal;
            Tickets = tickets;
        }

        /// <summary>
        /// Vide la demande et rend ce qu'il y a à prendre. Renvoie faux à chaque démarrage
        /// normal de la pension, où personne n'est allé courir.
        /// </summary>
        public static bool Consume(out string dogId, out int tickets, out AgilityMedal medal)
        {
            dogId = DogId;
            tickets = Tickets;
            medal = Medal;

            var taken = HasResult && dogId != null;

            DogId = null;
            BreedId = null;
            DogName = null;
            HasResult = false;
            return taken;
        }
    }
}
