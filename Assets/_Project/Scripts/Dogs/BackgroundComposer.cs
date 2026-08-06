using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace PensionRoyale.Dogs
{
    /// <summary>Résultat d'une composition : les traits retenus et le texte assemblé.</summary>
    public sealed class DogBackground
    {
        public DogBackground(IReadOnlyList<TraitData> traits, string text)
        {
            Traits = traits;
            Text = text;
        }

        public IReadOnlyList<TraitData> Traits { get; }
        public string Text { get; }

        public TraitEffect Effects
        {
            get
            {
                var all = TraitEffect.None;

                for (var i = 0; i < Traits.Count; i++)
                {
                    all |= Traits[i].Effects;
                }

                return all;
            }
        }

        public bool Has(TraitEffect effect) => (Effects & effect) != 0;

        /// <summary>
        /// Multiplicateur de dégradation cumulé des traits pour un besoin donné.
        /// Se multiplie à celui de la race, il ne le remplace pas.
        /// </summary>
        public float GetDecayMultiplier(NeedType need)
        {
            var result = 1f;

            for (var i = 0; i < Traits.Count; i++)
            {
                var modifiers = Traits[i].NeedModifiers;

                for (var j = 0; j < modifiers.Length; j++)
                {
                    if (modifiers[j].need == need)
                    {
                        result *= modifiers[j].decayMultiplier;
                    }
                }
            }

            return result;
        }
    }

    /// <summary>
    /// Compose le passé d'un pensionnaire. Ticket J1-08.
    ///
    /// Le texte n'est pas de la décoration : chaque fragment vient d'un trait qui porte
    /// de vrais effets de jeu. C'est ce lien qui fait qu'on lit les fiches au lieu de
    /// taper au hasard sur les jauges (GDD §3.2).
    ///
    /// Tirage déterministe à partir d'une graine : un chien garde le même background
    /// d'une session à l'autre sans qu'on ait besoin de sérialiser son texte.
    /// </summary>
    public static class BackgroundComposer
    {
        public const int MinTraits = 2;
        public const int MaxTraits = 3;

        public static DogBackground Compose(IReadOnlyList<TraitData> pool, int seed, string dogName)
        {
            var chosen = new List<TraitData>(MaxTraits);

            if (pool == null || pool.Count == 0)
            {
                Debug.LogWarning("[Background] Table de traits vide.");
                return new DogBackground(chosen, string.Empty);
            }

            var random = new System.Random(seed);
            var wanted = MinTraits + random.Next(MaxTraits - MinTraits + 1);

            // Tirage pondéré sans remise, en écartant tout trait incompatible avec ceux
            // déjà retenus. On borne les tentatives : avec une table très contrainte, il
            // peut ne rester aucun candidat valide.
            var candidates = new List<TraitData>(pool);

            while (chosen.Count < wanted && candidates.Count > 0)
            {
                var pick = PickWeighted(candidates, random);

                if (pick == null)
                {
                    break;
                }

                candidates.Remove(pick);

                if (IsCompatible(pick, chosen))
                {
                    chosen.Add(pick);
                }
            }

            return new DogBackground(chosen, ComposeText(chosen, dogName));
        }

        private static bool IsCompatible(TraitData candidate, List<TraitData> chosen)
        {
            for (var i = 0; i < chosen.Count; i++)
            {
                if (candidate.ConflictsWithTrait(chosen[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private static TraitData PickWeighted(List<TraitData> candidates, System.Random random)
        {
            var total = 0f;

            for (var i = 0; i < candidates.Count; i++)
            {
                total += Mathf.Max(0.01f, candidates[i].Weight);
            }

            var roll = (float)random.NextDouble() * total;

            for (var i = 0; i < candidates.Count; i++)
            {
                roll -= Mathf.Max(0.01f, candidates[i].Weight);

                if (roll <= 0f)
                {
                    return candidates[i];
                }
            }

            return candidates.Count > 0 ? candidates[candidates.Count - 1] : null;
        }

        /// <summary>
        /// Assemble les fragments en phrases. Les fragments sont écrits sans majuscule ni
        /// point : c'est ici qu'on les met en forme, pour que les auteurs de traits n'aient
        /// pas à s'en soucier.
        /// </summary>
        private static string ComposeText(List<TraitData> traits, string dogName)
        {
            if (traits.Count == 0)
            {
                return string.Empty;
            }

            var builder = new StringBuilder();

            for (var i = 0; i < traits.Count; i++)
            {
                var fragment = traits[i].Fragment;

                if (string.IsNullOrWhiteSpace(fragment))
                {
                    continue;
                }

                fragment = fragment.Trim();

                // Le nom du chien remplace le premier « il » du premier fragment : ça
                // évite « Il sursaute… » sans qu'on sache de qui on parle.
                if (builder.Length == 0 && !string.IsNullOrEmpty(dogName))
                {
                    if (fragment.StartsWith("il ", StringComparison.OrdinalIgnoreCase))
                    {
                        fragment = dogName + fragment.Substring(2);
                    }
                    else
                    {
                        fragment = char.ToUpperInvariant(fragment[0]) + fragment.Substring(1);
                    }
                }
                else
                {
                    builder.Append(' ');
                    fragment = char.ToUpperInvariant(fragment[0]) + fragment.Substring(1);
                }

                builder.Append(fragment);
                builder.Append('.');
            }

            return builder.ToString();
        }
    }
}
