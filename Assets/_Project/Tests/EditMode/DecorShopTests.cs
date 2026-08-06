using System.Collections.Generic;
using NUnit.Framework;
using PensionRoyale.Economy;
using PensionRoyale.Shop;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>Vérifications du ticket J1-17 : on ne paie jamais sans recevoir.</summary>
    public class DecorShopTests
    {
        private readonly List<DecorItem> _created = new List<DecorItem>();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in _created)
            {
                Object.DestroyImmediate(item);
            }

            _created.Clear();
        }

        private DecorItem Item(string id, int price, int prestige, DecorSource source)
        {
            var item = ScriptableObject.CreateInstance<DecorItem>();
            var so = new UnityEditor.SerializedObject(item);
            so.FindProperty("itemId").stringValue = id;
            so.FindProperty("price").intValue = price;
            so.FindProperty("prestigeRequired").intValue = prestige;
            so.FindProperty("source").enumValueIndex = (int)source;
            so.ApplyModifiedPropertiesWithoutUndo();

            _created.Add(item);
            return item;
        }

        private DecorShop Build()
        {
            return new DecorShop(new List<DecorItem>
            {
                Item("panier", 100, 0, DecorSource.Boutique),
                Item("lampe", 60, 0, DecorSource.Boutique),
                Item("fauteuil", 300, 6, DecorSource.Boutique),
                Item("trophee", 0, 0, DecorSource.RecompenseConcours),
                Item("coussin_or", 0, 0, DecorSource.RecompenseSejourParfait)
            });
        }

        [Test]
        public void Un_achat_reussi_debite_et_livre()
        {
            var shop = Build();
            var wallet = new Wallet(500);
            var inventory = new DecorInventory();

            Assert.AreEqual(PurchaseResult.Ok, shop.Buy("panier", wallet, inventory, 0));
            Assert.AreEqual(400, wallet.Coins);
            Assert.IsTrue(inventory.Owns("panier"));
        }

        [Test]
        public void Un_objet_deja_possede_n_est_pas_rachete()
        {
            var shop = Build();
            var wallet = new Wallet(500);
            var inventory = new DecorInventory();

            shop.Buy("panier", wallet, inventory, 0);
            var soldeApres = wallet.Coins;

            Assert.AreEqual(PurchaseResult.AlreadyOwned, shop.Buy("panier", wallet, inventory, 0));
            Assert.AreEqual(soldeApres, wallet.Coins, "Un rachat ne doit rien débiter.");
            Assert.AreEqual(1, inventory.Count);
        }

        [Test]
        public void Sans_assez_de_pieces_rien_n_est_debite()
        {
            var shop = Build();
            var wallet = new Wallet(50);
            var inventory = new DecorInventory();

            Assert.AreEqual(PurchaseResult.NotEnoughCoins, shop.Buy("panier", wallet, inventory, 0));
            Assert.AreEqual(50, wallet.Coins);
            Assert.IsFalse(inventory.Owns("panier"));
        }

        [Test]
        public void Un_objet_verrouille_par_le_prestige_affiche_la_bonne_raison()
        {
            var shop = Build();
            var wallet = new Wallet(1000);
            var inventory = new DecorInventory();

            Assert.AreEqual(PurchaseResult.PrestigeTooLow, shop.Buy("fauteuil", wallet, inventory, 3));
            Assert.AreEqual(1000, wallet.Coins);

            Assert.AreEqual(PurchaseResult.Ok, shop.Buy("fauteuil", wallet, inventory, 6));
        }

        [Test]
        public void Une_recompense_ne_s_achete_pas()
        {
            var shop = Build();
            var wallet = new Wallet(9999);
            var inventory = new DecorInventory();

            Assert.AreEqual(PurchaseResult.NotForSale, shop.Buy("trophee", wallet, inventory, 10));
            Assert.AreEqual(9999, wallet.Coins);
        }

        [Test]
        public void Une_recompense_s_octroie_sans_payer()
        {
            var shop = Build();
            var inventory = new DecorInventory();

            Assert.IsTrue(shop.Grant("trophee", inventory));
            Assert.IsTrue(inventory.Owns("trophee"));
            Assert.IsFalse(shop.Grant("trophee", inventory), "Octroyer deux fois doit échouer.");
        }

        [Test]
        public void L_etalage_ne_montre_que_les_objets_achetables_du_bon_palier()
        {
            var shop = Build();

            var debut = shop.GetShelf(0);
            Assert.AreEqual(2, debut.Count, "Le fauteuil et les récompenses ne doivent pas y être.");
            Assert.AreEqual("lampe", debut[0].ItemId, "L'étalage est trié par prix croissant.");

            Assert.AreEqual(3, shop.GetShelf(6).Count);
        }

        [Test]
        public void Le_tirage_de_recompense_evite_ce_qu_on_possede_deja()
        {
            var shop = Build();
            var inventory = new DecorInventory();

            var premier = shop.RollReward(DecorSource.RecompenseSejourParfait, inventory, 0);
            Assert.IsNotNull(premier);

            shop.Grant(premier.ItemId, inventory);

            Assert.IsNull(shop.RollReward(DecorSource.RecompenseSejourParfait, inventory, 0),
                "Une fois tout possédé, le tirage doit renvoyer null au lieu de boucler.");
        }

        [Test]
        public void Un_objet_inconnu_est_signale()
        {
            var shop = Build();

            Assert.AreEqual(PurchaseResult.UnknownItem,
                shop.Buy("licorne", new Wallet(100), new DecorInventory(), 0));
        }
    }
}
