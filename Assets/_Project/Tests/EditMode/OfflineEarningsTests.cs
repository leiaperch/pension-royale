using System;
using NUnit.Framework;
using PensionRoyale.Economy;
using PensionRoyale.Stays;

namespace PensionRoyale.Tests
{
    /// <summary>Vérifications du gain hors ligne : plafond, horloge qui recule, pension vide ou pleine.</summary>
    public class OfflineEarningsTests
    {
        [Test]
        public void Le_plafond_de_huit_heures_est_respecte()
        {
            var court = OfflineEarningsCalculator.Compute(TimeSpan.FromHours(2), 4, 0);
            var long_ = OfflineEarningsCalculator.Compute(TimeSpan.FromHours(8), 4, 0);
            var tresLong = OfflineEarningsCalculator.Compute(TimeSpan.FromHours(72), 4, 0);

            Assert.AreEqual(2d, court.hoursApplied, 0.0001d);
            Assert.AreEqual(8d, long_.hoursApplied, 0.0001d);
            Assert.AreEqual(8d, tresLong.hoursApplied, 0.0001d,
                "Trois jours d'absence ne doivent pas rapporter plus que huit heures.");
            Assert.AreEqual(long_.total, tresLong.total,
                "Au-delà du plafond, le gain n'augmente plus du tout.");
        }

        [Test]
        public void Une_horloge_qui_recule_ne_rapporte_rien_et_jamais_de_negatif()
        {
            var result = OfflineEarningsCalculator.Compute(TimeSpan.FromHours(-5), 4, 0);

            Assert.AreEqual(0, result.total);
            Assert.AreEqual(0d, result.hoursApplied);
        }

        [Test]
        public void Une_pension_vide_ne_rapporte_rien()
        {
            var result = OfflineEarningsCalculator.Compute(TimeSpan.FromHours(6), 0, 3);

            Assert.AreEqual(0, result.total);
        }

        [Test]
        public void Un_gain_negatif_ne_peut_jamais_sortir_meme_avec_un_nombre_negatif_de_chiens()
        {
            // Ne doit jamais arriver en jeu, mais la garde ne doit pas non plus produire
            // un total négatif si un appelant se trompe.
            var result = OfflineEarningsCalculator.Compute(TimeSpan.FromHours(6), -3, 0);

            Assert.AreEqual(0, result.total);
            Assert.GreaterOrEqual(result.guestCount, 0);
        }

        [Test]
        public void La_pension_pleine_rapporte_proportionnellement_au_nombre_de_pensionnaires()
        {
            var deux = OfflineEarningsCalculator.Compute(TimeSpan.FromHours(4), 2, 0);
            var huit = OfflineEarningsCalculator.Compute(TimeSpan.FromHours(4), 8, 0);

            Assert.AreEqual(deux.total * 4, huit.total,
                "Quatre fois plus de pensionnaires doit rapporter quatre fois plus.");
        }

        [Test]
        public void Le_prestige_augmente_le_gain_du_meme_taux_que_les_sejours()
        {
            var sansPrestige = OfflineEarningsCalculator.Compute(TimeSpan.FromHours(4), 4, 0);
            var avecPrestige = OfflineEarningsCalculator.Compute(TimeSpan.FromHours(4), 4, 5);

            Assert.AreEqual(1f, sansPrestige.prestigeMultiplier, 0.0001f);
            Assert.AreEqual(StayPaymentCalculator.GetPrestigeMultiplier(5),
                avecPrestige.prestigeMultiplier, 0.0001f);
            Assert.Greater(avecPrestige.total, sansPrestige.total);
        }

        [Test]
        public void La_formule_affichee_montre_chaque_terme()
        {
            var result = OfflineEarningsCalculator.Compute(TimeSpan.FromHours(4), 3, 0);
            var text = result.ToString();

            StringAssert.Contains("3 pensionnaire", text);
            StringAssert.Contains(result.total.ToString(), text);
        }
    }
}
