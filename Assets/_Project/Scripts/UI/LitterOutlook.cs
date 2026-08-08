using System.Collections.Generic;
using PensionRoyale.Breeding;
using PensionRoyale.Dogs;
using UnityEngine;

namespace PensionRoyale.UI
{
    /// <summary>
    /// Ce qu'on peut annoncer d'une portée **avant** de l'engager, et rien de plus.
    ///
    /// Calcul pur, sans MonoBehaviour : c'est ce qui permet de confronter les
    /// probabilités affichées à ce que <see cref="Breeding.PuppyFactory"/> produit
    /// vraiment sur des milliers de graines. Un affichage de chances qui ment ne se
    /// détecte pas à l'œil — il se détecte trois semaines plus tard, quand la joueuse a
    /// tenté dix portées pour une robe qui n'était pas dans le tirage.
    ///
    /// Tout ce qui suit est **compté sur le code de la fabrique**, jamais déduit de la
    /// génétique scolaire — et la première version de ce fichier a servi à ça : elle
    /// annonçait 50 % là où la fabrique tirait au sort le gène exprimé, ce qui ne faisait
    /// aucune dominance. La mesure a fait corriger la fabrique, pas l'affichage.
    ///
    /// La règle en vigueur : un gène tiré chez chaque parent, puis **le plus dominant des
    /// deux s'exprime**, l'ordre des robes de la race étant l'ordre de dominance. On ne la
    /// recopie pas ici, on appelle <see cref="PuppyFactory.DominantOf"/> — une règle
    /// écrite à deux endroits est une règle qui divergera.
    /// </summary>
    public static class LitterOutlook
    {
        /// <summary>
        /// Amplitude de la dérive de tempérament. Recopie de la constante privée
        /// <c>PuppyFactory.TemperamentDrift</c> : la fabrique ne l'expose pas, et
        /// <c>Scripts/Breeding/</c> ne m'est pas ouvert. À garder en phase — le contrôle
        /// en jeu mesure l'écart réel sur un millier de graines, c'est là que ça se verra.
        /// </summary>
        public const float TemperamentDrift = 0.15f;

        /// <summary>Une robe possible et sa probabilité, entre 0 et 1.</summary>
        public readonly struct CoatChance
        {
            public CoatChance(int coatIndex, float probability)
            {
                CoatIndex = coatIndex;
                Probability = probability;
            }

            /// <summary>Indice de robe **ramené dans la liste de la race du chiot**, comme
            /// le fait <see cref="BreedDefinition.GetCoat"/> à l'affichage.</summary>
            public int CoatIndex { get; }

            public float Probability { get; }
        }

        /// <summary>
        /// La mère d'un couple, c'est-à-dire la femelle. <c>PensionGame.StartLitter</c>
        /// remet l'ascendance d'aplomb de la même façon : l'ordre dans lequel la joueuse
        /// désigne les deux chiens ne doit rien décider.
        /// </summary>
        public static DogInstance MotherOf(DogInstance a, DogInstance b)
        {
            if (a == null || b == null || a.Sex == b.Sex)
            {
                return null;
            }

            return a.Sex == DogSex.Femelle ? a : b;
        }

        public static DogInstance FatherOf(DogInstance a, DogInstance b)
        {
            var mother = MotherOf(a, b);
            return mother == null ? null : mother == a ? b : a;
        }

        /// <summary>
        /// Les robes possibles du chiot et leurs probabilités, les plus probables d'abord.
        ///
        /// Compté sur <c>PuppyFactory.Create</c> : un gène tiré chez la mère (dominant ou
        /// récessif, à pile ou face), un chez le père, de même. Ce sont donc **les quatre
        /// couples** qui sont équiprobables, à 1/4 chacun — et non les quatre gènes. La
        /// robe visible de chaque couple est le plus dominant des deux, et plusieurs
        /// couples retombent en général sur la même robe : c'est exactement ce qui fait
        /// qu'une robe cachée derrière deux parents identiques ne ressort qu'une fois sur
        /// quatre.
        ///
        /// L'ordre des deux opérations n'est pas indifférent : la dominance se joue sur
        /// l'indice **brut**, et c'est seulement l'affichage qui le replie modulo la liste
        /// de robes. C'est ce que fait la fabrique, dans cet ordre, et un gène venu d'un
        /// père d'une autre race ne se comporte pas pareil si on l'inverse.
        ///
        /// <paramref name="coatCount"/> est le nombre de robes de la race **du chiot**,
        /// c'est-à-dire celle de la mère.
        /// </summary>
        public static List<CoatChance> Coats(DogInstance mother, DogInstance father, int coatCount)
        {
            var chances = new List<CoatChance>();

            if (mother == null || father == null || coatCount <= 0)
            {
                return chances;
            }

            var fromMother = new[] { mother.CoatDominant, mother.CoatRecessive };
            var fromFather = new[] { father.CoatDominant, father.CoatRecessive };

            var tally = new Dictionary<int, float>();

            foreach (var m in fromMother)
            {
                foreach (var f in fromFather)
                {
                    var visible = Mathf.Abs(PuppyFactory.DominantOf(m, f)) % coatCount;
                    tally.TryGetValue(visible, out var already);
                    tally[visible] = already + 0.25f;
                }
            }

            foreach (var entry in tally)
            {
                chances.Add(new CoatChance(entry.Key, entry.Value));
            }

            // La plus probable en tête : c'est celle qu'on aura, et les rares en dessous
            // sont justement celles qu'on vise. À probabilité égale, l'ordre des robes de
            // la race, pour que deux affichages successifs ne s'intervertissent pas.
            chances.Sort((x, y) => y.Probability != x.Probability
                ? y.Probability.CompareTo(x.Probability)
                : x.CoatIndex.CompareTo(y.CoatIndex));

            return chances;
        }

        /// <summary>
        /// Le tempérament attendu : la moyenne des parents, que la fabrique fait varier de
        /// ± <see cref="TemperamentDrift"/> sur chaque axe.
        /// </summary>
        public static Temperament Expected(Temperament mother, Temperament father) =>
            Temperament.Average(mother, father);

        /// <summary>
        /// L'intervalle d'un axe, borné à [0 ; 1] comme le fait <c>Mathf.Clamp01</c> dans
        /// la dérive de la fabrique.
        /// </summary>
        public static void Range(float average, out float low, out float high)
        {
            low = Mathf.Clamp01(average - TemperamentDrift);
            high = Mathf.Clamp01(average + TemperamentDrift);
        }
    }
}
