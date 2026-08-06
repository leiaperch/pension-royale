using System.Collections.Generic;
using NUnit.Framework;
using PensionRoyale.Dogs;
using PensionRoyale.Rooms;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>Vérifications du ticket J1-14 : les règles de placement.</summary>
    public class PensionRoomsTests
    {
        private readonly List<RoomDefinition> _created = new List<RoomDefinition>();

        [TearDown]
        public void TearDown()
        {
            foreach (var definition in _created)
            {
                Object.DestroyImmediate(definition);
            }

            _created.Clear();
        }

        private RoomDefinition Room(string id, DogSize maxSize, int capacity, int unlockPrice)
        {
            var definition = ScriptableObject.CreateInstance<RoomDefinition>();
            var so = new UnityEditor.SerializedObject(definition);
            so.FindProperty("roomId").stringValue = id;
            so.FindProperty("maxSize").enumValueIndex = (int)maxSize;
            so.FindProperty("capacity").intValue = capacity;
            so.FindProperty("unlockPrice").intValue = unlockPrice;
            so.ApplyModifiedPropertiesWithoutUndo();

            _created.Add(definition);
            return definition;
        }

        private PensionRooms Build()
        {
            var definitions = new List<RoomDefinition>
            {
                Room("petite", DogSize.Small, 1, 0),
                Room("moyenne", DogSize.Medium, 1, 0),
                Room("grande", DogSize.Large, 2, 0),
                Room("suite", DogSize.Large, 2, 400)
            };

            return new PensionRooms(definitions, new List<RoomState>());
        }

        [Test]
        public void Une_chambre_accepte_aussi_les_gabarits_inferieurs()
        {
            var rooms = Build();

            Assert.AreEqual(PlacementResult.Ok, rooms.CanPlace("grande", "d1", DogSize.Small));
            Assert.AreEqual(PlacementResult.Ok, rooms.CanPlace("grande", "d1", DogSize.Large));
        }

        [Test]
        public void Un_chien_trop_grand_est_refuse_avec_la_bonne_raison()
        {
            var rooms = Build();

            Assert.AreEqual(PlacementResult.DogTooBig, rooms.CanPlace("petite", "d1", DogSize.Large));
        }

        [Test]
        public void Une_chambre_verrouillee_est_refusee()
        {
            var rooms = Build();

            Assert.AreEqual(PlacementResult.RoomLocked, rooms.CanPlace("suite", "d1", DogSize.Large));

            Assert.IsTrue(rooms.Unlock("suite"));
            Assert.AreEqual(PlacementResult.Ok, rooms.CanPlace("suite", "d1", DogSize.Large));
            Assert.IsFalse(rooms.Unlock("suite"), "Débloquer deux fois doit échouer.");
        }

        [Test]
        public void Une_chambre_pleine_est_refusee()
        {
            var rooms = Build();

            rooms.Place("petite", "d1", DogSize.Small);

            Assert.AreEqual(PlacementResult.RoomFull, rooms.CanPlace("petite", "d2", DogSize.Small));
        }

        [Test]
        public void Deplacer_un_chien_ne_le_laisse_pas_dans_deux_chambres()
        {
            var rooms = Build();

            rooms.Place("moyenne", "d1", DogSize.Medium);
            rooms.Place("grande", "d1", DogSize.Medium);

            Assert.AreEqual("grande", rooms.FindRoomOf("d1"));
            Assert.AreEqual(1, rooms.OccupiedCount, "Le chien ne doit compter qu'une fois.");
        }

        [Test]
        public void La_chambre_libre_choisie_est_la_plus_juste()
        {
            var rooms = Build();

            // Un petit chien doit prendre la petite chambre, pas gaspiller la grande.
            var chosen = rooms.FindFreeRoomFor(DogSize.Small);
            Assert.AreEqual("petite", chosen.RoomId);

            rooms.Place("petite", "d1", DogSize.Small);

            Assert.AreEqual("moyenne", rooms.FindFreeRoomFor(DogSize.Small).RoomId);
        }

        [Test]
        public void Sans_chambre_compatible_la_recherche_renvoie_rien()
        {
            var rooms = Build();

            rooms.Place("grande", "d1", DogSize.Large);
            rooms.Place("grande", "d2", DogSize.Large);

            Assert.IsFalse(rooms.HasRoomFor(DogSize.Large),
                "La suite est verrouillée et les autres sont trop petites.");
            Assert.IsTrue(rooms.HasRoomFor(DogSize.Small));
        }

        [Test]
        public void Une_chambre_inconnue_est_signalee()
        {
            var rooms = Build();

            Assert.AreEqual(PlacementResult.UnknownRoom, rooms.CanPlace("cave", "d1", DogSize.Small));
        }

        [Test]
        public void Replacer_le_meme_chien_au_meme_endroit_est_signale()
        {
            var rooms = Build();

            rooms.Place("moyenne", "d1", DogSize.Medium);

            Assert.AreEqual(PlacementResult.AlreadyPlaced, rooms.CanPlace("moyenne", "d1", DogSize.Medium));
        }

        [Test]
        public void Une_chambre_ajoutee_apres_coup_apparait_dans_une_ancienne_partie()
        {
            // Sauvegarde ne connaissant que « petite ». Ajouter une chambre au catalogue
            // ne doit pas casser la partie, juste la faire apparaître verrouillée.
            var states = new List<RoomState> { new RoomState("petite", true) };
            var rooms = new PensionRooms(
                new List<RoomDefinition> { Room("petite", DogSize.Small, 1, 0), Room("neuve", DogSize.Large, 1, 500) },
                states);

            Assert.AreEqual(2, rooms.States.Count);
            Assert.IsFalse(rooms.FindState("neuve").Unlocked);
        }
    }
}
