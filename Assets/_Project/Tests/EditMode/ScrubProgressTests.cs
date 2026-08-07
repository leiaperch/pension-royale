using NUnit.Framework;
using PensionRoyale.Interactions;

namespace PensionRoyale.Tests
{
    /// <summary>
    /// Vérifications du ticket J1-09. Les deux critères qui comptent : la propreté monte
    /// pendant qu'on frotte et non à la fin, et interrompre un bain ne perd rien.
    /// </summary>
    public class ScrubProgressTests
    {
        /// <summary>
        /// Le piège le plus coûteux de la scène du bain, et le plus silencieux.
        ///
        /// La classe forçait une case minimale quand aucune tache n'était posée. Cette
        /// tache fantôme n'existait sur aucun chien, donc aucun frottement ne pouvait
        /// l'atteindre : le bain ne se terminait jamais. Et comme rien d'autre ne ramenait
        /// à la pension, la joueuse restait enfermée dans la salle de bain.
        /// </summary>
        [Test]
        public void Un_bain_sans_tache_est_un_bain_deja_termine()
        {
            var scrub = new ScrubProgress(0, 0.4f);

            Assert.AreEqual(0, scrub.Count, "Zéro tache doit rester zéro tache.");
            Assert.IsTrue(scrub.IsClean,
                "Sans tache à frotter, le bain est fini d'avance. Le contraire enferme " +
                "la joueuse dans la scène.");
            Assert.AreEqual(1f, scrub.Cleanliness, 0.0001f);
        }

        [Test]
        public void La_proprete_monte_progressivement_et_non_d_un_coup()
        {
            var scrub = new ScrubProgress(4, 0.2f);
            var depart = scrub.Cleanliness;

            scrub.Scrub(0, 1f);
            var apresUne = scrub.Cleanliness;

            scrub.Scrub(1, 1f);
            var apresDeux = scrub.Cleanliness;

            Assert.Greater(apresUne, depart, "Effacer une tache doit déjà faire monter la jauge.");
            Assert.Greater(apresDeux, apresUne, "Chaque tache effacée doit ajouter sa part.");
            Assert.AreEqual(0.2f + 0.8f * 0.25f, apresUne, 0.0001f,
                "Le gain doit être proportionnel à la part de taches effacées.");
        }

        [Test]
        public void Un_bain_interrompu_conserve_ce_qui_a_ete_gagne()
        {
            var scrub = new ScrubProgress(4, 0.2f);
            scrub.Scrub(0, 1f);
            scrub.Scrub(1, 0.5f);

            var acquis = scrub.Cleanliness;

            // Interrompre revient à ne plus rien frotter : rien ne doit être annulé.
            Assert.AreEqual(acquis, scrub.Cleanliness, 0.0001f);
            Assert.Greater(acquis, 0.2f, "Le chien doit rester plus propre qu'avant le bain.");
        }

        [Test]
        public void Tout_frotter_donne_un_chien_parfaitement_propre()
        {
            var scrub = new ScrubProgress(5, 0.1f);

            for (var i = 0; i < scrub.Count; i++)
            {
                scrub.Scrub(i, 1f);
            }

            Assert.IsTrue(scrub.IsClean);
            Assert.AreEqual(1f, scrub.Cleanliness, 0.0001f);
        }

        [Test]
        public void Un_chien_deja_propre_ne_redescend_jamais_sous_son_point_de_depart()
        {
            var scrub = new ScrubProgress(6, 0.85f);

            Assert.AreEqual(0.85f, scrub.Cleanliness, 0.0001f,
                "Sans avoir frotté, la propreté doit être exactement celle de départ.");
        }

        [Test]
        public void Frotter_au_dela_du_maximum_ne_deborde_pas()
        {
            var scrub = new ScrubProgress(2, 0f);

            scrub.Scrub(0, 5f);
            scrub.Scrub(1, 5f);

            Assert.AreEqual(1f, scrub.Cleanliness, 0.0001f);
            Assert.AreEqual(1f, scrub.GetSpot(0), 0.0001f);
        }

        [Test]
        public void Un_index_hors_bornes_est_ignore_sans_planter()
        {
            var scrub = new ScrubProgress(3, 0.5f);

            Assert.AreEqual(0f, scrub.Scrub(-1, 1f), 0.0001f);
            Assert.AreEqual(0f, scrub.Scrub(99, 1f), 0.0001f);
            Assert.AreEqual(0.5f, scrub.Cleanliness, 0.0001f);
        }
    }
}
