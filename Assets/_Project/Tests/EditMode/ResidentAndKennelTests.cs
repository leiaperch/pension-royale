using System;
using System.Collections.Generic;
using NUnit.Framework;
using PensionRoyale;
using PensionRoyale.Dogs;
using PensionRoyale.Rooms;
using PensionRoyale.Saves;
using PensionRoyale.Shop;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>
    /// Ticket J3-01 : le résident et son chenil. GDD §2.1, la contrainte non négociable :
    /// un résident ne rapporte pas d'argent et ne doit jamais culpabiliser.
    /// </summary>
    public class ResidentAndKennelTests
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

        private BreedDefinition Breed(string id, DogSize size, int fee)
        {
            var breed = Make<BreedDefinition>();
            var so = new SerializedObject(breed);
            so.FindProperty("breedId").stringValue = id;
            so.FindProperty("displayName").stringValue = id;
            so.FindProperty("size").enumValueIndex = (int)size;
            so.FindProperty("baseDailyFee").intValue = fee;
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

        private PensionGame NewGame(bool withKennel)
        {
            var rooms = new List<RoomDefinition> { Room("petite", RoomKind.Pension, DogSize.Large, 1) };

            if (withKennel)
            {
                rooms.Add(Room("chenil", RoomKind.Chenil, DogSize.Large, 1));
            }

            return new PensionGame(
                new SaveGame(),
                Database(Breed("husky", DogSize.Large, 50)),
                null,
                Make<NeedSettings>(),
                rooms,
                new DecorItem[0]);
        }

        // ---------------------------------------------------------- décroissance

        [Test]
        public void Un_resident_neglige_une_semaine_ne_produit_aucun_message_negatif_ni_alerte()
        {
            var game = NewGame(withKennel: true);
            game.Breeds.TryGet("husky", out var breed);

            var dog = new DogInstance(breed, "Rex", 0, DogStatus.Resident);
            dog.LastEvaluatedUtc = Start;
            game.Save.Dogs.Add(dog);

            var stayReadyLeve = false;
            game.StayReady += _ => stayReadyLeve = true;

            var coinsAvant = game.Wallet.Coins;

            // Critère de recette du ticket, au mot près : une semaine sans soin.
            game.Tick(Start.AddDays(7));

            Assert.IsFalse(stayReadyLeve, "Un résident n'a pas de séjour, donc jamais de notification de départ.");
            Assert.AreEqual(coinsAvant, game.Wallet.Coins, "Un résident non soigné ne coûte rien.");

            var alerte = Make<NeedSettings>();

            foreach (NeedType need in Enum.GetValues(typeof(NeedType)))
            {
                Assert.Greater(dog.GetNeed(need), alerte.AlertThreshold,
                    $"Le besoin {need} d'un résident ne doit jamais entrer dans la zone d'alerte.");
            }
        }

        [Test]
        public void Un_resident_se_degrade_plus_lentement_qu_un_pensionnaire()
        {
            var game = NewGame(withKennel: true);
            game.Breeds.TryGet("husky", out var breed);

            var resident = new DogInstance(breed, "Resident", 0, DogStatus.Resident);
            var pensionnaire = new DogInstance(breed, "Pensionnaire", 0, DogStatus.Guest);
            resident.LastEvaluatedUtc = Start;
            pensionnaire.LastEvaluatedUtc = Start;

            // Comparaison directe sur NeedDecay, hors du bruit du séjour (background,
            // confort de chambre) : c'est la vitesse de base qui doit différer.
            NeedDecay.Evaluate(resident, breed, Make<NeedSettings>(), Start.AddHours(3), ResidentNeedDecay.GetMultiplier);
            NeedDecay.Evaluate(pensionnaire, breed, Make<NeedSettings>(), Start.AddHours(3));

            Assert.Greater(resident.GetAverageNeed(), pensionnaire.GetAverageNeed(),
                "À background égal, un résident doit tomber moins vite qu'un pensionnaire.");
        }

        // -------------------------------------------------------------- placement

        [Test]
        public void Un_resident_ne_peut_pas_aller_en_pension_et_reciproquement()
        {
            var rooms = new PensionRooms(
                new List<RoomDefinition>
                {
                    Room("pension", RoomKind.Pension, DogSize.Large, 1),
                    Room("chenil", RoomKind.Chenil, DogSize.Large, 1)
                },
                new List<RoomState>());

            Assert.AreEqual(PlacementResult.MauvaiseCategorie,
                rooms.CanPlace("pension", "d1", DogSize.Large, DogStatus.Resident),
                "Un résident ne se loge qu'au chenil.");

            Assert.AreEqual(PlacementResult.MauvaiseCategorie,
                rooms.CanPlace("chenil", "d1", DogSize.Large, DogStatus.Guest),
                "Un pensionnaire ne se loge qu'en pension.");

            Assert.AreEqual(PlacementResult.Ok, rooms.CanPlace("chenil", "d1", DogSize.Large, DogStatus.Resident));
            Assert.AreEqual(PlacementResult.Ok, rooms.CanPlace("pension", "d1", DogSize.Large, DogStatus.Guest));
        }

        // -------------------------------------------------------------- adoption

        [Test]
        public void L_adoption_echoue_sans_place_de_chenil()
        {
            var game = NewGame(withKennel: false);
            game.Queue.LastRefillUtc = Start;
            game.Tick(Start.AddHours(3));
            game.Accept(game.Queue.Candidates[0].CandidateId, Start.AddHours(3), out var dog);
            dog.AddAffinity(1f);

            var coinsAvant = game.Wallet.Coins;

            Assert.IsFalse(game.Adopt(dog.Id, out var raison));
            Assert.IsNotEmpty(raison);
            Assert.AreEqual(DogStatus.Guest, dog.Status);
            Assert.AreEqual(coinsAvant, game.Wallet.Coins);
        }

        [Test]
        public void L_adoption_reussit_avec_une_place_et_ne_verse_rien()
        {
            var game = NewGame(withKennel: true);
            game.Queue.LastRefillUtc = Start;
            game.Tick(Start.AddHours(3));
            game.Accept(game.Queue.Candidates[0].CandidateId, Start.AddHours(3), out var dog);
            dog.AddAffinity(1f);

            var coinsAvant = game.Wallet.Coins;

            Assert.IsTrue(game.Adopt(dog.Id, out var raison));
            Assert.IsTrue(string.IsNullOrEmpty(raison));
            Assert.AreEqual(DogStatus.Resident, dog.Status);
            Assert.AreEqual("chenil", game.Rooms.FindRoomOf(dog.Id));
            Assert.IsNull(game.Save.FindStay(dog.Id), "Le séjour se termine sans qu'il soit payé.");

            // Le trésor est inchangé après adoption : ni salaire, ni pénalité.
            Assert.AreEqual(coinsAvant, game.Wallet.Coins);
        }

        [Test]
        public void L_adoption_sans_affinite_maximale_echoue()
        {
            var game = NewGame(withKennel: true);
            game.Queue.LastRefillUtc = Start;
            game.Tick(Start.AddHours(3));
            game.Accept(game.Queue.Candidates[0].CandidateId, Start.AddHours(3), out var dog);

            Assert.IsFalse(game.Adopt(dog.Id, out var raison));
            Assert.IsNotEmpty(raison);
            Assert.AreEqual(DogStatus.Guest, dog.Status);
        }
    }
}
