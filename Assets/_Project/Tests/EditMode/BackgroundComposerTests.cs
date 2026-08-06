using System.Collections.Generic;
using NUnit.Framework;
using PensionRoyale.Dogs;

namespace PensionRoyale.Tests
{
    /// <summary>Vérifications du ticket J1-08 : le background décide des règles.</summary>
    public class BackgroundComposerTests
    {
        private static List<TraitData> Pool()
        {
            return new List<TraitData>
            {
                new TraitData("craintif", "il sursaute au moindre bruit",
                    new[] { "peureux" }, new[] { "casse-cou" },
                    new[] { new NeedModifier { need = NeedType.Cleanliness, decayMultiplier = 1.6f } },
                    TraitEffect.RefusesFirstBath),

                new TraitData("casse_cou", "il saute par-dessus tout ce qui dépasse",
                    new[] { "casse-cou" }, new[] { "peureux" },
                    new[] { new NeedModifier { need = NeedType.Play, decayMultiplier = 1.8f } },
                    TraitEffect.None),

                new TraitData("solitude", "il déteste rester seul",
                    new[] { "social" }, new string[0],
                    new NeedModifier[0], TraitEffect.HatesSolitude),

                new TraitData("aime_eau", "il adore l'eau",
                    new[] { "eau" }, new string[0],
                    new NeedModifier[0], TraitEffect.LovesWater),

                new TraitData("convalescent", "il sort tout juste de chez le vétérinaire",
                    new[] { "soin" }, new string[0],
                    new[] { new NeedModifier { need = NeedType.Grooming, decayMultiplier = 1.4f } },
                    TraitEffect.Convalescent)
            };
        }

        [Test]
        public void Deux_chiens_de_meme_graine_ont_le_meme_passe()
        {
            var a = BackgroundComposer.Compose(Pool(), 42, "Ravioli");
            var b = BackgroundComposer.Compose(Pool(), 42, "Ravioli");

            Assert.AreEqual(a.Text, b.Text, "Le tirage doit être déterministe.");
        }

        [Test]
        public void Deux_graines_differentes_donnent_des_chiens_differents()
        {
            var differences = 0;
            var reference = BackgroundComposer.Compose(Pool(), 1, "Gaufre").Text;

            for (var seed = 2; seed < 12; seed++)
            {
                if (BackgroundComposer.Compose(Pool(), seed, "Gaufre").Text != reference)
                {
                    differences++;
                }
            }

            Assert.Greater(differences, 5, "Dix graines doivent produire une vraie variété.");
        }

        [Test]
        public void Les_traits_incompatibles_ne_cohabitent_jamais()
        {
            // « Craintif » et « casse-cou » se rejettent : sur cent tirages, aucun ne
            // doit contenir les deux.
            for (var seed = 0; seed < 100; seed++)
            {
                var background = BackgroundComposer.Compose(Pool(), seed, "Test");
                var peureux = false;
                var casseCou = false;

                foreach (var trait in background.Traits)
                {
                    peureux |= trait.Id == "craintif";
                    casseCou |= trait.Id == "casse_cou";
                }

                Assert.IsFalse(peureux && casseCou, $"Graine {seed} : deux traits opposés retenus.");
            }
        }

        [Test]
        public void Le_nombre_de_traits_reste_dans_les_bornes()
        {
            for (var seed = 0; seed < 50; seed++)
            {
                var count = BackgroundComposer.Compose(Pool(), seed, "Test").Traits.Count;

                Assert.GreaterOrEqual(count, BackgroundComposer.MinTraits);
                Assert.LessOrEqual(count, BackgroundComposer.MaxTraits);
            }
        }

        [Test]
        public void Le_texte_commence_par_le_nom_du_chien_et_se_termine_par_un_point()
        {
            var background = BackgroundComposer.Compose(Pool(), 7, "Ravioli");

            Assert.IsTrue(background.Text.StartsWith("Ravioli"),
                $"Le texte doit nommer le chien, obtenu : « {background.Text} »");
            Assert.IsTrue(background.Text.EndsWith("."));
        }

        [Test]
        public void Les_effets_des_traits_retenus_sont_cumules()
        {
            var single = new List<TraitData>
            {
                new TraitData("a", "il adore l'eau", new string[0], new string[0],
                    new NeedModifier[0], TraitEffect.LovesWater),
                new TraitData("b", "il sort de chez le vétérinaire", new string[0], new string[0],
                    new NeedModifier[0], TraitEffect.Convalescent)
            };

            var background = BackgroundComposer.Compose(single, 3, "Test");

            Assert.IsTrue(background.Has(TraitEffect.LovesWater));
            Assert.IsTrue(background.Has(TraitEffect.Convalescent));
            Assert.IsFalse(background.Has(TraitEffect.Vocal));
        }

        [Test]
        public void Les_multiplicateurs_de_besoin_se_multiplient_entre_eux()
        {
            var pair = new List<TraitData>
            {
                new TraitData("a", "il se salit vite", new string[0], new string[0],
                    new[] { new NeedModifier { need = NeedType.Cleanliness, decayMultiplier = 2f } },
                    TraitEffect.None),
                new TraitData("b", "il se roule partout", new string[0], new string[0],
                    new[] { new NeedModifier { need = NeedType.Cleanliness, decayMultiplier = 1.5f } },
                    TraitEffect.None)
            };

            var background = BackgroundComposer.Compose(pair, 5, "Test");

            Assert.AreEqual(3f, background.GetDecayMultiplier(NeedType.Cleanliness), 0.0001f);
            Assert.AreEqual(1f, background.GetDecayMultiplier(NeedType.Play), 0.0001f,
                "Un besoin non modifié doit rester à 1.");
        }

        [Test]
        public void Une_table_vide_ne_plante_pas()
        {
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning,
                new System.Text.RegularExpressions.Regex("Table de traits vide"));

            var background = BackgroundComposer.Compose(new List<TraitData>(), 1, "Test");

            Assert.AreEqual(0, background.Traits.Count);
            Assert.AreEqual(string.Empty, background.Text);
        }
    }
}
