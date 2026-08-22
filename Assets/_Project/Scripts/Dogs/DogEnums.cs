namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Gabarit du chien. Détermine les chambres qui peuvent l'accueillir (GDD §4.4)
    /// et l'échelle appliquée au modèle partagé.
    /// </summary>
    public enum DogSize
    {
        Small,
        Medium,
        Large
    }

    /// <summary>
    /// Rareté d'une race. Conditionne le palier de prestige à partir duquel elle
    /// apparaît dans la file d'attente (GDD §3.3).
    /// </summary>
    public enum DogRarity
    {
        Common,
        Uncommon,
        Rare,
        Exotic
    }

    /// <summary>
    /// Les deux catégories de chiens du GDD §2. Un pensionnaire est transitoire et
    /// rapporte des pièces ; un résident est permanent et sert la collection et
    /// l'élevage. Un pensionnaire très attaché peut devenir résident.
    /// </summary>
    public enum DogStatus
    {
        Guest,
        Resident
    }

    /// <summary>
    /// Sexe d'un chien. Il ne sert qu'à l'accouplement (GDD §4.6), et n'a aucun autre
    /// effet de jeu : ni sur les besoins, ni sur le prix, ni sur le caractère.
    /// </summary>
    public enum DogSex
    {
        Femelle,
        Male
    }

    /// <summary>
    /// Besoins gérés au jalon 1. Sortie et Social arrivent au jalon 2, voir GDD §4.1.
    /// L'ordre de cette énumération est aussi l'ordre d'affichage des jauges : il ne
    /// doit jamais changer, sinon la joueuse perd son repère visuel.
    /// </summary>
    public enum NeedType
    {
        Cleanliness,
        Hunger,
        Play,
        Grooming
    }

    /// <summary>
    /// Stade de croissance d'un chiot (GDD §4.6). Toujours déduit de l'âge réel du chien,
    /// jamais stocké à part sur <see cref="DogInstance"/> : voir <see cref="DogGrowth"/>.
    /// Un chien sans date de naissance connue (achat, sauvegarde antérieure au champ) se
    /// lit adulte.
    /// </summary>
    public enum GrowthStage
    {
        Puppy,
        Young,
        Adult
    }
}
