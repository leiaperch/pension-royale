using System;
using System.Collections.Generic;
using PensionRoyale.Economy;
using UnityEngine;

namespace PensionRoyale.Shop
{
    /// <summary>Issue d'un achat, à afficher telle quelle à la joueuse.</summary>
    public enum PurchaseResult
    {
        Ok,
        AlreadyOwned,
        NotEnoughCoins,
        PrestigeTooLow,
        NotForSale,
        UnknownItem
    }

    /// <summary>
    /// Ce que possède la pension. Ticket J1-17.
    ///
    /// Un objet possédé l'est une fois pour toutes : la boutique n'est pas un stock, elle
    /// débloque des objets. Ça évite qu'on rachète par erreur, et ça rend la liste des
    /// objets lisible d'un coup d'œil.
    /// </summary>
    [Serializable]
    public class DecorInventory
    {
        [SerializeField] private List<string> ownedItemIds = new List<string>();

        public IReadOnlyList<string> OwnedItemIds => ownedItemIds;
        public int Count => ownedItemIds.Count;

        public bool Owns(string itemId) => !string.IsNullOrEmpty(itemId) && ownedItemIds.Contains(itemId);

        /// <summary>Ajoute un objet. Renvoie false s'il était déjà possédé.</summary>
        public bool Add(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || ownedItemIds.Contains(itemId))
            {
                return false;
            }

            ownedItemIds.Add(itemId);
            return true;
        }
    }

    /// <summary>
    /// Catalogue et règles d'achat. Ticket J1-17.
    ///
    /// Aucun prix n'est écrit ici : tout vient des assets, conformément au critère du
    /// ticket J1-16. Cette classe ne fait qu'appliquer des règles.
    /// </summary>
    public class DecorShop
    {
        private readonly Dictionary<string, DecorItem> _items = new Dictionary<string, DecorItem>();

        public DecorShop(IEnumerable<DecorItem> items)
        {
            if (items == null)
            {
                return;
            }

            foreach (var item in items)
            {
                if (item == null)
                {
                    continue;
                }

                if (_items.ContainsKey(item.ItemId))
                {
                    Debug.LogError($"[Shop] Identifiant d'objet en double : {item.ItemId}");
                    continue;
                }

                _items.Add(item.ItemId, item);
            }
        }

        public int Count => _items.Count;

        public DecorItem Get(string itemId) =>
            itemId != null && _items.TryGetValue(itemId, out var item) ? item : null;

        /// <summary>
        /// Objets visibles en boutique au prestige donné, possédés compris : masquer ce
        /// qu'on possède déjà donnerait l'impression que le catalogue rétrécit.
        /// </summary>
        public List<DecorItem> GetShelf(int prestige)
        {
            var shelf = new List<DecorItem>();

            foreach (var item in _items.Values)
            {
                if (item.IsPurchasable && item.PrestigeRequired <= prestige)
                {
                    shelf.Add(item);
                }
            }

            shelf.Sort((a, b) => a.Price.CompareTo(b.Price));
            return shelf;
        }

        /// <summary>Vérifie un achat sans le faire, pour griser le bouton et dire pourquoi.</summary>
        public PurchaseResult CanBuy(string itemId, Wallet wallet, DecorInventory inventory, int prestige)
        {
            var item = Get(itemId);

            if (item == null)
            {
                return PurchaseResult.UnknownItem;
            }

            if (inventory != null && inventory.Owns(itemId))
            {
                return PurchaseResult.AlreadyOwned;
            }

            if (!item.IsPurchasable)
            {
                return PurchaseResult.NotForSale;
            }

            if (item.PrestigeRequired > prestige)
            {
                return PurchaseResult.PrestigeTooLow;
            }

            if (wallet == null || !wallet.CanAfford(item.Price))
            {
                return PurchaseResult.NotEnoughCoins;
            }

            return PurchaseResult.Ok;
        }

        /// <summary>
        /// Achète. L'argent n'est débité que si tout est bon, et l'objet n'est ajouté que
        /// si le débit a réussi : à aucun moment on ne peut payer sans recevoir.
        /// </summary>
        public PurchaseResult Buy(string itemId, Wallet wallet, DecorInventory inventory, int prestige)
        {
            var check = CanBuy(itemId, wallet, inventory, prestige);

            if (check != PurchaseResult.Ok)
            {
                return check;
            }

            var item = Get(itemId);

            if (!wallet.TrySpend(item.Price))
            {
                return PurchaseResult.NotEnoughCoins;
            }

            inventory.Add(itemId);
            return PurchaseResult.Ok;
        }

        /// <summary>
        /// Octroie un objet sans le faire payer : récompense de séjour parfait ou de
        /// concours. Renvoie false s'il était déjà possédé.
        /// </summary>
        public bool Grant(string itemId, DecorInventory inventory)
        {
            return Get(itemId) != null && inventory != null && inventory.Add(itemId);
        }

        /// <summary>
        /// Tire une récompense parmi les objets non possédés d'une source donnée.
        /// Renvoie null si la joueuse les a déjà tous.
        /// </summary>
        public DecorItem RollReward(DecorSource source, DecorInventory inventory, int seed)
        {
            var pool = new List<DecorItem>();

            foreach (var item in _items.Values)
            {
                if (item.Source == source && (inventory == null || !inventory.Owns(item.ItemId)))
                {
                    pool.Add(item);
                }
            }

            if (pool.Count == 0)
            {
                return null;
            }

            pool.Sort((a, b) => string.CompareOrdinal(a.ItemId, b.ItemId));
            return pool[Mathf.Abs(seed) % pool.Count];
        }
    }
}
