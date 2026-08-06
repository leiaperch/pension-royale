using System;
using NUnit.Framework;
using PensionRoyale.Dogs;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>
    /// Vérifications du ticket J1-06. Le critère central du ticket est qu'une absence
    /// prolongée ne doit jamais ruiner la pension : c'est le premier test ci-dessous.
    /// </summary>
    public class NeedDecayTests
    {
        private NeedSettings _settings;
        private BreedDefinition _breed;
        private static readonly DateTime Start = new DateTime(2026, 8, 6, 12, 0, 0, DateTimeKind.Utc);

        [SetUp]
        public void SetUp()
        {
            _settings = ScriptableObject.CreateInstance<NeedSettings>();
            _breed = ScriptableObject.CreateInstance<BreedDefinition>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_settings);
            UnityEngine.Object.DestroyImmediate(_breed);
        }

        private DogInstance NewDog()
        {
            var dog = new DogInstance(_breed, "Testeur", 0, DogStatus.Guest);
            dog.LastEvaluatedUtc = Start;
            return dog;
        }

        [Test]
        public void Trois_jours_d_absence_ne_descendent_aucune_jauge_sous_le_plancher()
        {
            var dog = NewDog();

            NeedDecay.Evaluate(dog, _breed, _settings, Start.AddDays(3));

            foreach (NeedType need in Enum.GetValues(typeof(NeedType)))
            {
                Assert.GreaterOrEqual(dog.GetNeed(need), _settings.Floor,
                    $"Le besoin {need} est passé sous le plancher après trois jours.");
            }
        }

        [Test]
        public void Une_semaine_n_est_pas_pire_que_le_plafond_de_rattrapage()
        {
            var apresPlafond = NewDog();
            NeedDecay.Evaluate(apresPlafond, _breed, _settings, Start.AddHours(_settings.MaxCatchUpHours));

            var apresUneSemaine = NewDog();
            NeedDecay.Evaluate(apresUneSemaine, _breed, _settings, Start.AddDays(7));

            foreach (NeedType need in Enum.GetValues(typeof(NeedType)))
            {
                Assert.AreEqual(apresPlafond.GetNeed(need), apresUneSemaine.GetNeed(need), 0.0001f,
                    $"Au-delà du plafond de rattrapage, {need} ne doit plus se dégrader.");
            }
        }

        [Test]
        public void Le_temps_ecoule_en_une_fois_equivaut_au_temps_ecoule_par_petits_pas()
        {
            // C'est ce qui garantit qu'il n'y a bien qu'une seule mécanique : jouer
            // deux heures d'affilée doit donner le même résultat que revenir deux
            // heures plus tard.
            var enUneFois = NewDog();
            NeedDecay.Evaluate(enUneFois, _breed, _settings, Start.AddHours(2));

            var parPetitsPas = NewDog();
            for (var i = 1; i <= 120; i++)
            {
                NeedDecay.Evaluate(parPetitsPas, _breed, _settings, Start.AddMinutes(i));
            }

            foreach (NeedType need in Enum.GetValues(typeof(NeedType)))
            {
                Assert.AreEqual(enUneFois.GetNeed(need), parPetitsPas.GetNeed(need), 0.001f,
                    $"Les deux chemins divergent sur {need}.");
            }
        }

        [Test]
        public void Une_horloge_qui_recule_ne_rend_pas_de_besoins()
        {
            var dog = NewDog();
            NeedDecay.Evaluate(dog, _breed, _settings, Start.AddHours(4));

            var apresDegradation = dog.GetNeed(NeedType.Hunger);
            NeedDecay.Evaluate(dog, _breed, _settings, Start.AddHours(1));

            Assert.AreEqual(apresDegradation, dog.GetNeed(NeedType.Hunger), 0.0001f,
                "Reculer l'horloge ne doit jamais restaurer un besoin.");
        }

        [Test]
        public void Le_tableau_de_besoins_se_remet_a_niveau_pour_les_anciennes_sauvegardes()
        {
            var json = "{\"id\":\"x\",\"breedId\":\"husky\",\"displayName\":\"Vieux\"," +
                       "\"coatIndex\":0,\"status\":0,\"affinity\":0,\"needs\":[0.5,0.5]}";

            var dog = JsonUtility.FromJson<DogInstance>(json);

            Assert.DoesNotThrow(() => dog.GetNeed(NeedType.Grooming),
                "Une sauvegarde avec moins de besoins que l'énumération doit se relire.");
            Assert.AreEqual(0.5f, dog.GetNeed(NeedType.Cleanliness), 0.0001f,
                "Les valeurs déjà présentes doivent être conservées.");
        }
    }
}
