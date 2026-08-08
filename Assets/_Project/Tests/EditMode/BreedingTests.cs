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
    /// L'élevage, GDD §4.6. Ce qui compte ici n'est pas qu'un chiot naisse, c'est que
    /// **la même portée redonne les mêmes chiots** : sans ça, fermer et rouvrir
    /// l'application relancerait les dés jusqu'à obtenir la robe voulue, et toute la
    /// génétique ne vaudrait plus rien.
    /// </summary>
    public class BreedingTests
    {
        private readonly List<UnityEngine.Object> _assets = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _assets)
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }

            _assets.Clear();
        }

        private BreedDefinition Breed(string id, DogSize size = DogSize.Medium)
        {
            var breed = ScriptableObject.CreateInstance<BreedDefinition>();
            _assets.Add(breed);

            var so = new SerializedObject(breed);
            so.FindProperty("breedId").stringValue = id;
            so.FindProperty("displayName").stringValue = id;
            so.FindProperty("size").enumValueIndex = (int)size;
            so.ApplyModifiedPropertiesWithoutUndo();
            return breed;
        }

        private static DogCompatibility.Profile Profile(float energy, float social, float dominance)
        {
            return new DogCompatibility.Profile
            {
                temperament = new Temperament(energy, social, dominance),
                size = DogSize.Medium,
                background = null
            };
        }

        /// <summary>Un couple qui remplit toutes les conditions du GDD.</summary>
        private (DogInstance mother, DogInstance father) Couple(BreedDefinition breed)
        {
            DogInstance female = null;
            DogInstance male = null;

            // Le sexe vient de l'identifiant : on tire jusqu'à en avoir un de chaque.
            for (var i = 0; i < 200 && (female == null || male == null); i++)
            {
                var dog = new DogInstance(breed, $"Chien {i}", 0, DogStatus.Resident);
                dog.AddAffinity(1f);

                if (dog.Sex == DogSex.Femelle)
                {
                    female ??= dog;
                }
                else
                {
                    male ??= dog;
                }
            }

            Assert.IsNotNull(female, "Aucune femelle tirée en 200 essais.");
            Assert.IsNotNull(male, "Aucun mâle tiré en 200 essais.");
            return (female, male);
        }

        // ------------------------------------------------------------------ règles

        [Test]
        public void Deux_chiens_du_meme_sexe_ne_font_pas_de_portee()
        {
            var breed = Breed("husky");
            var (mother, _) = Couple(breed);

            // Une seconde femelle, obtenue en cherchant le même sexe.
            DogInstance other = null;

            for (var i = 0; i < 200 && other == null; i++)
            {
                var dog = new DogInstance(breed, $"Autre {i}", 0, DogStatus.Resident);
                dog.AddAffinity(1f);

                if (dog.Sex == mother.Sex)
                {
                    other = dog;
                }
            }

            var profile = Profile(0.5f, 0.5f, 0.3f);

            Assert.AreEqual(PairingResult.MemeSexe,
                BreedingRules.CanPair(mother, other, profile, profile));
        }

        [Test]
        public void Un_pensionnaire_ne_fait_pas_de_portee()
        {
            var breed = Breed("husky");
            var (mother, father) = Couple(breed);

            var guest = new DogInstance(breed, "De passage", 0, DogStatus.Guest);
            guest.AddAffinity(1f);

            var profile = Profile(0.5f, 0.5f, 0.3f);

            Assert.AreEqual(PairingResult.PasResidents,
                BreedingRules.CanPair(mother, guest, profile, profile),
                "Un pensionnaire repart chez lui : lui faire une portée serait cruel.");
        }

        [Test]
        public void Sans_affinite_suffisante_la_portee_est_refusee()
        {
            var breed = Breed("husky");
            var (mother, father) = Couple(breed);

            var timide = new DogInstance(breed, "Timide", 0, DogStatus.Resident);

            // Juste en dessous du seuil, pour vérifier que c'est bien lui qui tranche.
            timide.AddAffinity(BreedingRules.MinAffinity - 0.01f);

            var profile = Profile(0.5f, 0.5f, 0.3f);
            var result = BreedingRules.CanPair(mother, timide, profile, profile);

            Assert.IsTrue(result == PairingResult.AffiniteInsuffisante
                          || result == PairingResult.MemeSexe,
                $"Attendu un refus lié à l'affinité ou au sexe, obtenu {result}.");
        }

        [Test]
        public void Une_portee_en_cours_empeche_la_suivante()
        {
            var breed = Breed("husky");
            var (mother, father) = Couple(breed);
            var profile = Profile(0.5f, 0.5f, 0.3f);

            Assert.AreEqual(PairingResult.DejaEngage,
                BreedingRules.CanPair(mother, father, profile, profile, alreadyEngaged: true));
        }

        [Test]
        public void Chaque_refus_a_une_explication()
        {
            foreach (PairingResult value in Enum.GetValues(typeof(PairingResult)))
            {
                if (value == PairingResult.Ok)
                {
                    continue;
                }

                Assert.IsNotEmpty(BreedingRules.Explain(value),
                    $"Le refus {value} doit se dire en clair, pas se griser.");
            }
        }

        // -------------------------------------------------------------- génétique

        [Test]
        public void La_meme_portee_redonne_exactement_les_memes_chiots()
        {
            var breed = Breed("husky");
            var (mother, father) = Couple(breed);

            const int seed = 4242;
            var size = PuppyFactory.LitterSize(seed);

            for (var i = 0; i < size; i++)
            {
                var first = PuppyFactory.Create(mother, father, breed, seed, i, "Test");
                var second = PuppyFactory.Create(mother, father, breed, seed, i, "Test");

                Assert.AreEqual(first.CoatDominant, second.CoatDominant,
                    "Recharger une partie ne doit pas relancer les dés de la robe.");
                Assert.AreEqual(first.CoatRecessive, second.CoatRecessive);
            }
        }

        [Test]
        public void La_taille_d_une_portee_reste_dans_les_bornes()
        {
            for (var seed = 0; seed < 200; seed++)
            {
                var size = PuppyFactory.LitterSize(seed);

                Assert.GreaterOrEqual(size, PuppyFactory.MinLitter);
                Assert.LessOrEqual(size, PuppyFactory.MaxLitter);
            }
        }

        [Test]
        public void Un_chiot_ne_porte_que_des_genes_de_ses_parents()
        {
            var breed = Breed("husky");
            var (mother, father) = Couple(breed);

            mother.SetCoatGenes(1, 2);
            father.SetCoatGenes(3, 4);

            var allowed = new[] { 1, 2, 3, 4 };

            for (var seed = 0; seed < 60; seed++)
            {
                var puppy = PuppyFactory.Create(mother, father, breed, seed, 0, "Test");

                CollectionAssert.Contains(allowed, puppy.CoatDominant);
                CollectionAssert.Contains(allowed, puppy.CoatRecessive);
            }
        }

        /// <summary>
        /// Le cœur de la génétique du GDD §4.6, et ce qui manquait : deux porteurs d'une
        /// robe cachée la sortent **une fois sur quatre**, pas une sur deux.
        ///
        /// La première version tirait au sort lequel des deux gènes s'exprimait, ce qui ne
        /// faisait aucune dominance : mesuré à 50/50 sur 20 000 graines. Avec une vraie
        /// dominance, obtenir la robe rare demande de s'y reprendre, et c'est exactement ce
        /// qui rend « je veux un chiot noir » intéressant.
        /// </summary>
        [Test]
        public void Deux_porteurs_sortent_la_robe_cachee_une_fois_sur_quatre()
        {
            var breed = Breed("husky");
            var (mother, father) = Couple(breed);

            // Robe 0 dominante affichée, robe 1 cachée chez les deux parents.
            mother.SetCoatGenes(0, 1);
            father.SetCoatGenes(0, 1);

            var cachee = 0;
            const int tirages = 4000;

            for (var seed = 0; seed < tirages; seed++)
            {
                if (PuppyFactory.Create(mother, father, breed, seed, 0, "Test").CoatIndex == 1)
                {
                    cachee++;
                }
            }

            var part = cachee / (float)tirages;

            Assert.AreEqual(0.25f, part, 0.03f,
                $"Attendu un quart de robes cachées, obtenu {part:P1}. Sans dominance " +
                $"réelle on tombe à la moitié, et la robe rare n'a plus rien de rare.");
        }

        [Test]
        public void Le_gene_dominant_est_celui_qui_se_voit()
        {
            var breed = Breed("husky");
            var (mother, father) = Couple(breed);

            mother.SetCoatGenes(2, 2);
            father.SetCoatGenes(0, 0);

            // Un seul gène possible de chaque côté : le résultat est certain.
            var puppy = PuppyFactory.Create(mother, father, breed, 7, 0, "Test");

            Assert.AreEqual(0, puppy.CoatIndex, "La robe la plus dominante s'exprime.");
            Assert.AreEqual(2, puppy.CoatRecessive, "L'autre voyage sans se voir.");
        }

        [Test]
        public void Une_robe_recessive_peut_sauter_une_generation()
        {
            var breed = Breed("husky");
            var (mother, father) = Couple(breed);

            // Deux parents qui affichent la même robe mais cachent chacun une autre.
            mother.SetCoatGenes(0, 7);
            father.SetCoatGenes(0, 7);

            var cache = false;

            for (var seed = 0; seed < 200 && !cache; seed++)
            {
                cache = PuppyFactory.Create(mother, father, breed, seed, 0, "Test").CoatDominant == 7;
            }

            Assert.IsTrue(cache,
                "Deux parents porteurs doivent finir par sortir la robe cachée : c'est " +
                "toute la raison d'avoir deux gènes plutôt qu'un.");
        }

        [Test]
        public void Le_temperament_d_un_chiot_tient_de_ses_deux_parents()
        {
            var calme = new Temperament(0.1f, 0.5f, 0.5f);
            var vif = new Temperament(0.9f, 0.5f, 0.5f);

            for (var seed = 0; seed < 40; seed++)
            {
                var puppy = PuppyFactory.Inherit(calme, vif, seed, 0);

                // Moyenne 0,5, dérive bornée : jamais aussi extrême qu'un parent.
                Assert.Greater(puppy.energy, 0.2f);
                Assert.Less(puppy.energy, 0.8f);
            }
        }

        // ---------------------------------------------------------------- portée

        [Test]
        public void Une_portee_attend_son_echeance_et_pas_un_compteur()
        {
            var start = new DateTime(2026, 8, 8, 12, 0, 0, DateTimeKind.Utc);
            var litter = new Litter("mere", "pere", start.AddHours(18), 1);

            Assert.IsFalse(litter.IsReady(start));
            Assert.IsFalse(litter.IsReady(start.AddHours(17)));
            Assert.IsTrue(litter.IsReady(start.AddHours(18)));

            Assert.AreEqual(TimeSpan.Zero, litter.Remaining(start.AddHours(30)),
                "Le temps restant ne devient jamais négatif.");
        }

        [Test]
        public void Hater_une_portee_ne_peut_que_la_rapprocher()
        {
            var start = new DateTime(2026, 8, 8, 12, 0, 0, DateTimeKind.Utc);
            var litter = new Litter("mere", "pere", start.AddHours(18), 1);

            litter.Hasten(TimeSpan.FromHours(-6));
            Assert.AreEqual(start.AddHours(18), litter.DueUtc,
                "Un décalage négatif rallongerait la portée : il est ignoré.");

            litter.Hasten(TimeSpan.FromHours(6));
            Assert.AreEqual(start.AddHours(12), litter.DueUtc);
        }
    }
}
