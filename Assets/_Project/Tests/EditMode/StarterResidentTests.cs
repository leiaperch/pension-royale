using System;
using System.Collections.Generic;
using NUnit.Framework;
using PensionRoyale.Arrivals;
using PensionRoyale.Dogs;
using PensionRoyale.Rooms;
using PensionRoyale.Saves;
using PensionRoyale.Shop;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>
    /// Le chien de la joueuse, résident dès la toute première partie (GDD §2).
    /// PensionGame.EnsureStarterResident est le pendant de EnsureFirstArrival, mais pour
    /// le chenil : sans lui, la joueuse ouvre le jeu et son propre chien n'existe nulle
    /// part.
    /// </summary>
    public class StarterResidentTests
    {
        private readonly List<UnityEngine.Object> _assets = new List<UnityEngine.Object>();
        private static readonly DateTime Start = new DateTime(2026, 8, 6, 9, 0, 0, DateTimeKind.Utc);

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

        private BreedDefinition Breed(string id, DogSize size, int prestigeRequired)
        {
            var breed = Make<BreedDefinition>();
            var so = new SerializedObject(breed);
            so.FindProperty("breedId").stringValue = id;
            so.FindProperty("displayName").stringValue = id;
            so.FindProperty("size").enumValueIndex = (int)size;
            so.FindProperty("baseDailyFee").intValue = 40;
            so.FindProperty("prestigeRequired").intValue = prestigeRequired;
            so.ApplyModifiedPropertiesWithoutUndo();
            return breed;
        }

        private BreedDatabase Database(params BreedDefinition[] breeds)
        {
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

        private RoomDefinition Room(string id, RoomKind kind, DogSize maxSize, int capacity)
        {
            var room = Make<RoomDefinition>();
            var so = new SerializedObject(room);
            so.FindProperty("roomId").stringValue = id;
            so.FindProperty("roomKind").enumValueIndex = (int)kind;
            so.FindProperty("maxSize").enumValueIndex = (int)maxSize;
            so.FindProperty("capacity").intValue = capacity;
            so.FindProperty("decorSlots").intValue = 3;
            so.FindProperty("unlockPrice").intValue = 0;
            so.FindProperty("prestigeRequired").intValue = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
            return room;
        }

        /// <summary>
        /// Chenil de capacité 2, exactement comme chenil_01 : débloqué dès le départ, une
        /// place pour le chien de la joueuse, une autre pour la première adoption.
        /// </summary>
        private PensionGame NewGame()
        {
            var rooms = new List<RoomDefinition>
            {
                Room("chambre_accueil", RoomKind.Pension, DogSize.Large, 1),
                Room("chenil_01", RoomKind.Chenil, DogSize.Large, 2)
            };

            return new PensionGame(
                new SaveGame(),
                Database(Breed("golden_retriever", DogSize.Large, 0)),
                null,
                Make<NeedSettings>(),
                rooms,
                new DecorItem[0]);
        }

        [Test]
        public void Une_partie_neuve_contient_exactement_un_resident_deja_au_chenil()
        {
            var game = NewGame();

            game.EnsureStarterResident(Start);

            var residents = 0;
            DogInstance starter = null;

            foreach (var dog in game.Save.Dogs)
            {
                if (dog.Status == DogStatus.Resident)
                {
                    residents++;
                    starter = dog;
                }
            }

            Assert.AreEqual(1, residents, "Une partie neuve démarre avec un seul résident : le chien de la joueuse.");
            Assert.IsNotNull(starter);
            Assert.AreEqual("chenil_01", game.Rooms.FindRoomOf(starter.Id),
                "Le chien de départ doit déjà être installé dans une chambre de chenil.");
        }

        [Test]
        public void Appeler_EnsureStarterResident_dix_fois_de_suite_n_en_cree_qu_un_seul()
        {
            var game = NewGame();

            for (var i = 0; i < 10; i++)
            {
                game.EnsureStarterResident(Start.AddMinutes(i));
            }

            var residents = 0;

            foreach (var dog in game.Save.Dogs)
            {
                if (dog.Status == DogStatus.Resident)
                {
                    residents++;
                }
            }

            Assert.AreEqual(1, residents, "La méthode doit être idempotente, appelable à chaque démarrage.");
        }

        [Test]
        public void Si_la_joueuse_a_deja_un_resident_rien_n_est_cree()
        {
            var game = NewGame();
            game.Breeds.TryGet("golden_retriever", out var breed);

            // Le chien de la joueuse a déjà été adopté ou déplacé, peu importe l'origine :
            // la méthode ne doit jamais en ajouter un second.
            var dejaLa = new DogInstance(breed, "Nougat", 0, DogStatus.Resident);
            game.Save.Dogs.Add(dejaLa);
            game.Rooms.Place("chenil_01", dejaLa.Id, breed.Size, DogStatus.Resident);

            game.EnsureStarterResident(Start);

            Assert.AreEqual(1, game.Save.Dogs.Count, "Aucun chien supplémentaire ne doit apparaître.");
            Assert.AreSame(dejaLa, game.Save.Dogs[0]);
        }

        [Test]
        public void Le_tresor_de_depart_est_inchange_par_la_presence_du_resident()
        {
            var game = NewGame();
            var coinsAvant = game.Wallet.Coins;

            game.EnsureStarterResident(Start);

            Assert.AreEqual(coinsAvant, game.Wallet.Coins,
                "Le chien de la joueuse ne coûte rien et ne rapporte rien à l'installation.");
        }

        [Test]
        public void Le_resident_de_depart_n_a_pas_de_sejour_associe()
        {
            var game = NewGame();

            game.EnsureStarterResident(Start);

            DogInstance starter = null;

            foreach (var dog in game.Save.Dogs)
            {
                if (dog.Status == DogStatus.Resident)
                {
                    starter = dog;
                }
            }

            Assert.IsNotNull(starter);
            Assert.IsNull(game.Save.FindStay(starter.Id), "Un résident n'a jamais de séjour, encore moins celui de départ.");
        }

        [Test]
        public void Le_resident_de_depart_a_une_affinite_haute_des_besoins_pleins_et_un_nom_de_nourriture()
        {
            var game = NewGame();

            game.EnsureStarterResident(Start);

            var starter = game.Save.Dogs[0];

            Assert.Greater(starter.Affinity, 0.5f, "C'est le chien de la joueuse, pas un inconnu : l'affinité part déjà haute.");
            Assert.AreEqual(CandidateFactory.GetName(0), starter.DisplayName,
                "Le nom doit venir du même vivier de noms de nourriture que tous les autres chiens.");

            foreach (NeedType need in Enum.GetValues(typeof(NeedType)))
            {
                Assert.AreEqual(1f, starter.GetNeed(need), 0.001f, $"Le besoin {need} doit être plein dès l'installation.");
            }
        }
    }
}
