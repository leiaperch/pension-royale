namespace PensionRoyale.Breeding
{
    /// <summary>
    /// Les noms de chiots. Même veine gourmande que le reste du jeu — Sorbet, Ravioli,
    /// Speculoos — parce qu'un chiot qui s'appelle « Chiot 3 » n'a pas de raison qu'on
    /// s'y attache, et que toute la boucle longue repose là-dessus.
    ///
    /// Tirés d'une graine, comme le reste de la portée : le chiot qu'on a vu naître doit
    /// porter le même nom au rechargement.
    /// </summary>
    public static class PuppyNames
    {
        private static readonly string[] Names =
        {
            "Praline", "Nougat", "Chouquette", "Marshmallow", "Cannelle", "Brioche",
            "Pistache", "Tiramisu", "Caramel", "Madeleine", "Croissant", "Panettone",
            "Mochi", "Amaretto", "Biscotte", "Pavlova", "Griotte", "Financier"
        };

        public static string Pick(int seed, int index)
        {
            // Le rang entre dans la graine : deux chiots d'une même portée ne peuvent pas
            // sortir le même nom, ce qui arriverait vite avec dix-huit entrées.
            var random = new System.Random(seed * 131 + index);
            return Names[random.Next(Names.Length)];
        }
    }
}
