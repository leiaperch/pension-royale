using NUnit.Framework;
using PensionRoyale.Dogs;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>Vérifications des tickets J1-01d (humeur) et J1-10 (gamelle).</summary>
    public class MoodAndFeedingTests
    {
        private BreedDefinition _breed;
        private FoodDefinition _croquettes;
        private FoodDefinition _steak;
        private FoodDefinition _sucre;

        [SetUp]
        public void SetUp()
        {
            _breed = ScriptableObject.CreateInstance<BreedDefinition>();
            var so = new SerializedObject(_breed);
            so.FindProperty("preferredFoodId").stringValue = "steak";
            so.FindProperty("forbiddenFoodId").stringValue = "sucre";
            so.ApplyModifiedPropertiesWithoutUndo();

            _croquettes = Food("croquettes", 0.5f);
            _steak = Food("steak", 0.5f);
            _sucre = Food("sucre", 0.5f);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_breed);
            Object.DestroyImmediate(_croquettes);
            Object.DestroyImmediate(_steak);
            Object.DestroyImmediate(_sucre);
        }

        private static FoodDefinition Food(string id, float satiation)
        {
            var food = ScriptableObject.CreateInstance<FoodDefinition>();
            var so = new SerializedObject(food);
            so.FindProperty("foodId").stringValue = id;
            so.FindProperty("displayName").stringValue = id;
            so.FindProperty("satiation").floatValue = satiation;
            so.ApplyModifiedPropertiesWithoutUndo();
            return food;
        }

        private DogInstance Dog(float needs)
        {
            var dog = new DogInstance(_breed, "Ravioli", 0, DogStatus.Guest);

            foreach (NeedType need in System.Enum.GetValues(typeof(NeedType)))
            {
                dog.SetNeed(need, needs);
            }

            return dog;
        }

        // -------------------------------------------------------------------- humeur

        [Test]
        public void Un_chien_qui_arrive_et_un_chien_comble_sont_distinguables()
        {
            // C'est le critère du ticket : la différence doit se voir sans texte ni jauge.
            var arrivant = DogMood.Compute(Dog(0.7f));
            var comble = DogMood.Compute(Dog(1f));

            Assert.Less(arrivant.value, comble.value);
            Assert.Greater(comble.Ears - arrivant.Ears, 0.1f, "Les oreilles doivent bouger visiblement.");
            Assert.Greater(comble.WagSpeed, arrivant.WagSpeed);
        }

        [Test]
        public void Un_seul_besoin_effondre_suffit_a_rendre_le_chien_malheureux()
        {
            // Nourri, brossé, propre, mais il n'a pas joué : ce n'est pas un chien
            // « aux trois quarts content ».
            var dog = Dog(1f);
            dog.SetNeed(NeedType.Play, 0.05f);

            Assert.AreEqual(MoodLevel.Anxieux, DogMood.Compute(dog).Level);
        }

        [Test]
        public void Les_trois_couches_racontent_la_meme_chose()
        {
            var triste = DogMood.Compute(Dog(0.1f));
            var ravi = DogMood.Compute(Dog(1f));

            Assert.Less(triste.Ears, 0.5f);
            Assert.Less(triste.Tail, 0.5f);
            Assert.Less(triste.Head, 0f);

            Assert.Greater(ravi.Ears, 0.5f);
            Assert.Greater(ravi.Tail, 0.5f);
            Assert.Greater(ravi.Head, 0f);
        }

        [Test]
        public void La_queue_ne_bat_pas_quand_le_chien_va_mal()
        {
            Assert.AreEqual(0f, DogMood.Compute(Dog(0.2f)).WagSpeed, 0.0001f);
        }

        [Test]
        public void L_affinite_adoucit_l_humeur()
        {
            var inconnu = Dog(0.5f);
            var attache = Dog(0.5f);
            attache.AddAffinity(1f);

            Assert.Greater(DogMood.Compute(attache).value, DogMood.Compute(inconnu).value,
                "Un chien attaché supporte mieux un besoin en retard.");
        }

        // ------------------------------------------------------------------- gamelle

        [Test]
        public void La_nourriture_preferee_rapporte_de_l_affinite_et_rassasie_mieux()
        {
            var dog = Dog(0.2f);
            var outcome = Feeding.Serve(dog, _breed, _steak);

            Assert.Greater(outcome.affinityDelta, 0f);
            Assert.Greater(outcome.hungerGained, _steak.Satiation, "La préférée rassasie davantage.");
            Assert.IsTrue(outcome.message.Contains("adore"));
        }

        [Test]
        public void Une_nourriture_neutre_nourrit_sans_rien_de_plus()
        {
            var dog = Dog(0.2f);
            var outcome = Feeding.Serve(dog, _breed, _croquettes);

            Assert.AreEqual(0f, outcome.affinityDelta, 0.0001f);
            Assert.AreEqual(_croquettes.Satiation, outcome.hungerGained, 0.0001f);
            Assert.AreEqual(0f, outcome.satisfactionPenalty, 0.0001f);
        }

        [Test]
        public void Une_nourriture_interdite_coute_de_la_satisfaction_mais_n_est_pas_bloquee()
        {
            var dog = Dog(0.2f);
            var outcome = Feeding.Serve(dog, _breed, _sucre);

            Assert.IsFalse(outcome.refused, "Le geste passe, sinon on ne comprend pas ce qu'on a mal fait.");
            Assert.Greater(outcome.satisfactionPenalty, 0f);
            Assert.Less(outcome.affinityDelta, 0f);
            Assert.Less(outcome.hungerGained, _sucre.Satiation, "Il n'en profite pas vraiment.");
        }

        [Test]
        public void La_faim_ne_deborde_pas_au_dessus_du_maximum()
        {
            var dog = Dog(0.95f);
            Feeding.Serve(dog, _breed, _steak);

            Assert.LessOrEqual(dog.GetNeed(NeedType.Hunger), 1f);
        }
    }
}
