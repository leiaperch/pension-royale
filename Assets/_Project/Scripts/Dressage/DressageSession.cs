using System;
using System.Collections.Generic;
using PensionRoyale.Dogs;

namespace PensionRoyale.Dressage
{
    /// <summary>Un ordre de la séquence de dressage. Voir GDD §4.3.</summary>
    public enum DressageCommand
    {
        Assis,
        Couche,
        PasBouge
    }

    /// <summary>Ce que vaut une réponse au tour.</summary>
    public enum DressageJudgement
    {
        Correct,
        Faute
    }

    /// <summary>
    /// Le mini-jeu de dressage, en règles pures. GDD §4.3 : une séquence d'ordres à
    /// reproduire, sur quelques tours, de plus en plus longue.
    ///
    /// Même parti pris que <see cref="Agility.AgilityRun"/> — cité en toutes lettres dans
    /// le backlog comme le modèle à suivre — : aucun MonoBehaviour ici, ce qui permet de
    /// vérifier l'allongement de la séquence, la tolérance et l'effet du tempérament sans
    /// jouer une seule fois à l'écran.
    ///
    /// Contrairement au parcours, il n'y a pas de fenêtre de tir en mètres : le dressage ne
    /// teste pas le rythme du doigt, déjà couvert par l'agility, il teste la mémoire. Une
    /// tape est juste ou fausse, un point c'est tout — la classe n'a donc aucune notion du
    /// temps qui passe.
    /// </summary>
    public class DressageSession
    {
        /// <summary>
        /// Longueur de la séquence au premier tour. Choix de jeu, pas une mesure : assez
        /// courte pour qu'un premier essai se gagne du premier coup, ce qui vend la
        /// mécanique avant de la corser.
        /// </summary>
        public const int StartLength = 2;

        /// <summary>
        /// Un ordre de plus à chaque tour réussi. Choix de jeu : une progression plus
        /// rapide rendrait les derniers tours illisibles d'un coup, plus lente les ferait
        /// traîner.
        /// </summary>
        public const int LengthPerRound = 1;

        /// <summary>
        /// Pièces gagnées par tour réussi, multipliées par le numéro du tour : le dernier
        /// tour d'une séance rapporte plus que le premier. Choix de jeu, aligné sur ce que
        /// rapporte déjà un jeu de balle réussi (voir <c>PensionRunner.RewardPlay</c>)
        /// plutôt que sur un calcul.
        /// </summary>
        public const int CoinsPerRound = 6;

        /// <summary>
        /// Bonus versé quand la séance entière est réussie, en plus des tours. Choix de
        /// jeu : la séance doit avoir une fin qui se sent, comme la médaille du parcours.
        /// </summary>
        public const int CompletionBonus = 20;

        private static readonly DressageCommand[] AllCommands =
        {
            DressageCommand.Assis, DressageCommand.Couche, DressageCommand.PasBouge
        };

        private readonly List<DressageCommand> _sequence = new();
        private readonly Random _random;

        /// <param name="temperament">Tempérament propre du chien (voir
        /// <see cref="DogInstance.GetTemperament"/>), pas celui de sa race : deux chiens de
        /// la même race ne doivent pas s'entraîner pareil.</param>
        /// <param name="startingRound">
        /// Plus haut tour déjà réussi par ce chien (<see cref="DogInstance"/>). Une séance
        /// reprend là où la précédente s'est arrêtée : c'est ce qui rend le dressage d'un
        /// résident cumulatif d'une visite à l'autre, comme le demande le GDD. Un
        /// pensionnaire qui repart n'a plus d'instance du tout, donc plus rien à reprendre —
        /// la remise à zéro promise ne demande aucun code ici.
        /// </param>
        /// <param name="random">Injecté pour les tests ; sans lui, un tirage réel.</param>
        public DressageSession(Temperament temperament, int startingRound = 0, Random random = null)
        {
            _random = random ?? new Random();
            Temperament = temperament;

            // Un chien obéissant retient plus longtemps, un chien vif se trompe plus : deux
            // axes du tempérament suffisent à donner un caractère au dressage sans ajouter
            // un système de plus. Choix de jeu, documenté comme tel — il n'y a rien à
            // mesurer sur un mini-jeu qui n'existait pas avant ce ticket.
            //
            // L'énergie pèse le double de la dominance : un chien qui ne tient pas en place
            // a plus de mal à apprendre une position immobile qu'un chien qui discute juste
            // l'autorité de la joueuse.
            var obedience = 1f - Math.Min(1f, temperament.energy * 0.65f + temperament.dominance * 0.35f);

            // De 0 (chien très vif ou très dominant) à 2 (chien calme et accommodant).
            MistakeTolerance = obedience >= 0.66f ? 2 : obedience >= 0.33f ? 1 : 0;

            // De 4 à 8 tours : même un chien difficile termine une séance courte, aucun
            // n'est bloqué à vie sous un plafond inatteignable.
            MaxRounds = 4 + (int)Math.Round(obedience * 4f);

            Round = Math.Min(Math.Max(1, startingRound + 1), MaxRounds);
            NewRound();
        }

        public Temperament Temperament { get; }

        /// <summary>
        /// Tours que ce chien peut enchaîner avant que la séance ne se conclue en réussite
        /// complète. Dépend du tempérament, voir le constructeur.
        /// </summary>
        public int MaxRounds { get; }

        /// <summary>Fautes tolérées par tour avant l'échec de la séance. Dépend du tempérament.</summary>
        public int MistakeTolerance { get; }

        /// <summary>Tour en cours, 1 = le tout premier.</summary>
        public int Round { get; private set; }

        /// <summary>Tours réussis pendant cette séance.</summary>
        public int RoundsCompleted { get; private set; }

        /// <summary>Fautes commises sur le tour en cours. Remis à zéro à chaque nouveau tour.</summary>
        public int Mistakes { get; private set; }

        /// <summary>Pièces gagnées, cumulées sur toute la séance.</summary>
        public int Coins { get; private set; }

        /// <summary>Vrai dès qu'un tour a dépassé sa tolérance à l'erreur.</summary>
        public bool Failed { get; private set; }

        /// <summary>Vrai quand tous les tours ont été réussis : la séance est un succès complet.</summary>
        public bool Complete => RoundsCompleted >= MaxRounds;

        public bool Finished => Failed || Complete;

        /// <summary>La séquence du tour en cours, dans l'ordre à reproduire.</summary>
        public IReadOnlyList<DressageCommand> Sequence => _sequence;

        /// <summary>Combien d'ordres de la séquence ont déjà été jugés ce tour-ci.</summary>
        public int ExpectedIndex { get; private set; }

        /// <summary>Le prochain ordre attendu, ou nul si le tour est déjà jugé en entier.</summary>
        public DressageCommand? NextExpected =>
            ExpectedIndex < _sequence.Count ? _sequence[ExpectedIndex] : (DressageCommand?)null;

        /// <summary>
        /// La joueuse retape un ordre de la séquence. Rend le jugement, ou nul quand la
        /// séance est déjà terminée — même règle que <see cref="Agility.AgilityRun.Tap"/> :
        /// un doigt trop rapide après la fin ne doit rien casser.
        /// </summary>
        public DressageJudgement? Answer(DressageCommand tapped)
        {
            if (Finished || ExpectedIndex >= _sequence.Count)
            {
                return null;
            }

            var expected = _sequence[ExpectedIndex];
            ExpectedIndex++;

            if (tapped == expected)
            {
                if (ExpectedIndex >= _sequence.Count)
                {
                    FinishRoundSuccess();
                }

                return DressageJudgement.Correct;
            }

            Mistakes++;

            if (Mistakes > MistakeTolerance)
            {
                // La faute de trop : le chien décroche, la séance s'arrête là. Contrairement
                // à l'agility, il n'y a pas de tour de rattrapage — la mémoire ne se
                // rembobine pas comme une allure qui ralentit.
                Failed = true;
            }
            else if (ExpectedIndex >= _sequence.Count)
            {
                // La séquence est finie mais la faute était tolérée : le tour compte quand
                // même, c'est précisément ce à quoi sert la tolérance.
                FinishRoundSuccess();
            }

            return DressageJudgement.Faute;
        }

        private void FinishRoundSuccess()
        {
            RoundsCompleted++;
            Coins += CoinsPerRound * Round;

            if (Complete)
            {
                Coins += CompletionBonus;
                return;
            }

            Round++;
            NewRound();
        }

        private void NewRound()
        {
            ExpectedIndex = 0;
            Mistakes = 0;
            _sequence.Clear();

            var length = StartLength + LengthPerRound * (Round - 1);

            for (var i = 0; i < length; i++)
            {
                DressageCommand next;

                // Jamais deux fois le même ordre à la suite : la répétition immédiate ne
                // teste rien, la joueuse retaperait la même touche sans avoir eu besoin de
                // la lire.
                do
                {
                    next = AllCommands[_random.Next(AllCommands.Length)];
                }
                while (_sequence.Count > 0 && next == _sequence[^1]);

                _sequence.Add(next);
            }
        }
    }
}
