namespace PensionRoyale.Interactions
{
    /// <summary>
    /// Ce qui traverse le changement de scène entre la pension et le bain.
    ///
    /// Le bain est une scène à part : il a sa caméra rapprochée, son éclairage et ses
    /// taches, et le faire cohabiter avec la vue d'ensemble reviendrait à écrire deux
    /// jeux dans une scène. Il faut donc passer le chien de l'une à l'autre.
    ///
    /// Un état statique plutôt qu'un objet persistant : c'est la seule chose qui survit à
    /// un chargement sans traîner un GameObject de scène en scène, et le contenu tient en
    /// quatre valeurs. La partie elle-même est sauvegardée avant le départ, donc rien
    /// d'important ne transite ici.
    /// </summary>
    public static class BathHandoff
    {
        public const string PensionScene = "Pension";
        public const string BathScene = "Bain";

        /// <summary>Chien envoyé au bain, nul si la scène du bain tourne toute seule.</summary>
        public static string DogId { get; private set; }

        public static string BreedId { get; private set; }
        public static string DogName { get; private set; }
        public static int CoatIndex { get; private set; }
        public static float StartCleanliness { get; private set; }

        /// <summary>Vrai entre la fin du bain et sa prise en compte par la pension.</summary>
        public static bool HasResult { get; private set; }

        public static float Result { get; private set; }

        public static bool IsPending => DogId != null;

        public static void Request(string dogId, string breedId, string dogName,
            int coatIndex, float startCleanliness)
        {
            DogId = dogId;
            BreedId = breedId;
            DogName = dogName;
            CoatIndex = coatIndex;
            StartCleanliness = startCleanliness;
            HasResult = false;
            Result = 0f;
        }

        /// <summary>
        /// Enregistre le résultat du bain. Appelé même si la joueuse ressort avant la fin :
        /// ce qu'elle a frotté lui reste acquis, c'est la règle du ticket J1-09.
        /// </summary>
        public static void Complete(float cleanliness)
        {
            HasResult = true;
            Result = cleanliness;
        }

        /// <summary>
        /// Vide la demande et rend le résultat. Renvoie faux s'il n'y a rien à prendre,
        /// ce qui arrive à chaque démarrage normal de la pension.
        /// </summary>
        public static bool Consume(out string dogId, out float cleanliness)
        {
            dogId = DogId;
            cleanliness = Result;
            var taken = HasResult && dogId != null;

            DogId = null;
            BreedId = null;
            DogName = null;
            HasResult = false;
            return taken;
        }
    }
}
