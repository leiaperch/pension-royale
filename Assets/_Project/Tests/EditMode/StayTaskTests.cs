using System.Collections.Generic;
using NUnit.Framework;
using PensionRoyale.Dogs;
using PensionRoyale.Stays;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>
    /// Vérifications de la liste de tâches d'un séjour. C'est la demande première de
    /// Lou : chaque chien a des choses à faire, et elles viennent de son passé.
    /// </summary>
    public class StayTaskTests
    {
        private BreedDefinition _breed;

        [SetUp]
        public void SetUp()
        {
            _breed = ScriptableObject.CreateInstance<BreedDefinition>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_breed);
        }

        private static DogBackground Background(params TraitData[] traits)
        {
            return new DogBackground(new List<TraitData>(traits), "texte");
        }

        private static TraitData Trait(string id, TraitEffect effects, params NeedModifier[] mods)
        {
            return new TraitData(id, "fragment", new string[0], new string[0], mods, effects);
        }

        [Test]
        public void Les_soins_de_base_suivent_la_duree_du_sejour()
        {
            var tasks = StayTaskGenerator.Generate(_breed, Background(), 3f);

            var feed = tasks.Find(t => t.Type == StayTaskType.Feed);
            var play = tasks.Find(t => t.Type == StayTaskType.Play);

            Assert.AreEqual(6, feed.TargetCount, "Deux repas par jour sur trois jours.");
            Assert.AreEqual(3, play.TargetCount);
            Assert.AreEqual("Le nourrir 6 fois", feed.Label);
        }

        [Test]
        public void Un_chien_qui_deteste_la_solitude_demande_un_camarade()
        {
            var sans = StayTaskGenerator.Generate(_breed, Background(), 2f);
            var avec = StayTaskGenerator.Generate(_breed,
                Background(Trait("solitude", TraitEffect.HatesSolitude)), 2f);

            Assert.IsNull(sans.Find(t => t.Type == StayTaskType.Social));
            Assert.IsNotNull(avec.Find(t => t.Type == StayTaskType.Social),
                "C'est exactement ce que Lou a demandé : les chiens doivent jouer ensemble.");
        }

        [Test]
        public void Un_chien_couvert_de_boue_demande_deux_bains()
        {
            var boueux = Trait("boueux", TraitEffect.None,
                new NeedModifier { need = NeedType.Cleanliness, decayMultiplier = 2f });

            var propre = StayTaskGenerator.Generate(_breed, Background(), 2f);
            var tasks = StayTaskGenerator.Generate(_breed, Background(boueux), 2f);

            Assert.Greater(tasks.Find(t => t.Type == StayTaskType.Bath).TargetCount,
                propre.Find(t => t.Type == StayTaskType.Bath).TargetCount);
        }

        [Test]
        public void Un_chien_qui_adore_l_eau_en_redemande_aussi()
        {
            // Deux chemins opposés vers la même tâche : sale, ou joueur.
            var propre = StayTaskGenerator.Generate(_breed, Background(), 2f);
            var tasks = StayTaskGenerator.Generate(_breed,
                Background(Trait("eau", TraitEffect.LovesWater)), 2f);

            Assert.Greater(tasks.Find(t => t.Type == StayTaskType.Bath).TargetCount,
                propre.Find(t => t.Type == StayTaskType.Bath).TargetCount);
        }

        [Test]
        public void Un_chien_bavard_doit_etre_sorti()
        {
            var tasks = StayTaskGenerator.Generate(_breed,
                Background(Trait("bavard", TraitEffect.Vocal)), 3f);

            var walk = tasks.Find(t => t.Type == StayTaskType.Walk);

            Assert.IsNotNull(walk);
            Assert.AreEqual(3, walk.TargetCount);
        }

        [Test]
        public void Un_poil_qui_s_emmele_demande_un_brossage_de_plus()
        {
            var normal = StayTaskGenerator.Generate(_breed, Background(), 2f);
            var emmele = StayTaskGenerator.Generate(_breed,
                Background(Trait("poil", TraitEffect.None,
                    new NeedModifier { need = NeedType.Grooming, decayMultiplier = 1.7f })), 2f);

            Assert.Greater(emmele.Find(t => t.Type == StayTaskType.Groom).TargetCount,
                normal.Find(t => t.Type == StayTaskType.Groom).TargetCount,
                "Un poil qui s'emmêle demande toujours un brossage de plus.");
        }

        [Test]
        public void Signaler_un_soin_avance_la_tache_correspondante()
        {
            var tasks = StayTaskGenerator.Generate(_breed, Background(), 1f);
            var bath = tasks.Find(t => t.Type == StayTaskType.Bath);

            Assert.AreEqual(1, bath.TargetCount, "Un séjour d'un jour ne demande qu'un bain.");
            Assert.IsFalse(bath.IsDone);
            Assert.IsTrue(StayTaskGenerator.Report(tasks, StayTaskType.Bath));
            Assert.IsTrue(bath.IsDone);

            Assert.IsFalse(StayTaskGenerator.Report(tasks, StayTaskType.Bath),
                "Une tâche déjà finie ne se termine pas deux fois.");
        }

        [Test]
        public void Tout_finir_termine_le_sejour()
        {
            var tasks = StayTaskGenerator.Generate(_breed, Background(), 1f);

            Assert.IsFalse(StayTaskGenerator.AllDone(tasks));

            for (var pass = 0; pass < 20; pass++)
            {
                foreach (StayTaskType type in System.Enum.GetValues(typeof(StayTaskType)))
                {
                    StayTaskGenerator.Report(tasks, type);
                }
            }

            Assert.IsTrue(StayTaskGenerator.AllDone(tasks));
            Assert.AreEqual(1f, StayTaskGenerator.GetCompletion(tasks), 0.0001f);
        }

        [Test]
        public void La_progression_compte_les_occurrences_pas_les_lignes()
        {
            var tasks = StayTaskGenerator.Generate(_breed, Background(), 2f);

            Assert.AreEqual(0f, StayTaskGenerator.GetCompletion(tasks), 0.0001f);

            StayTaskGenerator.Report(tasks, StayTaskType.Feed);

            var completion = StayTaskGenerator.GetCompletion(tasks);
            Assert.Greater(completion, 0f);
            Assert.Less(completion, 0.2f, "Un repas ne doit pas remplir un cinquième de la barre.");
        }

        [Test]
        public void Le_travail_monte_proportionnellement_a_la_duree()
        {
            // C'est le correctif de D-009 : si le travail ne montait pas avec les jours,
            // accepter un long séjour rapporterait plus pour le même effort.
            var deux = StayTaskGenerator.GetTotalWork(StayTaskGenerator.Generate(_breed, Background(), 2f));
            var cinq = StayTaskGenerator.GetTotalWork(StayTaskGenerator.Generate(_breed, Background(), 5f));

            var ratio = (float)cinq / deux;

            Assert.Greater(ratio, 1.8f, $"Cinq jours doivent demander bien plus de travail que deux ({deux} contre {cinq}).");
            Assert.Less(ratio, 3.2f, "Mais pas de façon disproportionnée non plus.");
        }

        [Test]
        public void Le_paiement_par_unite_de_travail_reste_stable()
        {
            // Le tarif vaut « jours × satisfaction ». Pour qu'aucune durée ne soit
            // abusivement rentable, le travail par jour doit rester à peu près constant.
            var parJour = new List<float>();

            foreach (var days in new[] { 2f, 3f, 5f })
            {
                var work = StayTaskGenerator.GetTotalWork(StayTaskGenerator.Generate(_breed, Background(), days));
                parJour.Add(work / days);
            }

            var min = Mathf.Min(parJour[0], Mathf.Min(parJour[1], parJour[2]));
            var max = Mathf.Max(parJour[0], Mathf.Max(parJour[1], parJour[2]));

            Assert.Less(max / min, 1.4f,
                $"Le travail par jour varie trop : {min:0.0} à {max:0.0} tâches par jour.");
        }
    }
}
