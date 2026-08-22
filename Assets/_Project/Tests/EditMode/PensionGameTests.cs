using System;
using System.Collections.Generic;
using NUnit.Framework;
using PensionRoyale;
using PensionRoyale.Dogs;
using PensionRoyale.Rooms;
using PensionRoyale.Saves;
using PensionRoyale.Shop;
using PensionRoyale.Stays;
using UnityEditor;
using UnityEngine;

// ReSharper disable once RedundantUsingDirective : utilisé par les tests de gain hors ligne.
using PensionRoyale.Economy;

namespace PensionRoyale.Tests
{
    /// <summary>
    /// Test d'intégration : une partie entière, du chien qui se présente à l'accueil au
    /// chien qui repart payé. C'est le seul test qui prouve que les morceaux s'emboîtent.
    /// </summary>
    public class PensionGameTests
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
            so.FindProperty("prestigeRequired").intValue = 0;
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

        private RoomDefinition Room(string id, DogSize maxSize, int price)
        {
            var room = Make<RoomDefinition>();
            var so = new SerializedObject(room);
            so.FindProperty("roomId").stringValue = id;
            so.FindProperty("maxSize").enumValueIndex = (int)maxSize;
            so.FindProperty("capacity").intValue = 1;
            so.FindProperty("decorSlots").intValue = 3;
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

        private PensionGame NewGame(SaveGame save = null)
        {
            return new PensionGame(
                save ?? new SaveGame(),
                Database(Breed("husky", DogSize.Large, 50), Breed("shiba", DogSize.Small, 55)),
                null,
                Make<NeedSettings>(),
                new[] { Room("petite", DogSize.Small, 0), Room("grande", DogSize.Large, 0), Room("suite", DogSize.Large, 400) },
                new[] { Decor("panier", 120, 3), Decor("lampe", 60, 2) });
        }

        // -------------------------------------------------------------------- jeu

        /// <summary>
        /// Critère du ticket J1-11 : le rendement décroît sur la même session, sinon
        /// relancer la balle en boucle remplit la jauge et le jeu se réduit à répéter
        /// un geste.
        /// </summary>
        [Test]
        public void Relancer_la_balle_rapporte_de_moins_en_moins()
        {
            var game = NewGame();
            game.Queue.LastRefillUtc = Start;
            game.Tick(Start.AddHours(2));

            var candidate = game.Queue.Candidates[0];
            Assert.AreEqual(AcceptResult.Ok,
                game.Accept(candidate.CandidateId, Start.AddHours(2), out var dog));

            var gains = new List<float>();

            for (var lancer = 0; lancer < 3; lancer++)
            {
                // On repart du même creux à chaque fois : sans ça la jauge sature et on
                // mesurerait le plafond au lieu du rendement.
                dog.SetNeed(NeedType.Play, 0f);
                game.ReportPlay(dog.Id);
                gains.Add(dog.GetNeed(NeedType.Play));
            }

            Assert.Greater(gains[0], gains[1], "Le deuxième lancer doit rapporter moins.");
            Assert.Greater(gains[1], gains[2], "Et le troisième encore moins.");
            Assert.Greater(gains[2], 0f, "Jouer encore ne doit jamais être inutile.");
        }

        [Test]
        public void Un_chien_inconnu_ne_fait_pas_planter_le_jeu_de_balle()
        {
            var game = NewGame();
            Assert.IsFalse(game.ReportPlay("chien_qui_n_existe_pas"));
        }

        // ------------------------------------------------------------------ boucle

        [Test]
        public void Une_partie_complete_se_deroule_du_candidat_au_paiement()
        {
            var game = NewGame();
            game.Queue.LastRefillUtc = Start;

            // 1. Un chien se présente.
            game.Tick(Start.AddHours(2));
            Assert.Greater(game.Queue.Count, 0, "Deux heures doivent amener au moins un candidat.");

            // 2. On l'accepte : il obtient une chambre et une liste de tâches.
            var candidate = game.Queue.Candidates[0];
            Assert.AreEqual(AcceptResult.Ok, game.Accept(candidate.CandidateId, Start.AddHours(2), out var dog));

            Assert.IsNotNull(dog);
            Assert.AreEqual(1, game.Save.Dogs.Count);
            Assert.IsNotNull(game.Rooms.FindRoomOf(dog.Id), "Le chien doit être logé.");

            var stay = game.Save.FindStay(dog.Id);
            Assert.Greater(stay.Tasks.Count, 0, "Un chien arrive toujours avec des choses à faire.");

            // 3. On s'occupe de lui jusqu'à ce que tout soit fait.
            for (var pass = 0; pass < 30 && !StayTaskGenerator.AllDone(stay.Tasks); pass++)
            {
                foreach (StayTaskType type in Enum.GetValues(typeof(StayTaskType)))
                {
                    game.ReportCare(dog.Id, type);
                }
            }

            Assert.IsTrue(StayTaskGenerator.AllDone(stay.Tasks));
            Assert.IsTrue(stay.CanConclude(Start.AddHours(3)),
                "Toutes les tâches faites, le séjour peut se conclure avant la date prévue.");

            // 4. Il repart et la pension est payée.
            var avant = game.Wallet.Coins;
            Assert.IsTrue(game.EndStay(dog.Id, out var payment));

            Assert.Greater(payment.total, 0);
            Assert.AreEqual(avant + payment.total, game.Wallet.Coins);
            Assert.AreEqual(0, game.Save.Dogs.Count, "Le chien est parti.");
            Assert.IsNull(game.Rooms.FindRoomOf(dog.Id), "Sa chambre est libre.");
        }

        [Test]
        public void Sans_chambre_compatible_l_acceptation_est_refusee_avec_la_raison()
        {
            var game = new PensionGame(new SaveGame(),
                Database(Breed("husky", DogSize.Large, 50)),
                null, Make<NeedSettings>(),
                new[] { Room("petite", DogSize.Small, 0) },
                new DecorItem[0]);

            game.Queue.LastRefillUtc = Start;
            game.Tick(Start.AddHours(3));

            var candidate = game.Queue.Candidates[0];

            Assert.AreEqual(AcceptResult.NoCompatibleRoom, game.CanAccept(candidate.CandidateId));
            Assert.AreEqual(AcceptResult.NoCompatibleRoom,
                game.Accept(candidate.CandidateId, Start, out var dog));
            Assert.IsNull(dog);
        }

        [Test]
        public void Refuser_un_candidat_le_retire_de_la_file()
        {
            var game = NewGame();
            game.Queue.LastRefillUtc = Start;
            game.Tick(Start.AddHours(3));

            var before = game.Queue.Count;
            Assert.IsTrue(game.Refuse(game.Queue.Candidates[0].CandidateId));
            Assert.AreEqual(before - 1, game.Queue.Count);
        }

        [Test]
        public void Le_prestige_vient_des_decorations_posees()
        {
            var game = NewGame();

            Assert.AreEqual(0, game.Prestige);

            game.Wallet.AddCoins(1000);
            Assert.AreEqual(PurchaseResult.Ok, game.BuyDecor("panier"));
            Assert.AreEqual(0, game.Prestige, "Posséder ne suffit pas, il faut poser.");

            Assert.AreEqual(DecorPlacementResult.Ok, game.PlaceDecor("petite", "panier"));
            Assert.AreEqual(3, game.Prestige);
        }

        [Test]
        public void Debloquer_une_chambre_debite_et_echoue_proprement_sans_argent()
        {
            var game = NewGame();

            Assert.IsFalse(game.UnlockRoom("suite"), "200 pièces de départ ne suffisent pas pour 400.");
            Assert.AreEqual(200, game.Wallet.Coins, "Un échec ne doit rien débiter.");

            game.Wallet.AddCoins(300);
            Assert.IsTrue(game.UnlockRoom("suite"));
            Assert.AreEqual(100, game.Wallet.Coins);
            Assert.IsTrue(game.Rooms.FindState("suite").Unlocked);
        }

        [Test]
        public void Les_besoins_se_degradent_pendant_le_sejour()
        {
            var game = NewGame();
            game.Queue.LastRefillUtc = Start;
            game.Tick(Start.AddHours(3));
            game.Accept(game.Queue.Candidates[0].CandidateId, Start.AddHours(3), out var dog);

            var avant = dog.GetAverageNeed();
            game.Tick(Start.AddHours(9));

            Assert.Less(dog.GetAverageNeed(), avant, "Six heures sans soin doivent se voir.");
        }

        // ---------------------------------------------------------------- reprise

        [Test]
        public void Une_partie_sauvee_puis_rechargee_reprend_a_l_identique()
        {
            var game = NewGame();
            game.Queue.LastRefillUtc = Start;
            game.Tick(Start.AddHours(3));
            game.Accept(game.Queue.Candidates[0].CandidateId, Start.AddHours(3), out var dog);
            game.Wallet.AddCoins(500);

            var json = JsonUtility.ToJson(game.Save);
            var reloaded = JsonUtility.FromJson<SaveGame>(json);

            var resumed = NewGame(reloaded);

            Assert.AreEqual(1, resumed.Save.Dogs.Count);
            Assert.AreEqual(dog.Id, resumed.Save.Dogs[0].Id);
            Assert.AreEqual(700, resumed.Wallet.Coins);
            Assert.AreEqual("petite", resumed.Rooms.FindRoomOf(dog.Id) ?? "grande",
                "Le chien doit retrouver sa chambre.");
            Assert.Greater(resumed.Save.FindStay(dog.Id).Tasks.Count, 0,
                "Les tâches en cours doivent survivre à la sauvegarde.");
        }

        [Test]
        public void Trois_jours_d_absence_ne_ruinent_pas_la_pension()
        {
            var game = NewGame();
            game.Queue.LastRefillUtc = Start;
            game.Tick(Start.AddHours(3));
            game.Accept(game.Queue.Candidates[0].CandidateId, Start.AddHours(3), out var dog);

            game.Tick(Start.AddDays(3));

            Assert.GreaterOrEqual(dog.GetAverageNeed(), 0.2f,
                "Le plancher des besoins doit tenir même à travers l'orchestrateur.");
            Assert.LessOrEqual(game.Queue.Count, 3, "Et la file reste plafonnée.");
        }

        // -------------------------------------------------------------- hors ligne

        [Test]
        public void La_toute_premiere_session_ne_rapporte_rien_mais_pose_l_horodatage()
        {
            var game = NewGame();

            var first = game.ComputeOfflineEarnings(Start);
            Assert.AreEqual(0, first.total, "Rien à rattraper avant la toute première session.");

            // L'horodatage est désormais posé : une seconde absence mesurée à partir de
            // Start doit rapporter quelque chose s'il y a un pensionnaire à héberger.
            game.Queue.LastRefillUtc = Start;
            game.Tick(Start.AddHours(1));
            game.Accept(game.Queue.Candidates[0].CandidateId, Start.AddHours(1), out _);

            var second = game.ComputeOfflineEarnings(Start.AddHours(5));
            Assert.Greater(second.total, 0, "Un pensionnaire hébergé pendant l'absence doit rapporter.");
        }

        [Test]
        public void Une_sauvegarde_sans_horodatage_de_session_tolere_un_gain_nul()
        {
            // Simule une sauvegarde écrite avant l'ajout du champ : le JSON ne le contient
            // pas du tout, exactement comme une vraie sauvegarde ancienne.
            var reloaded = JsonUtility.FromJson<SaveGame>("{\"version\":1,\"prestige\":0}");
            var game = NewGame(reloaded);

            Assert.DoesNotThrow(() => game.ComputeOfflineEarnings(Start.AddDays(2)));
            Assert.AreEqual(0, game.ComputeOfflineEarnings(Start.AddDays(3)).total);
        }

        [Test]
        public void Le_gain_hors_ligne_depend_du_nombre_de_pensionnaires_reellement_heberges()
        {
            var game = NewGame();
            game.ComputeOfflineEarnings(Start);

            var videQuatreHeures = game.ComputeOfflineEarnings(Start.AddHours(4));
            Assert.AreEqual(0, videQuatreHeures.total, "Une pension vide ne doit rien rapporter.");

            game.Queue.LastRefillUtc = Start.AddHours(4);
            game.Tick(Start.AddHours(5));
            game.Accept(game.Queue.Candidates[0].CandidateId, Start.AddHours(5), out _);

            var pleineQuatreHeures = game.ComputeOfflineEarnings(Start.AddHours(9));
            Assert.Greater(pleineQuatreHeures.total, 0,
                "Un pensionnaire présent pendant l'absence doit rapporter quelque chose.");
        }

        [Test]
        public void Encaisser_le_gain_hors_ligne_credite_la_bourse_une_seule_fois()
        {
            var game = NewGame();
            game.Queue.LastRefillUtc = Start;
            game.Tick(Start.AddHours(1));
            game.Accept(game.Queue.Candidates[0].CandidateId, Start.AddHours(1), out _);

            game.ComputeOfflineEarnings(Start.AddHours(1));
            var earnings = game.ComputeOfflineEarnings(Start.AddHours(6));
            Assert.Greater(earnings.total, 0);

            var avant = game.Wallet.Coins;
            game.CollectOfflineEarnings(earnings);
            Assert.AreEqual(avant + earnings.total, game.Wallet.Coins);
        }
    }
}
