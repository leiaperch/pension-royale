using System;
using NUnit.Framework;
using PensionRoyale.Arrivals;

namespace PensionRoyale.Tests
{
    /// <summary>Vérifications du ticket J1-13 : l'accueil ne doit jamais déborder.</summary>
    public class ArrivalQueueTests
    {
        private static readonly DateTime Start = new DateTime(2026, 8, 6, 8, 0, 0, DateTimeKind.Utc);

        private static Func<int, ArrivalCandidate> Factory(DateTime now)
        {
            return index => new ArrivalCandidate("husky", "Test" + index, index, 0, 3f, now);
        }

        [Test]
        public void Une_semaine_d_absence_ne_donne_pas_plus_de_trois_candidats()
        {
            var queue = new ArrivalQueue { LastRefillUtc = Start };

            queue.Refill(Start.AddDays(7), Factory(Start.AddDays(7)));

            Assert.AreEqual(ArrivalQueue.MaxCandidates, queue.Count,
                "Revenir après une semaine ne doit pas noyer la joueuse sous les chiens.");
        }

        [Test]
        public void Rien_n_arrive_avant_le_delai()
        {
            var queue = new ArrivalQueue { LastRefillUtc = Start };

            var added = queue.Refill(Start.AddMinutes(queue.RefillMinutes - 1f), Factory(Start));

            Assert.AreEqual(0, added);
            Assert.AreEqual(0, queue.Count);
        }

        [Test]
        public void Un_candidat_arrive_par_delai_ecoule()
        {
            var queue = new ArrivalQueue { LastRefillUtc = Start };

            queue.Refill(Start.AddMinutes(queue.RefillMinutes * 2f), Factory(Start));

            Assert.AreEqual(2, queue.Count);
        }

        [Test]
        public void Le_credit_de_temps_non_consomme_n_est_pas_perdu()
        {
            // File pleine après trois délais. En acceptant un chien, le suivant ne doit
            // pas demander de tout réattendre depuis zéro.
            var queue = new ArrivalQueue { LastRefillUtc = Start };
            var now = Start.AddMinutes(queue.RefillMinutes * 3f);
            queue.Refill(now, Factory(now));

            Assert.AreEqual(3, queue.Count);

            queue.Remove(queue.Candidates[0].CandidateId);
            var added = queue.Refill(now.AddMinutes(queue.RefillMinutes), Factory(now));

            Assert.AreEqual(1, added, "Un délai écoulé après une place libérée doit amener un chien.");
        }

        [Test]
        public void Une_horloge_qui_recule_ne_produit_rien()
        {
            var queue = new ArrivalQueue { LastRefillUtc = Start };

            var added = queue.Refill(Start.AddHours(-5), Factory(Start));

            Assert.AreEqual(0, added);
            Assert.AreEqual(0, queue.Count);
        }

        [Test]
        public void Retirer_un_candidat_libere_une_place()
        {
            var queue = new ArrivalQueue { LastRefillUtc = Start };
            var now = Start.AddDays(1);
            queue.Refill(now, Factory(now));

            var id = queue.Candidates[1].CandidateId;

            Assert.IsTrue(queue.Remove(id));
            Assert.AreEqual(2, queue.Count);
            Assert.IsNull(queue.Find(id));
            Assert.IsFalse(queue.Remove(id), "Retirer deux fois le même candidat doit échouer.");
        }

        [Test]
        public void Une_fabrique_sans_race_disponible_ne_plante_pas()
        {
            var queue = new ArrivalQueue { LastRefillUtc = Start };

            var added = queue.Refill(Start.AddDays(1), _ => null);

            Assert.AreEqual(0, added);
            Assert.AreEqual(0, queue.Count);
        }

        [Test]
        public void Les_noms_tournent_sans_sortir_du_tableau()
        {
            for (var seed = -50; seed < 50; seed++)
            {
                Assert.IsNotEmpty(CandidateFactory.GetName(seed));
            }
        }
    }
}
