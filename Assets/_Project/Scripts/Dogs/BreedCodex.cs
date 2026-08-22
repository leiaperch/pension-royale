using System;
using System.Collections.Generic;
using UnityEngine;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Une robe rencontrée, et depuis quand. Ticket J3-08.
    /// </summary>
    [Serializable]
    public struct CodexSighting
    {
        public int coatIndex;
        public long firstSeenUtcTicks;
    }

    /// <summary>
    /// Ce qui a été rencontré pour une race donnée : les robes vues, jamais deux fois
    /// la même. Ticket J3-08.
    /// </summary>
    [Serializable]
    public class CodexEntry
    {
        [SerializeField] private string breedId;
        [SerializeField] private List<CodexSighting> sightings = new List<CodexSighting>();

        /// <summary>Constructeur sans argument requis par la désérialisation JSON.</summary>
        public CodexEntry() { }

        public CodexEntry(string breedId)
        {
            this.breedId = breedId;
        }

        public string BreedId => breedId;
        public IReadOnlyList<CodexSighting> Sightings => sightings;

        public bool HasCoat(int coatIndex)
        {
            for (var i = 0; i < sightings.Count; i++)
            {
                if (sightings[i].coatIndex == coatIndex)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Date de première rencontre d'une robe, ou null si elle n'a jamais été vue.</summary>
        public DateTime? FirstSeenUtc(int coatIndex)
        {
            for (var i = 0; i < sightings.Count; i++)
            {
                if (sightings[i].coatIndex == coatIndex)
                {
                    return new DateTime(sightings[i].firstSeenUtcTicks, DateTimeKind.Utc);
                }
            }

            return null;
        }

        /// <summary>
        /// Note la rencontre d'une robe. Renvoie false si elle était déjà connue : une
        /// robe ne compte qu'une fois, qu'elle vienne d'un accueil ou d'une naissance.
        /// </summary>
        public bool Register(int coatIndex, DateTime nowUtc)
        {
            if (HasCoat(coatIndex))
            {
                return false;
            }

            sightings.Add(new CodexSighting { coatIndex = coatIndex, firstSeenUtcTicks = nowUtc.Ticks });
            return true;
        }
    }

    /// <summary>
    /// Le carnet de collection : ce que la joueuse a déjà accueilli, par race et par
    /// robe. Ticket J3-08 (GDD §4.6bis, backlog point « Livrer un chiot ne referme
    /// jamais sa case du Dex »).
    ///
    /// Classe de données pure, comme <see cref="DogInstance"/> : rien ici ne dépend
    /// d'une scène, c'est ce qui la rend sérialisable telle quelle et testable sans
    /// MonoBehaviour. Une robe compte comme découverte dès qu'un chien qui la porte
    /// rejoint la pension, que ce soit à l'accueil, à la naissance d'une portée, ou
    /// comme premier résident de la joueuse — voir les points d'appel dans
    /// <see cref="PensionGame"/>, jamais ici : le carnet ne sait qu'enregistrer, pas
    /// quand le faire.
    /// </summary>
    [Serializable]
    public class BreedCodex
    {
        [SerializeField] private List<CodexEntry> entries = new List<CodexEntry>();

        [SerializeField, Tooltip("Vrai une fois la récompense de complétion totale déjà " +
                                 "remise. Empêche de la remettre une seconde fois si, par la " +
                                 "suite, une race dont on possédait déjà toutes les robes en " +
                                 "gagne une nouvelle dans une mise à jour du catalogue.")]
        private bool fullCompletionRewardGranted;

        public IReadOnlyList<CodexEntry> Entries => entries;
        public bool FullCompletionRewardGranted => fullCompletionRewardGranted;

        public void MarkFullCompletionRewardGranted()
        {
            fullCompletionRewardGranted = true;
        }

        public CodexEntry Find(string breedId)
        {
            if (string.IsNullOrEmpty(breedId))
            {
                return null;
            }

            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].BreedId == breedId)
                {
                    return entries[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Enregistre la rencontre d'une robe pour une race. Renvoie true seulement si
        /// c'est une découverte inédite : c'est ce signal, et lui seul, qui doit
        /// déclencher une notification ou une récompense de complétion.
        /// </summary>
        public bool RegisterSighting(string breedId, int coatIndex, DateTime nowUtc)
        {
            if (string.IsNullOrEmpty(breedId))
            {
                return false;
            }

            var entry = Find(breedId);

            if (entry == null)
            {
                entry = new CodexEntry(breedId);
                entries.Add(entry);
            }

            return entry.Register(coatIndex, nowUtc);
        }

        public bool IsDiscovered(string breedId, int coatIndex) => Find(breedId)?.HasCoat(coatIndex) ?? false;

        public int DiscoveredCount(string breedId) => Find(breedId)?.Sightings.Count ?? 0;
    }

    /// <summary>
    /// Combine le carnet avec le catalogue des races pour en tirer une progression
    /// affichable. Séparé de <see cref="BreedCodex"/> parce que le carnet ne connaît que
    /// ce qu'il a vu, jamais le total possible : celui-là vient de <see cref="BreedDatabase"/>,
    /// et les deux ne voyagent pas ensemble dans la sauvegarde.
    /// </summary>
    public readonly struct BreedCodexProgress
    {
        public readonly BreedDefinition Breed;
        public readonly int Discovered;
        public readonly int Total;

        public BreedCodexProgress(BreedDefinition breed, int discovered, int total)
        {
            Breed = breed;
            Discovered = discovered;
            Total = total;
        }

        /// <summary>
        /// Complète seulement si la race déclare au moins une robe : une race mal
        /// renseignée (0 robe) n'est jamais « complète » par défaut, ce serait une
        /// fausse victoire.
        /// </summary>
        public bool IsComplete => Total > 0 && Discovered >= Total;
    }

    public static class CodexProgressCalculator
    {
        /// <summary>
        /// Progression d'une race précise. Le compte découvert est plafonné au total
        /// courant : si un catalogue perd des robes d'une version à l'autre, un carnet
        /// qui en connaît davantage ne doit pas afficher plus que ce qui existe.
        /// </summary>
        public static BreedCodexProgress For(BreedDefinition breed, BreedCodex codex)
        {
            if (breed == null)
            {
                return new BreedCodexProgress(null, 0, 0);
            }

            var total = breed.CoatVariants.Count;
            var discovered = codex != null ? Mathf.Min(codex.DiscoveredCount(breed.BreedId), total) : 0;
            return new BreedCodexProgress(breed, discovered, total);
        }

        /// <summary>Progression de chaque race du catalogue, dans son ordre.</summary>
        public static List<BreedCodexProgress> AllOf(BreedDatabase database, BreedCodex codex)
        {
            var result = new List<BreedCodexProgress>();

            if (database == null)
            {
                return result;
            }

            for (var i = 0; i < database.All.Count; i++)
            {
                if (database.All[i] != null)
                {
                    result.Add(For(database.All[i], codex));
                }
            }

            return result;
        }

        /// <summary>
        /// Vrai seulement quand toutes les races du catalogue sont complètes, et qu'il y
        /// en a au moins une : un catalogue vide n'est pas un carnet complet.
        /// </summary>
        public static bool IsFullyComplete(BreedDatabase database, BreedCodex codex)
        {
            var all = AllOf(database, codex);

            if (all.Count == 0)
            {
                return false;
            }

            for (var i = 0; i < all.Count; i++)
            {
                if (!all[i].IsComplete)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
