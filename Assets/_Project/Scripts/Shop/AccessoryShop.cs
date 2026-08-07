using System.Collections.Generic;
using PensionRoyale.Dogs;
using PensionRoyale.Economy;
using UnityEngine;

namespace PensionRoyale.Shop
{
    /// <summary>
    /// Catalogue et règles d'achat des accessoires à porter. Ticket J1-17.
    ///
    /// Séparé de <see cref="DecorShop"/> et non fondu dedans, parce que les deux ne
    /// répondent pas aux mêmes questions. Une décoration appartient à une **pièce** et agit
    /// sur le confort ; un accessoire appartient à un **chien** et occupe un emplacement
    /// dont un seul objet peut être occupé à la fois. Les mélanger aurait donné une classe
    /// dont la moitié des méthodes ne s'appliquent qu'à la moitié des objets.
    /// </summary>
    public class AccessoryShop
    {
        private readonly Dictionary<string, DogAccessory> _items =
            new Dictionary<string, DogAccessory>();

        public AccessoryShop(IEnumerable<DogAccessory> items)
        {
            if (items == null)
            {
                return;
            }

            foreach (var item in items)
            {
                if (item == null || string.IsNullOrEmpty(item.AccessoryId))
                {
                    continue;
                }

                if (_items.ContainsKey(item.AccessoryId))
                {
                    Debug.LogError($"[Boutique] Deux accessoires portent l'identifiant " +
                                   $"« {item.AccessoryId} ». Le second est ignoré.", item);
                    continue;
                }

                _items.Add(item.AccessoryId, item);
            }
        }

        public int Count => _items.Count;

        public DogAccessory Get(string accessoryId) =>
            accessoryId != null && _items.TryGetValue(accessoryId, out var item) ? item : null;

        /// <summary>
        /// Tout ce qui est portable par ce chien, trié par prix.
        ///
        /// Filtré sur la race : le pack ne coud pas tous les gilets sur tous les corps, et
        /// proposer à l'achat un accessoire qui n'apparaîtrait jamais est pire que ne pas
        /// le proposer du tout.
        /// </summary>
        public List<DogAccessory> GetShelf(BreedDefinition breed)
        {
            var shelf = new List<DogAccessory>();

            foreach (var item in _items.Values)
            {
                if (!string.IsNullOrEmpty(item.ResolveMeshName(breed)))
                {
                    shelf.Add(item);
                }
            }

            shelf.Sort((a, b) => a.Price.CompareTo(b.Price));
            return shelf;
        }

        public PurchaseResult CanBuy(string accessoryId, Wallet wallet, DecorInventory inventory)
        {
            var item = Get(accessoryId);

            if (item == null)
            {
                return PurchaseResult.UnknownItem;
            }

            if (inventory != null && inventory.Owns(accessoryId))
            {
                return PurchaseResult.AlreadyOwned;
            }

            if (wallet == null || wallet.Coins < item.Price)
            {
                return PurchaseResult.NotEnoughCoins;
            }

            return PurchaseResult.Ok;
        }

        /// <summary>Débit et livraison, indissociables comme pour la décoration.</summary>
        public PurchaseResult Buy(string accessoryId, Wallet wallet, DecorInventory inventory)
        {
            var check = CanBuy(accessoryId, wallet, inventory);

            if (check != PurchaseResult.Ok)
            {
                return check;
            }

            if (!wallet.TrySpend(Get(accessoryId).Price))
            {
                return PurchaseResult.NotEnoughCoins;
            }

            inventory.Add(accessoryId);
            return PurchaseResult.Ok;
        }

        /// <summary>
        /// Fait porter un accessoire à un chien, en libérant d'abord son emplacement.
        ///
        /// Un seul objet par emplacement : mettre un gilet de police retire le gilet de
        /// secours. Sans cette règle, les deux maillages seraient allumés en même temps et
        /// se traverseraient — ils sont cousus sur le même corps.
        /// </summary>
        public bool Wear(DogInstance dog, string accessoryId)
        {
            var item = Get(accessoryId);

            if (dog == null || item == null)
            {
                return false;
            }

            for (var i = dog.AccessoryIds.Count - 1; i >= 0; i--)
            {
                var worn = Get(dog.AccessoryIds[i]);

                if (worn != null && worn.Slot == item.Slot)
                {
                    dog.AccessoryIds.RemoveAt(i);
                }
            }

            dog.AccessoryIds.Add(accessoryId);
            dog.AddAffinity(item.AffinityBonus);
            return true;
        }

        public bool Remove(DogInstance dog, string accessoryId) =>
            dog != null && dog.AccessoryIds.Remove(accessoryId);

        /// <summary>
        /// Les maillages à allumer sur la coque pour ce chien. Les noms sont résolus race
        /// par race : c'est le catalogue qui sait, pas la vue.
        /// </summary>
        public List<string> ResolveWornMeshes(DogInstance dog, BreedDefinition breed)
        {
            var meshes = new List<string>();

            if (dog == null)
            {
                return meshes;
            }

            foreach (var id in dog.AccessoryIds)
            {
                var item = Get(id);
                var mesh = item != null ? item.ResolveMeshName(breed) : string.Empty;

                if (!string.IsNullOrEmpty(mesh))
                {
                    meshes.Add(mesh);
                }
            }

            return meshes;
        }
    }
}
