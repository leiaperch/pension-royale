using System;
using System.Collections.Generic;

namespace PensionRoyale.Agility
{
    /// <summary>Ce que vaut une tape.</summary>
    public enum AgilityJudgement
    {
        Parfait,
        Bien,
        Rate
    }

    /// <summary>Ce qu'on rapporte d'un parcours.</summary>
    public enum AgilityMedal
    {
        Aucune,
        Bronze,
        Argent,
        Or
    }

    /// <summary>
    /// Le parcours d'agility, en règles pures.
    ///
    /// Aucun MonoBehaviour ici, et c'est délibéré : c'est la seule façon de vérifier des
    /// fenêtres de tir et un barème autrement qu'en jouant. La scène ne fait que lire
    /// <see cref="Distance"/> pour poser le chien sur le tracé, et transmettre les tapes.
    ///
    /// Tout se juge en **mètres le long du tracé**, jamais en secondes. Un chien plus
    /// rapide traverse donc la même fenêtre en moins de temps : le parcours durcit avec
    /// l'allure sans qu'on touche à une seule constante, et une chute d'images ne rend pas
    /// une tape injuste, puisqu'on avance de ce qu'on a réellement parcouru.
    /// </summary>
    public class AgilityRun
    {
        /// <summary>
        /// Demi-fenêtre du « parfait », en mètres. À 4 m/s elle vaut 125 ms de part et
        /// d'autre, ce qui est serré sans être injuste au doigt — la latence d'un écran
        /// tactile tourne autour de 60 ms, et il en reste donc le double.
        /// </summary>
        public const float PerfectWindow = 0.5f;

        /// <summary>
        /// Demi-fenêtre du « bien ». 300 ms à 4 m/s : assez large pour qu'on franchisse
        /// l'obstacle en visant à peu près, ce qui est la promesse d'un jeu de rythme
        /// grand public. On perd des points, pas le parcours.
        /// </summary>
        public const float GoodWindow = 1.2f;

        /// <summary>Points d'une tape parfaite, avant l'enchaînement.</summary>
        public const int PerfectScore = 100;

        public const int GoodScore = 60;

        /// <summary>
        /// L'enchaînement plafonne à dix. Au-delà, un parcours parfait de vingt obstacles
        /// vaudrait quatre fois un parcours parfait de dix, et le barème récompenserait la
        /// longueur du tracé plutôt que l'adresse.
        /// </summary>
        public const int MaxCombo = 10;

        /// <summary>
        /// Ce que coûte un refus : le chien freine, contourne, et repart.
        ///
        /// Un simple ralentissement ne se lisait pas comme une faute — il fallait regarder
        /// le score pour savoir qu'on avait raté. Le freinage, lui, se voit de loin : c'est
        /// exactement ce que fait un chien qui renonce devant une haie, et ça donne à la
        /// faute un poids qu'aucun chiffre n'aurait donné.
        /// </summary>
        public const float RefusalSeconds = 1.1f;

        public const float RefusalSpeed = 0.2f;

        private readonly List<AgilityObstacle> _obstacles;
        private readonly List<AgilityJudgement> _judgements = new();

        private float _refusalLeft;

        public AgilityRun(IReadOnlyList<AgilityObstacle> obstacles, float length)
        {
            _obstacles = new List<AgilityObstacle>(obstacles ?? Array.Empty<AgilityObstacle>());
            _obstacles.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            Length = length;
        }

        /// <summary>Longueur totale du tracé, ligne d'arrivée comprise.</summary>
        public float Length { get; }

        /// <summary>Où en est le chien, en mètres depuis le départ.</summary>
        public float Distance { get; private set; }

        public int Score { get; private set; }

        /// <summary>Tapes réussies d'affilée. Un raté le remet à zéro.</summary>
        public int Combo { get; private set; }

        public int Perfects { get; private set; }

        public int Misses { get; private set; }

        /// <summary>Index de l'obstacle qu'on n'a pas encore jugé.</summary>
        public int NextIndex { get; private set; }

        public bool Finished => Distance >= Length;

        public IReadOnlyList<AgilityJudgement> Judgements => _judgements;

        public int ObstacleCount => _obstacles.Count;

        /// <summary>L'obstacle qu'on doit jouer, ou nul quand il n'en reste plus.</summary>
        public AgilityObstacle? Next =>
            NextIndex < _obstacles.Count ? _obstacles[NextIndex] : null;

        /// <summary>
        /// Le facteur d'allure du moment. Vaut un, sauf pendant un refus.
        ///
        /// Le refus ne se contente pas de ne rien rapporter : il coûte du temps, celui de
        /// freiner et de contourner. Sans ça, renoncer serait un non-événement, et le
        /// meilleur jeu consisterait à ne jamais taper sur ce qu'on sent mal engagé.
        /// </summary>
        public float SpeedMultiplier => _refusalLeft > 0f ? RefusalSpeed : 1f;

        /// <summary>
        /// Le score maximum atteignable sur ce tracé, tout en parfait. Il sert de barème :
        /// une médaille se juge en part du parcours réussi, pas en points absolus, sinon
        /// un tracé long en donnerait plus qu'un tracé difficile.
        /// </summary>
        public int MaxScore
        {
            get
            {
                var total = 0;

                for (var i = 0; i < _obstacles.Count; i++)
                {
                    total += PerfectScore * Multiplier(i + 1) / 100;
                }

                return total;
            }
        }

        /// <summary>
        /// Fait courir le chien. Rend la distance réellement parcourue, dont la scène a
        /// besoin pour l'y poser.
        /// </summary>
        public float Advance(float seconds, float speed)
        {
            if (Finished || seconds <= 0f)
            {
                return 0f;
            }

            if (_refusalLeft > 0f)
            {
                _refusalLeft = Math.Max(0f, _refusalLeft - seconds);
            }

            var travelled = speed * SpeedMultiplier * seconds;
            Distance = Math.Min(Length, Distance + travelled);

            // Ce qu'on n'a pas joué à temps est refusé. L'échéance n'est pas la fin de la
            // fenêtre large mais le dernier moment où le chien peut encore se dérober :
            // au-delà, il n'a plus le temps de s'écarter et il traverserait l'obstacle.
            while (NextIndex < _obstacles.Count &&
                   Distance > _obstacles[NextIndex].Deadline(GoodWindow))
            {
                Miss();
            }

            return travelled;
        }

        /// <summary>
        /// La joueuse tape. Rend le jugement, ou nul quand il n'y avait rien à jouer —
        /// une tape dans le vide ne doit pas casser l'enchaînement, sinon marteler l'écran
        /// devient une faute et le jeu punit l'enthousiasme.
        /// </summary>
        public AgilityJudgement? Tap()
        {
            var next = Next;

            if (next == null || Finished)
            {
                return null;
            }

            var error = Math.Abs(Distance - next.Value.IdealDistance);

            // Trop tôt pour que ça compte : on n'est même pas dans la fenêtre large. La
            // tape est ignorée plutôt que comptée en raté, pour la même raison.
            if (error > GoodWindow)
            {
                return null;
            }

            var judgement = error <= PerfectWindow
                ? AgilityJudgement.Parfait
                : AgilityJudgement.Bien;

            Combo++;

            if (judgement == AgilityJudgement.Parfait)
            {
                Perfects++;
            }

            var value = judgement == AgilityJudgement.Parfait ? PerfectScore : GoodScore;
            Score += value * Multiplier(Combo) / 100;

            _judgements.Add(judgement);
            NextIndex++;

            return judgement;
        }

        /// <summary>La médaille, une fois la ligne franchie.</summary>
        public AgilityMedal Medal
        {
            get
            {
                if (MaxScore <= 0)
                {
                    return AgilityMedal.Aucune;
                }

                // Un raté suffit à interdire l'or. Sans cette règle, un long parcours
                // permettrait de rater tranquillement un obstacle et de le noyer dans la
                // moyenne, alors que l'or doit se lire comme « sans faute ».
                var share = Score * 100 / MaxScore;

                if (share >= 85 && Misses == 0)
                {
                    return AgilityMedal.Or;
                }

                if (share >= 65)
                {
                    return AgilityMedal.Argent;
                }

                return share >= 40 ? AgilityMedal.Bronze : AgilityMedal.Aucune;
            }
        }

        /// <summary>
        /// Tickets de concours rapportés. C'est la seule source du jeu, et c'est elle qui
        /// rend le trophée de concours atteignable : il valait six points de prestige que
        /// rien ne distribuait.
        /// </summary>
        public int Tickets => Medal switch
        {
            AgilityMedal.Or => 3,
            AgilityMedal.Argent => 2,
            AgilityMedal.Bronze => 1,
            _ => 0
        };

        /// <summary>
        /// Le dernier obstacle refusé, et jusqu'où le chien s'en écarte.
        ///
        /// La scène en a besoin : un refus n'est pas qu'une ligne de score, c'est un chien
        /// qui se dérobe et contourne. Sans savoir **quoi** il vient de refuser, elle ne
        /// saurait ni de quel côté ni sur quelle longueur l'écarter.
        /// </summary>
        public AgilityObstacle? LastRefused { get; private set; }

        private void Miss()
        {
            Combo = 0;
            Misses++;
            _refusalLeft = RefusalSeconds;
            _judgements.Add(AgilityJudgement.Rate);
            LastRefused = _obstacles[NextIndex];
            NextIndex++;
        }

        /// <summary>
        /// Le multiplicateur d'enchaînement, en centièmes : 100 au premier, 200 au
        /// dixième et au-delà. Entier exprès — un score qui dépend d'un flottant se met à
        /// dépendre de l'ordre des additions, et deux parcours identiques ne rendent plus
        /// tout à fait le même chiffre.
        /// </summary>
        private static int Multiplier(int combo) =>
            100 + 10 * Math.Min(Math.Max(combo - 1, 0), MaxCombo - 1);
    }
}
