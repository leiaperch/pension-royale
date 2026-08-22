using System;
using PensionRoyale.Dogs;
using UnityEngine;

namespace PensionRoyale.Breeding
{
    /// <summary>
    /// Fabrique un chiot à partir de ses deux parents. GDD §4.6.
    ///
    /// Trois héritages, volontairement lisibles — le GDD insiste sur ce point, une
    /// génétique qu'on ne peut pas raconter ne donne envie de rien :
    ///
    /// - **Race** : même race × même race = la race. Races différentes = croisement, qui
    ///   prend pour l'instant la race de la mère faute de table de croisements ; le
    ///   bâtard unique du GDD viendra avec elle.
    /// - **Robe** : deux gènes par parent, un tiré de chacun. Le premier tiré s'exprime,
    ///   l'autre voyage. C'est ce qui fait qu'une robe peut sauter une génération et
    ///   ressortir chez un petit-enfant, et donc qu'on ait envie de plusieurs portées.
    /// - **Tempérament** : moyenne des parents plus une variation. `Temperament.Average`
    ///   attendait ça depuis le début, et <see cref="Inherit"/> est maintenant appelée par
    ///   <see cref="Create"/> : le chiot ne prend plus le tempérament de sa race.
    ///
    /// Tout est tiré d'une graine : la même portée, rechargée, redonne les mêmes chiots.
    /// Sans ça, fermer et rouvrir l'application relancerait les dés jusqu'à obtenir le
    /// chiot voulu, et toute la génétique ne vaudrait plus rien.
    /// </summary>
    public static class PuppyFactory
    {
        public const int MinLitter = 1;
        public const int MaxLitter = 5;

        /// <summary>Variation de tempérament autour de la moyenne des parents.</summary>
        private const float TemperamentDrift = 0.15f;

        /// <summary>Combien de chiots, pour une graine donnée.</summary>
        public static int LitterSize(int seed)
        {
            var random = new System.Random(seed);
            return MinLitter + random.Next(MaxLitter - MinLitter + 1);
        }

        /// <summary>
        /// Le chiot numéro <paramref name="index"/> d'une portée.
        ///
        /// La graine mélange celle de la portée et le rang du chiot : deux petits de la
        /// même portée ne sont pas jumeaux, mais chacun reste reproductible.
        /// </summary>
        /// <param name="birthUtc">
        /// Date de naissance, en UTC : point de départ du stade de croissance
        /// (<see cref="Dogs.DogGrowth"/>, GDD §4.6). À passer l'échéance réelle de la
        /// portée (<see cref="Litter.DueUtc"/>), pas l'instant où la partie rattrape
        /// l'absence, sinon un chiot livré après trois jours application fermée serait
        /// daté d'aujourd'hui et repartirait pour un plein cycle de croissance qu'il a
        /// déjà vécu hors écran. Omise (valeur par défaut, ticks à 0), le chiot se lit
        /// adulte comme n'importe quel chien sans naissance suivie.
        /// </param>
        public static DogInstance Create(DogInstance mother, DogInstance father,
            BreedDefinition breed, int litterSeed, int index, string name, DateTime birthUtc = default)
        {
            if (mother == null || father == null || breed == null)
            {
                throw new ArgumentNullException(nameof(breed));
            }

            var random = new System.Random(litterSeed * 397 + index);

            // Un gène tiré au hasard chez chaque parent.
            var fromMother = random.Next(2) == 0 ? mother.CoatDominant : mother.CoatRecessive;
            var fromFather = random.Next(2) == 0 ? father.CoatDominant : father.CoatRecessive;

            // Et c'est le plus dominant des deux qui s'exprime, **pas un tirage**.
            //
            // La première version tirait au sort lequel se voyait, ce qui ne faisait aucune
            // dominance : deux porteurs donnaient 50 % de la robe cachée. Mesuré sur 20 000
            // graines. Le GDD §4.6 demande l'inverse — dominant/récessif, pour que « je veux
            // un chiot noir » devienne un objectif sur plusieurs générations. Avec une vraie
            // dominance, deux porteurs donnent 25 %, et il faut effectivement s'y reprendre.
            var dominant = DominantOf(fromMother, fromFather);
            var recessive = dominant == fromMother ? fromFather : fromMother;

            var puppy = new DogInstance(breed, name, dominant, DogStatus.Resident);
            puppy.SetCoatGenes(dominant, recessive);
            puppy.SetBirthUtc(birthUtc);

            // Le constructeur vient de poser un tempérament dérivé de la race du chiot :
            // on le remplace par celui qu'il tient vraiment de ses parents. Le repli sur
            // `breed` pour un parent sans tempérament propre (sauvegarde antérieure au
            // champ) n'est qu'une approximation, comme l'est déjà le choix de la race de
            // la mère pour un croisement.
            var motherTemperament = mother.GetTemperament(breed);
            var fatherTemperament = father.GetTemperament(breed);
            puppy.SetTemperament(Inherit(motherTemperament, fatherTemperament, litterSeed, index));

            return puppy;
        }

        /// <summary>
        /// Lequel des deux gènes se voit.
        ///
        /// L'ordre des robes de la race **est** l'ordre de dominance : la première domine
        /// toutes les autres. C'est arbitraire mais lisible, et surtout ça se lit dans les
        /// données existantes sans ajouter un champ que personne ne saurait remplir. La
        /// conséquence de jeu est la bonne : les robes rares sont les dernières de la
        /// liste, donc les plus dures à faire ressortir.
        /// </summary>
        public static int DominantOf(int a, int b)
        {
            return a <= b ? a : b;
        }

        /// <summary>
        /// Le tempérament d'un chiot : la moyenne de ses parents, plus une dérive.
        ///
        /// Reste séparée de <see cref="Create"/> pour rester testable sans construire de
        /// chiens : le calcul ne dépend que de deux tempéraments et d'une graine, jamais
        /// d'un <see cref="DogInstance"/> ni d'une race.
        /// </summary>
        public static Temperament Inherit(Temperament mother, Temperament father,
            int litterSeed, int index)
        {
            var random = new System.Random(litterSeed * 691 + index);
            var average = Temperament.Average(mother, father);

            return new Temperament(
                Drift(average.energy, random),
                Drift(average.sociability, random),
                Drift(average.dominance, random));
        }

        private static float Drift(float value, System.Random random)
        {
            var offset = ((float)random.NextDouble() * 2f - 1f) * TemperamentDrift;
            return Mathf.Clamp01(value + offset);
        }
    }
}
