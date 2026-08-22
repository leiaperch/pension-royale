using System;
using System.Collections.Generic;
using NUnit.Framework;
using PensionRoyale.Breeding;
using PensionRoyale.Dogs;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>
    /// Les stades de croissance des chiots, backlog point 4 (GDD §4.6). Un chiot naissait
    /// adulte ; ce qui compte ici est que le stade se déduise de l'âge et de rien d'autre
    /// (voir <see cref="DogGrowth"/>), et qu'une sauvegarde sans date de naissance ne
    /// plante jamais.
    /// </summary>
    public class DogGrowthTests
    {
        private readonly List<UnityEngine.Object> _assets = new List<UnityEngine.Object>();
        private BreedDefinition _breed;
        private static readonly DateTime Start = new DateTime(2026, 8, 6, 12, 0, 0, DateTimeKind.Utc);

        [SetUp]
        public void SetUp()
        {
            _breed = ScriptableObject.CreateInstance<BreedDefinition>();
            _assets.Add(_breed);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _assets)
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }

            _assets.Clear();
        }

        /// <summary>
        /// Chiot 24 h, jeune 48 h de plus : des valeurs rondes qui ne collent à aucun
        /// des seuils testés, pour ne pas masquer une erreur d'inégalité stricte/large.
        /// </summary>
        private GrowthSettings NewSettings(float puppyHours = 24f, float youngHours = 48f,
            float puppyScale = 0.45f, float youngScale = 0.75f)
        {
            var settings = ScriptableObject.CreateInstance<GrowthSettings>();
            _assets.Add(settings);

            var so = new SerializedObject(settings);
            so.FindProperty("puppyDurationHours").floatValue = puppyHours;
            so.FindProperty("youngDurationHours").floatValue = youngHours;
            so.FindProperty("puppyScaleFactor").floatValue = puppyScale;
            so.FindProperty("youngScaleFactor").floatValue = youngScale;
            so.ApplyModifiedPropertiesWithoutUndo();
            return settings;
        }

        private DogInstance NewbornPuppy(DateTime birthUtc)
        {
            var dog = new DogInstance(_breed, "Chiot", 0, DogStatus.Resident);
            dog.SetBirthUtc(birthUtc);
            return dog;
        }

        [Test]
        public void Un_chiot_qui_vient_de_naitre_est_au_stade_chiot()
        {
            var settings = NewSettings();
            var dog = NewbornPuppy(Start);

            Assert.AreEqual(GrowthStage.Puppy, DogGrowth.GetStage(dog, settings, Start),
                "À l'instant zéro, un chiot doit se lire chiot.");
        }

        [Test]
        public void Le_chiot_passe_jeune_puis_adulte_aux_seuils_prevus()
        {
            var settings = NewSettings(puppyHours: 24f, youngHours: 48f);
            var dog = NewbornPuppy(Start);

            Assert.AreEqual(GrowthStage.Puppy, DogGrowth.GetStage(dog, settings, Start.AddHours(23)),
                "Juste avant le seuil, encore chiot.");

            Assert.AreEqual(GrowthStage.Young, DogGrowth.GetStage(dog, settings, Start.AddHours(24)),
                "Au seuil des 24 h, le chiot devient jeune.");

            Assert.AreEqual(GrowthStage.Young, DogGrowth.GetStage(dog, settings, Start.AddHours(71)),
                "Juste avant le second seuil (24 + 48 h), encore jeune.");

            Assert.AreEqual(GrowthStage.Adult, DogGrowth.GetStage(dog, settings, Start.AddHours(72)),
                "Au seuil des 72 h (24 + 48), le chien est adulte.");

            Assert.AreEqual(GrowthStage.Adult, DogGrowth.GetStage(dog, settings, Start.AddDays(30)),
                "Un chien reste adulte bien après le second seuil.");
        }

        [Test]
        public void Une_horloge_qui_recule_ne_rajeunit_pas_le_chien()
        {
            // Même choix que NeedDecay.Evaluate : une horloge reculée ne rend rien, elle
            // ne fait que ne pas vieillir davantage.
            var settings = NewSettings(puppyHours: 24f, youngHours: 48f);
            var dog = NewbornPuppy(Start.AddHours(1));

            Assert.AreEqual(GrowthStage.Puppy, DogGrowth.GetStage(dog, settings, Start),
                "Une naissance dans le futur par rapport à 'now' ne doit pas planter, " +
                "et reste au stade le plus jeune plutôt que de sauter à adulte.");
        }

        [Test]
        public void Une_sauvegarde_sans_date_de_naissance_retombe_sur_adulte()
        {
            // JSON d'un chien écrit avant l'ajout du champ birthUtcTicks : exactement le
            // scénario d'une sauvegarde ancienne rechargée après ce ticket.
            var json = "{\"id\":\"x\",\"breedId\":\"husky\",\"displayName\":\"Vieux\"," +
                       "\"coatIndex\":0,\"status\":1,\"affinity\":0,\"needs\":[0.5,0.5,0.5,0.5]}";

            var dog = JsonUtility.FromJson<DogInstance>(json);
            var settings = NewSettings();

            Assert.IsNull(dog.BirthUtc, "Sans le champ, la date de naissance doit rester inconnue.");
            Assert.AreEqual(GrowthStage.Adult, DogGrowth.GetStage(dog, settings, Start),
                "Un chien sans naissance connue doit se lire adulte, jamais planter ni " +
                "rester chiot pour toujours.");
        }

        [Test]
        public void Un_chien_achete_sans_naissance_suivie_est_deja_adulte()
        {
            // Le constructeur ordinaire (file d'attente, achat) ne pose jamais de date de
            // naissance : ce n'est pas un chiot élevé, il n'a pas à traverser de stades.
            var dog = new DogInstance(_breed, "Pensionnaire", 0, DogStatus.Guest);
            var settings = NewSettings();

            Assert.IsNull(dog.BirthUtc);
            Assert.AreEqual(GrowthStage.Adult, DogGrowth.GetStage(dog, settings, Start));
        }

        [Test]
        public void Sans_reglages_de_croissance_le_chien_est_toujours_adulte()
        {
            var dog = NewbornPuppy(Start);

            Assert.AreEqual(GrowthStage.Adult, DogGrowth.GetStage(dog, null, Start.AddMinutes(1)),
                "L'absence de GrowthSettings (scènes qui ne l'ont pas câblé) ne doit " +
                "jamais empêcher d'afficher un chien.");
        }

        [Test]
        public void L_echelle_croit_de_facon_monotone_avec_le_stade()
        {
            var settings = NewSettings(puppyHours: 24f, youngHours: 48f,
                puppyScale: 0.45f, youngScale: 0.75f);
            var dog = NewbornPuppy(Start);

            var puppyFactor = DogGrowth.GetScaleFactor(dog, settings, Start);
            var youngFactor = DogGrowth.GetScaleFactor(dog, settings, Start.AddHours(24));
            var adultFactor = DogGrowth.GetScaleFactor(dog, settings, Start.AddHours(72));

            Assert.Less(puppyFactor, youngFactor,
                "Un chiot doit rester visiblement plus petit qu'un jeune de la même race.");
            Assert.Less(youngFactor, adultFactor,
                "Un jeune doit rester visiblement plus petit qu'un adulte de la même race.");
            Assert.AreEqual(1f, adultFactor, 0.0001f,
                "Un adulte n'a aucun rabais : l'échelle affichée reste celle de la race.");
        }

        [Test]
        public void Un_chiot_ne_de_portee_recoit_bien_sa_date_de_naissance()
        {
            var mother = new DogInstance(_breed, "Mère", 0, DogStatus.Resident);
            var father = new DogInstance(_breed, "Père", 1, DogStatus.Resident);
            var settings = NewSettings();

            var puppy = PuppyFactory.Create(mother, father, _breed, 4242, 0, "Chiot", Start);

            Assert.AreEqual(Start, puppy.BirthUtc,
                "La fabrique doit dater le chiot avec l'échéance de portée fournie, " +
                "pas avec l'instant courant.");
            Assert.AreEqual(GrowthStage.Puppy, DogGrowth.GetStage(puppy, settings, Start),
                "Un chiot qui vient de naître via la fabrique doit se lire chiot, pas adulte.");
        }
    }
}
