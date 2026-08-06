using System.Collections.Generic;
using NUnit.Framework;
using PensionRoyale.Dogs;

namespace PensionRoyale.Tests
{
    /// <summary>Vérifications du ticket J2-01 : qui va avec qui.</summary>
    public class CompatibilityTests
    {
        private static DogCompatibility.Profile Dog(float energy, float sociability, float dominance,
            DogSize size = DogSize.Medium, params TraitEffect[] effects)
        {
            var traits = new List<TraitData>();

            foreach (var effect in effects)
            {
                traits.Add(new TraitData("t" + effect, "fragment", new string[0], new string[0],
                    new NeedModifier[0], effect));
            }

            return new DogCompatibility.Profile
            {
                temperament = new Temperament(energy, sociability, dominance),
                size = size,
                background = new DogBackground(traits, "texte")
            };
        }

        [Test]
        public void La_relation_est_symetrique()
        {
            // Si elle ne l'était pas, l'ordre de dépôt dans la zone de jeu changerait le
            // résultat, ce qui serait incompréhensible pour la joueuse.
            var a = Dog(0.9f, 0.3f, 0.8f, DogSize.Large);
            var b = Dog(0.2f, 0.9f, 0.2f, DogSize.Small);

            Assert.AreEqual(DogCompatibility.Evaluate(a, b).score,
                DogCompatibility.Evaluate(b, a).score, 0.0001f);
        }

        [Test]
        public void Deux_meneurs_se_chamaillent()
        {
            var a = Dog(0.5f, 0.7f, 0.9f);
            var b = Dog(0.5f, 0.7f, 0.9f);

            Assert.AreEqual(CompatibilityLevel.Chamaillerie, DogCompatibility.Evaluate(a, b).Level);
        }

        [Test]
        public void Un_meneur_et_un_suiveur_cohabitent()
        {
            var meneur = Dog(0.5f, 0.7f, 0.9f);
            var suiveur = Dog(0.5f, 0.7f, 0.2f);

            Assert.AreNotEqual(CompatibilityLevel.Chamaillerie,
                DogCompatibility.Evaluate(meneur, suiveur).Level);
        }

        [Test]
        public void Un_chien_solitaire_gache_n_importe_quelle_paire()
        {
            var solitaire = Dog(0.5f, 0.1f, 0.4f);
            var adorable = Dog(0.5f, 1f, 0.3f);

            var result = DogCompatibility.Evaluate(solitaire, adorable);

            Assert.IsFalse(result.IsGood);
            Assert.IsTrue(result.reason.Contains("tranquille"));
        }

        [Test]
        public void Un_pantouflard_et_une_pile_electrique_s_agacent()
        {
            var calme = Dog(0.1f, 0.8f, 0.3f);
            var pile = Dog(0.95f, 0.8f, 0.3f);

            var result = DogCompatibility.Evaluate(calme, pile);

            Assert.Less(result.score, DogCompatibility.Evaluate(calme, Dog(0.2f, 0.8f, 0.3f)).score);
        }

        [Test]
        public void Un_petit_craintif_a_peur_d_un_grand()
        {
            var craintif = Dog(0.5f, 0.7f, 0.2f, DogSize.Small);
            var grand = Dog(0.5f, 0.7f, 0.5f, DogSize.Large);
            var petit = Dog(0.5f, 0.7f, 0.5f, DogSize.Small);

            Assert.Less(DogCompatibility.Evaluate(craintif, grand).score,
                DogCompatibility.Evaluate(craintif, petit).score);
        }

        [Test]
        public void Deux_chiens_qui_detestent_la_solitude_se_sauvent_mutuellement()
        {
            var a = Dog(0.5f, 0.7f, 0.3f, DogSize.Medium, TraitEffect.HatesSolitude);
            var b = Dog(0.5f, 0.7f, 0.3f, DogSize.Medium, TraitEffect.HatesSolitude);

            var result = DogCompatibility.Evaluate(a, b);

            Assert.AreEqual(CompatibilityLevel.Amis, result.Level);
            Assert.IsTrue(result.reason.Contains("seul"));
        }

        [Test]
        public void Un_groupe_est_juge_sur_sa_pire_paire()
        {
            var sages = new List<DogCompatibility.Profile>
            {
                Dog(0.5f, 0.8f, 0.3f),
                Dog(0.5f, 0.8f, 0.3f),
                Dog(0.5f, 0.8f, 0.3f)
            };

            Assert.AreNotEqual(CompatibilityLevel.Chamaillerie,
                DogCompatibility.EvaluateGroup(sages).Level);

            // Un seul fauteur de troubles suffit à gâcher la récréation.
            sages.Add(Dog(0.5f, 0.05f, 0.95f));

            Assert.AreEqual(CompatibilityLevel.Chamaillerie,
                DogCompatibility.EvaluateGroup(sages).Level);
        }

        [Test]
        public void Un_groupe_de_moins_de_deux_ne_pose_pas_de_probleme()
        {
            Assert.AreEqual(CompatibilityLevel.Indifference,
                DogCompatibility.EvaluateGroup(new List<DogCompatibility.Profile>()).Level);
        }

        [Test]
        public void Le_meilleur_compagnon_est_bien_le_plus_compatible()
        {
            var solitaire = Dog(0.5f, 0.7f, 0.3f, DogSize.Medium, TraitEffect.HatesSolitude);

            var candidats = new List<DogCompatibility.Profile>
            {
                Dog(0.95f, 0.1f, 0.95f, DogSize.Large),
                Dog(0.5f, 0.7f, 0.3f, DogSize.Medium, TraitEffect.HatesSolitude),
                Dog(0.5f, 0.5f, 0.5f)
            };

            Assert.AreEqual(1, DogCompatibility.FindBestCompanion(solitaire, candidats));
        }

        [Test]
        public void Chaque_verdict_porte_une_explication()
        {
            for (var i = 0; i <= 10; i++)
            {
                var value = i / 10f;
                var result = DogCompatibility.Evaluate(Dog(value, value, value), Dog(1f - value, value, value));

                Assert.IsNotEmpty(result.reason, "L'interface doit toujours pouvoir dire pourquoi.");
            }
        }
    }
}
