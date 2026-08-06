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
}
