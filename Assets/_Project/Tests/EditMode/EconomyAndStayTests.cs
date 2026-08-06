using System;
using NUnit.Framework;
using PensionRoyale.Economy;
using PensionRoyale.Stays;

namespace PensionRoyale.Tests
{
    /// <summary>Vérifications des tickets J1-16 (bourse) et J1-15 (fin de séjour).</summary>
    public class EconomyAndStayTests
    {
        private static readonly DateTime Start = new DateTime(2026, 8, 6, 9, 0, 0, DateTimeKind.Utc);

        // ---------------------------------------------------------------- bourse

        [Test]
        public void Une_depense_trop_chere_est_refusee_sans_rien_changer()
        {
            var wallet = new Wallet(100);

            Assert.IsFalse(wallet.TrySpend(150));
            Assert.AreEqual(100, wallet.Coins, "Un refus ne doit pas entamer le solde.");
        }

        [Test]
        public void Le_solde_ne_devient_jamais_negatif()
        {
            var wallet = new Wallet(10);

            for (var i = 0; i < 20; i++)
            {
                wallet.TrySpend(3);
            }

            Assert.GreaterOrEqual(wallet.Coins, 0);
            Assert.AreEqual(1, wallet.Coins, "Trois dépenses de 3 sur 10, il doit rester 1.");
        }

        [Test]
        public void Un_prix_negatif_est_refuse()
        {
            var wallet = new Wallet(100);

            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Error, new System.Text.RegularExpressions.Regex("Prix négatif"));
            Assert.IsFalse(wallet.TrySpend(-50));
            Assert.AreEqual(100, wallet.Coins, "Un prix négatif ne doit surtout pas créditer.");
        }

        [Test]
        public void L_evenement_de_solde_n_est_leve_que_sur_un_mouvement_reel()
        {
            var wallet = new Wallet(100);
            var raised = 0;
            wallet.CoinsChanged += _ => raised++;

            wallet.TrySpend(500);
            Assert.AreEqual(0, raised, "Un refus ne doit pas notifier.");

            wallet.TrySpend(40);
            wallet.AddCoins(10);
            Assert.AreEqual(2, raised);
        }

        // ------------------------------------------------------------- séjour

        [Test]
        public void La_satisfaction_est_ponderee_sur_toute_la_duree_pas_sur_la_fin()
        {
            // Trois jours à l'abandon puis un sursaut final ne doivent pas donner
            // un séjour réussi : c'est le cœur du ticket J1-15.
            var negligent = new StayRecord("a", Start, 3f);
            negligent.Accumulate(0.2f, 70d);
            negligent.Accumulate(1f, 2d);

            var attentif = new StayRecord("b", Start, 3f);
            attentif.Accumulate(0.9f, 72d);

            Assert.Less(negligent.Satisfaction, 0.35f,
                "Remplir les jauges à la dernière minute ne doit pas sauver le séjour.");
            Assert.Greater(attentif.Satisfaction, 0.85f);
        }

        [Test]
        public void Un_sejour_qui_commence_n_est_pas_un_echec()
        {
            var stay = new StayRecord("a", Start, 3f);
            Assert.AreEqual(1f, stay.Satisfaction, 0.0001f);
        }

        [Test]
        public void Le_sejour_parfait_se_declenche_a_95_pourcent()
        {
            var justeEnDessous = new StayRecord("a", Start, 2f);
            justeEnDessous.Accumulate(0.94f, 48d);

            var parfait = new StayRecord("b", Start, 2f);
            parfait.Accumulate(0.96f, 48d);

            Assert.IsFalse(justeEnDessous.IsPerfect);
            Assert.IsTrue(parfait.IsPerfect);
        }

        [Test]
        public void Le_sejour_se_termine_a_la_date_prevue()
        {
            var stay = new StayRecord("a", Start, 3f);

            Assert.IsFalse(stay.IsOver(Start.AddDays(2.9)));
            Assert.IsTrue(stay.IsOver(Start.AddDays(3.1)));
            Assert.AreEqual(0.5f, stay.GetProgress(Start.AddDays(1.5)), 0.01f);
        }

        [Test]
        public void Le_multiplicateur_de_prestige_monte_de_huit_pourcent_par_palier()
        {
            Assert.AreEqual(1f, StayPaymentCalculator.GetPrestigeMultiplier(0), 0.0001f);
            Assert.AreEqual(1.40f, StayPaymentCalculator.GetPrestigeMultiplier(5), 0.0001f);
            Assert.AreEqual(1f, StayPaymentCalculator.GetPrestigeMultiplier(-3), 0.0001f,
                "Un prestige négatif ne doit pas réduire les revenus.");
        }
    }
}
