using System.Collections.Generic;
using NUnit.Framework;
using PensionRoyale.Agility;

namespace PensionRoyale.Tests
{
    /// <summary>
    /// Le parcours d'agility, jugé sans y jouer.
    ///
    /// C'est tout l'intérêt d'avoir sorti les règles du MonoBehaviour : une fenêtre de tir
    /// et un barème se vérifient au mètre près, alors qu'à la manette on ne saurait dire
    /// si on a raté parce que la fenêtre est trop serrée ou parce qu'on est maladroit.
    /// </summary>
    public class AgilityRunTests
    {
        /// <summary>Un tracé d'essai : trois haies bien espacées, sur trente mètres.</summary>
        private static AgilityRun MakeRun()
        {
            var obstacles = new List<AgilityObstacle>
            {
                new(AgilityObstacleKind.Haie, 10f),
                new(AgilityObstacleKind.Haie, 18f),
                new(AgilityObstacleKind.Haie, 26f)
            };

            return new AgilityRun(obstacles, 30f);
        }

        /// <summary>Amène le chien pile au point idéal du prochain obstacle.</summary>
        private static void RunToIdeal(AgilityRun run, float offset = 0f)
        {
            var target = run.Next.Value.IdealDistance + offset;

            // À petits pas : c'est ce que fait le jeu, et avancer d'un bond sauterait
            // par-dessus la fenêtre sans que rien ne soit jugé.
            while (run.Distance < target - 0.001f && !run.Finished)
            {
                run.Advance(1f / 60f, 4f);
            }
        }

        [Test]
        public void UneTapeAuPointIdealEstParfaite()
        {
            var run = MakeRun();
            RunToIdeal(run);

            Assert.AreEqual(AgilityJudgement.Parfait, run.Tap());
            Assert.AreEqual(1, run.Perfects);
            Assert.AreEqual(0, run.Misses);
        }

        /// <summary>
        /// L'impulsion se prend **avant** l'obstacle : taper quand le chien touche la haie
        /// est déjà tard. La distance de saut n'est donc pas décorative, elle décale la
        /// fenêtre entière.
        /// </summary>
        [Test]
        public void LePointIdealEstEnAmontDeLObstacle()
        {
            var run = MakeRun();
            var haie = run.Next.Value;

            Assert.AreEqual(2.4f, haie.TakeOff, 0.001f);
            Assert.AreEqual(7.6f, haie.IdealDistance, 0.001f);
        }

        /// <summary>
        /// La règle qui rend le refus jouable, et la raison pour laquelle les distances
        /// d'impulsion ont doublé.
        ///
        /// Un chien qui renonce doit se dérober **avant** de toucher l'obstacle, sinon il
        /// le traverse. Il faut donc que la fenêtre se ferme assez tôt pour lui en laisser
        /// le temps. Avec les valeurs d'origine (impulsion à 0,90 m, fenêtre large à
        /// 1,20 m), l'échéance tombait trente centimètres **après** la haie : le refus
        /// était constaté une fois l'obstacle traversé, et aucun contournement n'était
        /// possible.
        /// </summary>
        [Test]
        public void LEcheanceTombeAvantLObstacle()
        {
            var run = MakeRun();
            var haie = run.Next.Value;
            var deadline = haie.Deadline(AgilityRun.GoodWindow);

            Assert.Less(deadline, haie.Distance,
                "L'échéance doit précéder l'obstacle, sinon le chien ne peut que le traverser.");

            Assert.GreaterOrEqual(haie.Distance - deadline, haie.SwerveMargin - 0.001f,
                "Il doit rester de quoi se dérober entre l'échéance et l'obstacle.");
        }

        /// <summary>
        /// Le slalom est la seule exception, et elle se tient : on ne se dérobe pas devant
        /// un piquet. Passer du mauvais côté est déjà la faute, et elle se voit.
        /// </summary>
        [Test]
        public void LeSlalomNaPasDeMargeDeDerobade()
        {
            var slalom = new AgilityObstacle(AgilityObstacleKind.Slalom, 10f);

            Assert.AreEqual(0f, slalom.SwerveMargin);
            Assert.AreEqual(10f, slalom.IdealDistance, 0.001f);
        }

        [Test]
        public void UneTapeUnPeuDecaleeVautBien()
        {
            var run = MakeRun();

            // Entre la fenêtre serrée et la large : 0,8 m après le point idéal.
            RunToIdeal(run, AgilityRun.PerfectWindow + 0.3f);

            Assert.AreEqual(AgilityJudgement.Bien, run.Tap());
            Assert.AreEqual(0, run.Perfects);
        }

        /// <summary>
        /// Marteler l'écran ne doit rien casser. Une tape hors de portée du prochain
        /// obstacle est ignorée : elle ne compte ni en points, ni en raté, ni en
        /// enchaînement. Punir l'enthousiasme est le plus sûr moyen de rendre un jeu de
        /// rythme désagréable à qui le découvre.
        /// </summary>
        [Test]
        public void UneTapeDansLeVideNeCassePasLEnchainement()
        {
            var run = MakeRun();
            RunToIdeal(run);
            run.Tap();

            var score = run.Score;
            var combo = run.Combo;

            // Juste après avoir franchi : le suivant est à huit mètres.
            Assert.IsNull(run.Tap());
            Assert.AreEqual(score, run.Score);
            Assert.AreEqual(combo, run.Combo);
            Assert.AreEqual(0, run.Misses);
        }

        /// <summary>
        /// Ce qu'on laisse passer est refusé, et le refus ne se contente pas de ne rien
        /// rapporter : le chien freine pour contourner. Sans ça, ignorer un obstacle mal
        /// engagé serait la meilleure stratégie du jeu.
        /// </summary>
        [Test]
        public void UnObstacleNonJoueEstRefuseEtCouteDuTemps()
        {
            var run = MakeRun();
            RunToIdeal(run, AgilityRun.GoodWindow + 0.5f);

            Assert.AreEqual(1, run.Misses);
            Assert.AreEqual(0, run.Combo);
            Assert.Less(run.SpeedMultiplier, 1f);

            // Et il repart : le freinage dure, il ne s'installe pas.
            for (var i = 0; i < 120; i++)
            {
                run.Advance(1f / 60f, 4f);
            }

            Assert.AreEqual(1f, run.SpeedMultiplier, 0.001f);
        }

        /// <summary>
        /// La scène doit savoir **quoi** vient d'être refusé, sans quoi elle ne peut ni
        /// choisir le côté du contournement ni savoir sur quelle longueur le tenir. Un
        /// refus qui ne dit pas son obstacle donne un chien qui s'écarte dans le vide.
        /// </summary>
        [Test]
        public void UnRefusDesigneLObstacleQuOnContourne()
        {
            var run = MakeRun();

            Assert.IsNull(run.LastRefused);

            RunToIdeal(run, AgilityRun.GoodWindow + 0.5f);

            Assert.IsNotNull(run.LastRefused);
            Assert.AreEqual(10f, run.LastRefused.Value.Distance, 0.001f);
        }

        [Test]
        public void UnRateRemetLEnchainementAZero()
        {
            var run = MakeRun();

            RunToIdeal(run);
            run.Tap();
            Assert.AreEqual(1, run.Combo);

            RunToIdeal(run, AgilityRun.GoodWindow + 0.5f);
            Assert.AreEqual(0, run.Combo);
        }

        /// <summary>
        /// L'enchaînement doit payer, sinon il n'est qu'un compteur : deux parfaits de
        /// suite valent plus que deux parfaits séparés par un raté.
        /// </summary>
        [Test]
        public void LEnchainementAugmenteLaValeurDesTapes()
        {
            var run = MakeRun();

            RunToIdeal(run);
            run.Tap();
            var premier = run.Score;

            RunToIdeal(run);
            run.Tap();
            var second = run.Score - premier;

            Assert.Greater(second, premier);
        }

        [Test]
        public void UnParcoursSansFauteDonneLOr()
        {
            var run = MakeRun();

            for (var i = 0; i < 3; i++)
            {
                RunToIdeal(run);
                Assert.AreEqual(AgilityJudgement.Parfait, run.Tap());
            }

            while (!run.Finished)
            {
                run.Advance(1f / 60f, 4f);
            }

            Assert.AreEqual(run.MaxScore, run.Score);
            Assert.AreEqual(AgilityMedal.Or, run.Medal);
            Assert.AreEqual(3, run.Tickets);
        }

        /// <summary>
        /// L'or doit se lire comme « sans faute ». Un tracé long permettrait sinon de
        /// noyer un obstacle raté dans la moyenne des autres.
        /// </summary>
        [Test]
        public void UnRateInterditLOrMemeAvecUnBonScore()
        {
            var run = MakeRun();

            RunToIdeal(run);
            run.Tap();

            RunToIdeal(run, AgilityRun.GoodWindow + 0.5f);

            RunToIdeal(run);
            run.Tap();

            while (!run.Finished)
            {
                run.Advance(1f / 60f, 4f);
            }

            Assert.AreEqual(1, run.Misses);
            Assert.AreNotEqual(AgilityMedal.Or, run.Medal);
        }

        [Test]
        public void UnParcoursEntierementRateNeRapporteAucunTicket()
        {
            var run = MakeRun();

            while (!run.Finished)
            {
                run.Advance(1f / 60f, 4f);
            }

            Assert.AreEqual(3, run.Misses);
            Assert.AreEqual(0, run.Score);
            Assert.AreEqual(AgilityMedal.Aucune, run.Medal);
            Assert.AreEqual(0, run.Tickets);
        }

        /// <summary>
        /// Le jugement se fait en mètres, pas en secondes : le même parcours joué à des
        /// cadences d'images différentes doit rendre exactement le même score. Une chute
        /// d'images ne doit pas voler une médaille.
        /// </summary>
        [Test]
        public void LeScoreNeDependPasDeLaCadenceDImages()
        {
            var scores = new List<int>();

            foreach (var step in new[] { 1f / 60f, 1f / 30f, 1f / 24f })
            {
                var run = MakeRun();

                for (var i = 0; i < 3; i++)
                {
                    var target = run.Next.Value.IdealDistance;

                    while (run.Distance < target - 0.001f && !run.Finished)
                    {
                        run.Advance(step, 4f);
                    }

                    run.Tap();
                }

                scores.Add(run.Score);
            }

            Assert.AreEqual(scores[0], scores[1]);
            Assert.AreEqual(scores[0], scores[2]);
        }

        /// <summary>
        /// Les obstacles sont rangés par distance à la construction : un tracé posé dans
        /// le désordre par le constructeur de scène ne doit pas rendre le parcours
        /// injouable, il doit se remettre en ordre tout seul.
        /// </summary>
        [Test]
        public void LesObstaclesSeRemettentDansLOrdre()
        {
            var run = new AgilityRun(new List<AgilityObstacle>
            {
                new(AgilityObstacleKind.Haie, 20f),
                new(AgilityObstacleKind.Slalom, 8f),
                new(AgilityObstacleKind.Rampe, 14f)
            }, 25f);

            Assert.AreEqual(AgilityObstacleKind.Slalom, run.Next.Value.Kind);
        }
    }
}
