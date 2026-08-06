using System.Collections.Generic;
using NUnit.Framework;
using PensionRoyale.Dogs;
using PensionRoyale.Rooms;
using PensionRoyale.Shop;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>Vérifications du confort des chambres (J1-17 / J1-18).</summary>
    public class RoomComfortTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _created)
            {
                Object.DestroyImmediate(asset);
            }

            _created.Clear();
        }

        private DecorItem Decor(string id, NeedType need, float multiplier, int prestige)
        {
            var item = ScriptableObject.CreateInstance<DecorItem>();
            var so = new UnityEditor.SerializedObject(item);
            so.FindProperty("itemId").stringValue = id;
            so.FindProperty("prestigeValue").intValue = prestige;

            var comfort = so.FindProperty("comfort");
            comfort.arraySize = 1;
            var element = comfort.GetArrayElementAtIndex(0);
            element.FindPropertyRelative("need").enumValueIndex = (int)need;
            element.FindPropertyRelative("decayMultiplier").floatValue = multiplier;

            so.ApplyModifiedPropertiesWithoutUndo();
            _created.Add(item);
            return item;
        }

        private RoomDefinition Room(string id, int slots)
        {
            var definition = ScriptableObject.CreateInstance<RoomDefinition>();
            var so = new UnityEditor.SerializedObject(definition);
            so.FindProperty("roomId").stringValue = id;
            so.FindProperty("decorSlots").intValue = slots;
            so.FindProperty("unlockPrice").intValue = 0;
            so.ApplyModifiedPropertiesWithoutUndo();

            _created.Add(definition);
            return definition;
        }

        [Test]
        public void Les_conforts_se_multiplient_entre_eux()
        {
            var shop = new DecorShop(new[]
            {
                Decor("a", NeedType.Play, 0.8f, 1),
                Decor("b", NeedType.Play, 0.5f, 2)
            });

            var room = new RoomState("r", true);
            room.DecorItemIds.Add("a");
            room.DecorItemIds.Add("b");

            Assert.AreEqual(0.45f, RoomComfort.GetMultiplier(room, shop, NeedType.Play), 0.0001f,
                "0,8 × 0,5 = 0,4, ramené au plancher de 0,45.");
        }

        [Test]
        public void Le_confort_ne_descend_jamais_sous_le_plancher()
        {
            var items = new List<DecorItem>();

            for (var i = 0; i < 8; i++)
            {
                items.Add(Decor("i" + i, NeedType.Hunger, 0.7f, 0));
            }

            var shop = new DecorShop(items);
            var room = new RoomState("r", true);

            foreach (var item in items)
            {
                room.DecorItemIds.Add(item.ItemId);
            }

            Assert.AreEqual(RoomComfort.MinMultiplier,
                RoomComfort.GetMultiplier(room, shop, NeedType.Hunger), 0.0001f,
                "Empiler des objets ne doit jamais figer complètement un besoin.");
        }

        [Test]
        public void Un_besoin_non_couvert_reste_a_un()
        {
            var shop = new DecorShop(new[] { Decor("a", NeedType.Play, 0.6f, 1) });
            var room = new RoomState("r", true);
            room.DecorItemIds.Add("a");

            Assert.AreEqual(1f, RoomComfort.GetMultiplier(room, shop, NeedType.Hunger), 0.0001f);
        }

        [Test]
        public void Le_prestige_de_la_pension_additionne_les_chambres()
        {
            var shop = new DecorShop(new[]
            {
                Decor("a", NeedType.Play, 1f, 3),
                Decor("b", NeedType.Play, 1f, 5)
            });

            var first = new RoomState("r1", true);
            first.DecorItemIds.Add("a");

            var second = new RoomState("r2", true);
            second.DecorItemIds.Add("b");

            Assert.AreEqual(8, RoomComfort.GetTotalPrestige(new List<RoomState> { first, second }, shop));
        }

        [Test]
        public void Poser_une_deco_exige_de_la_posseder()
        {
            var shop = new DecorShop(new[] { Decor("a", NeedType.Play, 0.9f, 1) });
            var rooms = new PensionRooms(new[] { Room("r", 2) }, new List<RoomState>());
            var inventory = new DecorInventory();

            Assert.AreEqual(DecorPlacementResult.NotOwned,
                rooms.PlaceDecor("r", "a", inventory, shop));

            inventory.Add("a");

            Assert.AreEqual(DecorPlacementResult.Ok, rooms.PlaceDecor("r", "a", inventory, shop));
        }

        [Test]
        public void Une_chambre_pleine_refuse_une_deco_de_plus()
        {
            var shop = new DecorShop(new[]
            {
                Decor("a", NeedType.Play, 1f, 0),
                Decor("b", NeedType.Play, 1f, 0)
            });

            var rooms = new PensionRooms(new[] { Room("r", 1) }, new List<RoomState>());
            var inventory = new DecorInventory();
            inventory.Add("a");
            inventory.Add("b");

            rooms.PlaceDecor("r", "a", inventory, shop);

            Assert.AreEqual(DecorPlacementResult.NoFreeSlot,
                rooms.PlaceDecor("r", "b", inventory, shop));
        }

        [Test]
        public void Un_objet_deplace_ne_reste_pas_dans_l_ancienne_chambre()
        {
            var shop = new DecorShop(new[] { Decor("a", NeedType.Play, 1f, 0) });
            var rooms = new PensionRooms(new[] { Room("r1", 2), Room("r2", 2) }, new List<RoomState>());
            var inventory = new DecorInventory();
            inventory.Add("a");

            rooms.PlaceDecor("r1", "a", inventory, shop);
            rooms.PlaceDecor("r2", "a", inventory, shop);

            Assert.AreEqual(0, rooms.FindState("r1").DecorItemIds.Count,
                "Un objet possédé est unique, il ne peut pas être dans deux chambres.");
            Assert.AreEqual(1, rooms.FindState("r2").DecorItemIds.Count);
        }
    }
}
