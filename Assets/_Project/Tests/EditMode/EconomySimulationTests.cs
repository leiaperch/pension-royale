using System;
using System.Collections.Generic;
using NUnit.Framework;
using PensionRoyale.Balancing;
using PensionRoyale.Dogs;
using PensionRoyale.Rooms;
using PensionRoyale.Shop;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>
    /// Contrôle de la courbe économique, préparation du ticket J4-02.
    ///
    /// Ces tests ne disent pas si le jeu est amusant. Ils disent si la progression tient :
    /// ni joueuse bloquée sans un sou, ni catalogue entièrement acheté au bout de deux
    /// heures. Découvrir ça maintenant coûte un réglage, le découvrir après les écrans
    /// coûte une refonte.
    /// </summary>
    public class EconomySimulationTests
    {
        private readonly List<UnityEngine.Object> _assets = new List<UnityEngine.Object>();
        private static readonly DateTime Start = new DateTime(2026, 8, 6, 8, 0, 0, DateTimeKind.Utc);

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _assets)
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }

            _assets.Clear();
        }

        private T Make<T>() where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            _assets.Add(asset);
            return asset;
        }

        private BreedDefinition Breed(string id, DogSize size, int fee)
        {
            var breed = Make<BreedDefinition>();
            var so = new SerializedObject(breed);
            so.FindProperty("breedId").stringValue = id;
            so.FindProperty("size").enumValueIndex = (int)size;
            so.FindProperty("baseDailyFee").intValue = fee;
            so.ApplyModifiedPropertiesWithoutUndo();
            return breed;
        }

        private BreedDatabase Breeds()
        {
            var breeds = new[]
            {
                Breed("golden", DogSize.Large, 45),
                Breed("husky", DogSize.Large, 50),
                Breed("shiba", DogSize.Small, 55),
                Breed("dalmatien", DogSize.Medium, 60)
            };

            var database = Make<BreedDatabase>();
            var so = new SerializedObject(database);
            var list = so.FindProperty("breeds");
            list.arraySize = breeds.Length;

            for (var i = 0; i < breeds.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = breeds[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return database;
        }

        private RoomDefinition Room(string id, DogSize maxSize, int price)
        {
            var room = Make<RoomDefinition>();
            var so = new SerializedObject(room);
            so.FindProperty("roomId").stringValue = id;
            so.FindProperty("maxSize").enumValueIndex = (int)maxSize;
            so.FindProperty("capacity").intValue = 1;
            so.FindProperty("decorSlots").intValue = 4;
            so.FindProperty("unlockPrice").intValue = price;
            so.ApplyModifiedPropertiesWithoutUndo();
            return room;
        }

        private DecorItem Decor(string id, int price, int prestige)
        {
            var item = Make<DecorItem>();
            var so = new SerializedObject(item);
            so.FindProperty("itemId").stringValue = id;
            so.FindProperty("price").intValue = price;
            so.FindProperty("prestigeValue").intValue = prestige;
            so.FindProperty("source").enumValueIndex = (int)DecorSource.Boutique;
            so.ApplyModifiedPropertiesWithoutUndo();
            return item;
        }

        private EconomySimulator Simulator()
        {
            return new EconomySimulator(
                Breeds(), null, Make<NeedSettings>(),
                new[]
                {
                    Room("petite", DogSize.Small, 0),
                    Room("moyenne", DogSize.Medium, 0),
                    Room("grande", DogSize.Large, 250),
                    Room("suite", DogSize.Large, 900)
                },
                new[]
                {
                    Decor("gamelle", 45, 1), Decor("os", 55, 1), Decor("canard", 65, 1),
                    Decor("fontaine", 70, 1), Decor("tapis", 85, 2), Decor("panier_jouets", 90, 2),
                    Decor("panier", 120, 2), Decor("niche", 260, 4)
                });
        }

        [Test]
        public void Vingt_heures_de_jeu_attentif_font_progresser()
        {
            var report = Simulator().Run(20, PlayStyle.Attentive, Start);
            var fin = report[report.Count - 1];

            Assert.Greater(fin.dogsServed, 0, "Vingt heures doivent servir au moins un chien.");
            Assert.Greater(fin.totalEarned, 0);
            Assert.Greater(fin.roomsUnlocked, 2,
                "Une joueuse attentive doit pouvoir s'agrandir dans la journée.");

            Debug.Log(EconomySimulator.Report(report, "20 h, joueuse attentive"));
        }

        [Test]
        public void PROBLEME_CONNU_le_catalogue_entier_est_achete_en_vingt_heures()
        {
            // Ce test ne décrit pas une intention, il fige un **défaut mesuré**.
            // L'économie est trop généreuse : au bout de vingt heures il ne reste plus
            // rien à viser. Consigné comme entrée du ticket J4-02, voir D-009.
            //
            // Quand les prix seront revus, ce test échouera : c'est voulu. Il faudra le
            // remplacer par l'assertion d'intention (« il reste des objets à acheter »).
            var report = Simulator().Run(20, PlayStyle.Attentive, Start);

            Assert.AreEqual(8, report[report.Count - 1].decorOwned,
                "Si ce nombre a changé, l'équilibrage a bougé : mettre à jour la référence " +
                "et D-009 en connaissance de cause.");
        }

        [Test]
        public void Une_joueuse_distraite_progresse_moins_mais_n_est_jamais_bloquee()
        {
            var attentive = Simulator().Run(20, PlayStyle.Attentive, Start);
            var distraite = Simulator().Run(20, PlayStyle.Distraite, Start);

            var finAttentive = attentive[attentive.Count - 1];
            var finDistraite = distraite[distraite.Count - 1];

            Assert.Greater(finAttentive.totalEarned, finDistraite.totalEarned,
                "L'assiduité doit payer, sinon les soins ne servent à rien.");
            Assert.Greater(finDistraite.coins, 0,
                "Mais une joueuse distraite ne doit jamais se retrouver sans un sou.");
        }

        [Test]
        public void La_tresorerie_est_coherente_du_debut_a_la_fin()
        {
            // Rien ne doit apparaître ni disparaître : ce qui rentre moins ce qui sort
            // se retrouve dans la bourse. Une fuite ici serait invisible en jeu.
            var report = Simulator().Run(30, PlayStyle.Moyenne, Start);
            var fin = report[report.Count - 1];

            Assert.AreEqual(200 + fin.totalEarned - fin.totalSpent, fin.coins);
        }

        [Test]
        public void Deux_simulations_identiques_donnent_le_meme_rapport()
        {
            var a = Simulator().Run(15, PlayStyle.Moyenne, Start);
            var b = Simulator().Run(15, PlayStyle.Moyenne, Start);

            for (var i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].coins, b[i].coins, $"Divergence à l'heure {i}.");
                Assert.AreEqual(a[i].dogsServed, b[i].dogsServed);
            }
        }

        [Test]
        public void Le_prestige_monte_avec_les_decorations_posees()
        {
            var report = Simulator().Run(24, PlayStyle.Attentive, Start);

            Assert.Greater(report[report.Count - 1].prestige, 0,
                "Décorer doit faire monter le prestige, sinon dépenser n'a aucun effet visible.");
        }
    }
}
