using System;
using System.Collections.Generic;
using PensionRoyale.Dogs;
using UnityEngine;

namespace PensionRoyale.Arrivals
{
    /// <summary>
    /// Fabrique les chiens qui se présentent à l'accueil. Ticket J1-13.
    ///
    /// Les noms sont tous des noms de nourriture. C'est un parti pris : ça donne
    /// immédiatement le ton du jeu, et Lou a nommé son premier chien Ravioli.
    /// </summary>
    public static class CandidateFactory
    {
        private static readonly string[] Names =
        {
            "Ravioli", "Gaufre", "Brioche", "Praline", "Nougat", "Muffin", "Croissant",
            "Cannelle", "Noisette", "Réglisse", "Caramel", "Pistache", "Marshmallow",
            "Biscotte", "Chipolata", "Tiramisu", "Clafoutis", "Pancake", "Cookie",
            "Speculoos", "Meringue", "Sorbet", "Beignet", "Chouquette", "Berlingot"
        };

        public static string GetName(int seed) => Names[Mathf.Abs(seed) % Names.Length];
        public static int NameCount => Names.Length;

        /// <summary>
        /// Tire un candidat parmi les races débloquées au prestige donné. Renvoie null
        /// si aucune race n'est disponible, ce qui arrive avec un catalogue vide.
        /// </summary>
        public static ArrivalCandidate Create(IReadOnlyList<BreedDefinition> available,
            int seed, DateTime nowUtc)
        {
            if (available == null || available.Count == 0)
            {
                return null;
            }

            var random = new System.Random(seed);
            var breed = available[random.Next(available.Count)];

            // Les races rares restent rares même une fois débloquées : un second tirage
            // les renvoie sur une race commune la moitié du temps.
            if (breed.Rarity >= DogRarity.Rare && random.Next(2) == 0)
            {
                breed = available[random.Next(available.Count)];
            }

            var coats = Mathf.Max(1, breed.CoatVariants.Count);

            // Séjours courts au début, plus longs ensuite : deux, trois ou cinq jours.
            var days = new[] { 2f, 3f, 3f, 5f }[random.Next(4)];

            return new ArrivalCandidate(
                breed.BreedId,
                GetName(seed + random.Next(Names.Length)),
                seed * 7919 + random.Next(1000),
                random.Next(coats),
                days,
                nowUtc);
        }

        /// <summary>
        /// Transforme un candidat accepté en vrai pensionnaire. C'est le seul endroit où
        /// un chien passe de « il attend dehors » à « il est dans la pension ».
        /// </summary>
        public static DogInstance Accept(ArrivalCandidate candidate, BreedDefinition breed)
        {
            if (candidate == null || breed == null)
            {
                Debug.LogError("[Arrivals] Candidat ou race nul, acceptation impossible.");
                return null;
            }

            return new DogInstance(breed, candidate.DogName, candidate.CoatIndex, DogStatus.Guest);
        }
    }
}
