using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using PensionRoyale.Dogs;
using PensionRoyale.Economy;
using PensionRoyale.Shop;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>
    /// Règles d'achat et de port des accessoires. Ticket J1-17.
    ///
    /// La règle qui compte : un seul objet par emplacement. Deux gilets allumés en même
    /// temps se traverseraient, puisqu'ils sont cousus sur le même corps.
    /// </summary>
    public class AccessoryShopTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly List<Object> _assets = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _assets)
            {
                Object.DestroyImmediate(asset);
            }

            _assets.Clear();
        }

        private DogAccessory Accessory(string id, AccessorySlot slot, string meshType, int price)
        {
            var accessory = ScriptableObject.CreateInstance<DogAccessory>();
            _assets.Add(accessory);

            typeof(DogAccessory).GetField("accessoryId", Hidden).SetValue(accessory, id);
            typeof(DogAccessory).GetField("slot", Hidden).SetValue(accessory, slot);
            typeof(DogAccessory).GetField("meshType", Hidden).SetValue(accessory, meshType);
            typeof(DogAccessory).GetField("price", Hidden).SetValue(accessory, price);
            return accessory;
        }

        private BreedDefinition Breed(string family, DogSize size)
        {
            var breed = ScriptableObject.CreateInstance<BreedDefinition>();
            _assets.Add(breed);

            var so = new SerializedObject(breed);
            so.FindProperty("breedId").stringValue = family.ToLowerInvariant();
            so.FindProperty("meshObjectName").stringValue = $"SK_Animal_Dog_{family}_01";
            so.FindProperty("size").enumValueIndex = (int)size;
            so.ApplyModifiedPropertiesWithoutUndo();
            return breed;
        }

        private DogInstance Dog(BreedDefinition breed) =>
            new DogInstance(breed, "Ravioli", 0, DogStatus.Guest);

        [Test]
        public void Un_second_gilet_remplace_le_premier()
        {
            var shop = new AccessoryShop(new[]
            {
                Accessory("secours", AccessorySlot.Corps, "Rescue", 70),
                Accessory("police", AccessorySlot.Corps, "Police", 110)
            });

            var dog = Dog(Breed("Husky", DogSize.Large));

            shop.Wear(dog, "secours");
            shop.Wear(dog, "police");

            Assert.AreEqual(1, dog.AccessoryIds.Count,
                "Deux gilets allumés se traverseraient : ils sont cousus sur le même corps.");
            Assert.AreEqual("police", dog.AccessoryIds[0]);
        }

        [Test]
        public void Un_accessoire_de_tete_cohabite_avec_un_gilet()
        {
            var shop = new AccessoryShop(new[]
            {
                Accessory("secours", AccessorySlot.Corps, "Rescue", 70),
                Accessory("lunettes", AccessorySlot.Tete, "Goggles", 60)
            });

            var dog = Dog(Breed("Husky", DogSize.Large));

            shop.Wear(dog, "secours");
            shop.Wear(dog, "lunettes");

            Assert.AreEqual(2, dog.AccessoryIds.Count, "Les emplacements sont indépendants.");
        }

        [Test]
        public void On_ne_peut_pas_acheter_sans_les_moyens()
        {
            var shop = new AccessoryShop(new[] { Accessory("parade", AccessorySlot.Corps, "War", 240) });
            var wallet = new Wallet(100);
            var inventory = new DecorInventory();

            Assert.AreEqual(PurchaseResult.NotEnoughCoins, shop.Buy("parade", wallet, inventory));
            Assert.AreEqual(100, wallet.Coins, "Un achat refusé ne débite rien.");
            Assert.IsFalse(inventory.Owns("parade"));
        }

        [Test]
        public void Un_achat_debite_et_livre_en_une_fois()
        {
            var shop = new AccessoryShop(new[] { Accessory("secours", AccessorySlot.Corps, "Rescue", 70) });
            var wallet = new Wallet(100);
            var inventory = new DecorInventory();

            Assert.AreEqual(PurchaseResult.Ok, shop.Buy("secours", wallet, inventory));
            Assert.AreEqual(30, wallet.Coins);
            Assert.IsTrue(inventory.Owns("secours"));

            Assert.AreEqual(PurchaseResult.AlreadyOwned, shop.Buy("secours", wallet, inventory),
                "La boutique débloque des objets, ce n'est pas un stock.");
        }

        [Test]
        public void L_etal_ecarte_ce_que_la_race_ne_sait_pas_porter()
        {
            var shop = new AccessoryShop(new[]
            {
                Accessory("secours", AccessorySlot.Corps, "Rescue", 70),
                Accessory("lunettes", AccessorySlot.Tete, "Goggles", 60)
            });

            // Une race sans maillage : plus rien ne se résout côté corps.
            var sansFamille = ScriptableObject.CreateInstance<BreedDefinition>();
            _assets.Add(sansFamille);

            var so = new SerializedObject(sansFamille);
            so.FindProperty("meshObjectName").stringValue = "";
            so.ApplyModifiedPropertiesWithoutUndo();

            foreach (var item in shop.GetShelf(sansFamille))
            {
                Assert.AreEqual(AccessorySlot.Tete, item.Slot,
                    "Proposer un accessoire qui n'apparaîtrait jamais est pire que ne pas " +
                    "le proposer : la joueuse paie et ne voit rien.");
            }
        }

        [Test]
        public void Les_maillages_portes_se_resolvent_pour_la_bonne_race()
        {
            var shop = new AccessoryShop(new[] { Accessory("secours", AccessorySlot.Corps, "Rescue", 70) });
            var breed = Breed("Shiba", DogSize.Small);
            var dog = Dog(breed);

            shop.Wear(dog, "secours");

            var meshes = shop.ResolveWornMeshes(dog, breed);

            Assert.AreEqual(1, meshes.Count);
            Assert.AreEqual("SK_Chr_Attach_Vest_Rescue_Shiba_01", meshes[0]);
        }
    }
}
