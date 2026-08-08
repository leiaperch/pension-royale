namespace PensionRoyale.Interactions
{
    /// <summary>
    /// Ce qui traverse le changement de scène entre la pension et la station d'élevage.
    /// Même dispositif que <see cref="BathHandoff"/>, et pour la même raison : l'élevage a
    /// sa pièce, son cadrage et ses règles, et le faire cohabiter avec la pension
    /// reviendrait à écrire deux jeux dans une scène.
    ///
    /// Une différence assumée avec le bain : le bain ne transporte que quatre valeurs,
    /// alors que la station a besoin de **toute la partie** — la liste des résidents, leur
    /// affinité, les portées en cours, et surtout <see cref="PensionGame.CanPair"/>, qui
    /// consulte au passage le tempérament de la race et le passé du chien. Recopier tout
    /// cela dans des champs plats reviendrait à réécrire les règles d'élevage une seconde
    /// fois, et à les voir diverger au premier changement. On passe donc la partie
    /// elle-même : c'est un objet C# ordinaire, il survit au chargement de scène.
    ///
    /// La station **ne l'écrit jamais**. Elle rapporte le couple choisi, et c'est la
    /// pension qui engage la portée puis sauvegarde — exactement comme le bain rapporte
    /// une propreté que la pension applique.
    /// </summary>
    public static class BreedingHandoff
    {
        public const string PensionScene = "Pension";
        public const string BreedingScene = "Elevage";

        /// <summary>La partie en cours, en lecture seule pour la station.</summary>
        public static PensionGame Game { get; private set; }

        public static bool IsPending => Game != null;

        /// <summary>Vrai entre le choix d'un couple et sa prise en compte par la pension.</summary>
        public static bool HasResult { get; private set; }

        public static string MotherId { get; private set; }
        public static string FatherId { get; private set; }

        public static void Request(PensionGame game)
        {
            Game = game;
            HasResult = false;
            MotherId = null;
            FatherId = null;
        }

        /// <summary>
        /// Enregistre le couple retenu. La portée n'est pas engagée ici : c'est la pension
        /// qui appellera <see cref="PensionGame.StartLitter"/> puis sauvegardera, sur son
        /// horloge et sur son fichier.
        /// </summary>
        public static void Engage(string motherId, string fatherId)
        {
            MotherId = motherId;
            FatherId = fatherId;
            HasResult = true;
        }

        /// <summary>
        /// Vide la demande et rend le couple. Renvoie faux s'il n'y a rien à prendre, ce
        /// qui est le cas à chaque démarrage normal de la pension.
        /// </summary>
        public static bool Consume(out string motherId, out string fatherId)
        {
            motherId = MotherId;
            fatherId = FatherId;
            var taken = HasResult && motherId != null && fatherId != null;

            Game = null;
            MotherId = null;
            FatherId = null;
            HasResult = false;
            return taken;
        }
    }
}
