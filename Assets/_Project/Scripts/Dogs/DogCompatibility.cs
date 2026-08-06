using System.Collections.Generic;
using UnityEngine;

namespace PensionRoyale.Dogs
{
    public enum CompatibilityLevel
    {
        Chamaillerie,
        Indifference,
        Amis
    }

    /// <summary>
    /// Verdict sur une paire de chiens, avec de quoi l'expliquer à la joueuse.
    /// </summary>
    public struct CompatibilityResult
    {
        /// <summary>De -1 (ils vont se battre) à 1 (inséparables).</summary>
        public float score;

        public string reason;

        public CompatibilityLevel Level =>
            score <= -0.2f ? CompatibilityLevel.Chamaillerie :
            score >= 0.25f ? CompatibilityLevel.Amis : CompatibilityLevel.Indifference;

        public bool IsGood => Level == CompatibilityLevel.Amis;
        public bool IsBad => Level == CompatibilityLevel.Chamaillerie;
    }

    /// <summary>
    /// Est-ce que ces deux-là vont bien s'entendre ? Ticket J2-01.
    ///
    /// C'est la mécanique qui transforme le jeu : sans elle, s'occuper des chiens revient
    /// à taper sur des jauges. Avec elle, la vraie décision devient **qui va avec qui**,
    /// ce qui est un puzzle de placement qui se complexifie à mesure que la pension
    /// grandit (GDD §4.2).
    ///
    /// La relation est symétrique par construction : chaque règle est écrite sur la paire,
    /// jamais sur « le premier » et « le second ».
    /// </summary>
    public static class DogCompatibility
    {
        /// <summary>Description d'un chien réduite à ce qui compte pour l'entente.</summary>
        public struct Profile
        {
            public Temperament temperament;
            public DogSize size;
            public DogBackground background;

            public bool Has(TraitEffect effect) =>
                background != null && background.Has(effect);
        }

        public static CompatibilityResult Evaluate(Profile a, Profile b)
        {
            var score = 0f;
            string reason = null;

            // Certaines incompatibilités ne se compensent pas. Sans ce verrou, deux
            // meneurs sociables et de même énergie finissaient « indifférents » parce que
            // les bonus annulaient la pénalité : deux chiens qui vont se battre ne
            // deviennent pas fréquentables parce qu'ils courent à la même vitesse.
            var dealbreaker = false;

            // Deux meneurs dans la même pièce, ça finit mal. C'est la règle la plus
            // lisible : deux caractères forts s'affrontent.
            var dominance = Mathf.Min(a.temperament.dominance, b.temperament.dominance);

            if (dominance > 0.6f)
            {
                score -= (dominance - 0.6f) * 2.2f;
                reason = "Deux caractères qui veulent mener.";
                dealbreaker = true;
            }

            // Un chien peu sociable ne veut pas de compagnie, quelle qu'elle soit.
            var sociability = Mathf.Min(a.temperament.sociability, b.temperament.sociability);

            if (sociability < 0.35f)
            {
                score -= (0.35f - sociability) * 1.8f;
                reason ??= "L'un des deux préfère être tranquille.";
                dealbreaker = true;
            }
            else
            {
                score += (sociability - 0.35f) * 0.9f;
            }

            // Écart d'énergie : un pantouflard et une pile électrique s'agacent.
            var energyGap = Mathf.Abs(a.temperament.energy - b.temperament.energy);

            if (energyGap > 0.45f)
            {
                score -= (energyGap - 0.45f) * 1.2f;
                reason ??= "L'un veut courir, l'autre veut dormir.";
            }
            else
            {
                score += (0.45f - energyGap) * 0.4f;
            }

            // Un chien craintif à côté d'un beaucoup plus gros que lui.
            var sizeGap = Mathf.Abs((int)a.size - (int)b.size);

            if (sizeGap >= 2 && (IsTimid(a) || IsTimid(b)))
            {
                score -= 0.45f;
                reason ??= "Le plus craintif est impressionné par la taille de l'autre.";
            }

            // Deux chiens qui détestent la solitude se sauvent mutuellement : c'est la
            // paire que la joueuse doit apprendre à repérer.
            if (a.Has(TraitEffect.HatesSolitude) && b.Has(TraitEffect.HatesSolitude))
            {
                score += 0.5f;
                reason = "Aucun des deux ne supporte d'être seul : ils se tiennent compagnie.";
            }

            if (dealbreaker)
            {
                score = Mathf.Min(score, -0.25f);
            }

            score = Mathf.Clamp(score, -1f, 1f);

            if (reason == null)
            {
                reason = score >= 0.25f ? "Ils s'entendent bien." : "Ils s'ignorent poliment.";
            }

            return new CompatibilityResult { score = score, reason = reason };
        }

        private static bool IsTimid(Profile profile) =>
            profile.temperament.dominance < 0.35f || profile.Has(TraitEffect.RefusesFirstBath);

        /// <summary>
        /// Verdict sur un groupe, par exemple les quatre chiens de la zone de jeu.
        /// **La pire paire décide** : un seul mauvais duo suffit à gâcher la récréation,
        /// exactement comme dans la vraie vie.
        /// </summary>
        public static CompatibilityResult EvaluateGroup(IReadOnlyList<Profile> group)
        {
            if (group == null || group.Count < 2)
            {
                return new CompatibilityResult { score = 0f, reason = "Personne à confronter." };
            }

            var worst = new CompatibilityResult { score = 1f, reason = "Tout le monde s'entend." };

            for (var i = 0; i < group.Count; i++)
            {
                for (var j = i + 1; j < group.Count; j++)
                {
                    var pair = Evaluate(group[i], group[j]);

                    if (pair.score < worst.score)
                    {
                        worst = pair;
                    }
                }
            }

            return worst;
        }

        /// <summary>
        /// Meilleur compagnon pour un chien donné parmi des candidats. Alimente
        /// l'indicateur de compatibilité prévisionnelle du ticket J2-04 : sans lui, le
        /// système est illisible et sera perçu comme aléatoire.
        /// </summary>
        public static int FindBestCompanion(Profile dog, IReadOnlyList<Profile> candidates)
        {
            if (candidates == null || candidates.Count == 0)
            {
                return -1;
            }

            var bestIndex = -1;
            var bestScore = float.MinValue;

            for (var i = 0; i < candidates.Count; i++)
            {
                var score = Evaluate(dog, candidates[i]).score;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }
    }
}
