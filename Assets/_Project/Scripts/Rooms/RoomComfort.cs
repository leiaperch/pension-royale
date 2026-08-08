using System.Collections.Generic;
using PensionRoyale.Dogs;
using PensionRoyale.Shop;
using UnityEngine;

namespace PensionRoyale.Rooms
{
    /// <summary>Raison d'un refus de pose de décoration.</summary>
    public enum DecorPlacementResult
    {
        Ok,
        NotOwned,
        NoFreeSlot,
        AlreadyInRoom,
        UnknownRoom,
        UnknownItem,
        RoomLocked
    }

    /// <summary>
    /// Effet des décorations posées dans une chambre. Ticket J1-17 et J1-18.
    ///
    /// Le confort ralentit la dégradation des besoins : c'est ce qui fait qu'acheter des
    /// décos sert à quelque chose au-delà du prestige, et donc que dépenser ses pièces
    /// est un vrai choix plutôt qu'un achat de vitrine.
    /// </summary>
    public static class RoomComfort
    {
        /// <summary>
        /// Plancher du multiplicateur cumulé. Sans lui, empiler assez d'objets figerait
        /// complètement les besoins et il n'y aurait plus rien à faire dans le jeu.
        /// </summary>
        public const float MinMultiplier = 0.45f;

        /// <summary>
        /// Multiplicateur de dégradation apporté par les objets posés dans la chambre.
        /// Inférieur à 1 = les besoins tombent moins vite.
        /// </summary>
        public static float GetMultiplier(RoomState room, DecorShop shop, NeedType need)
        {
            if (room == null || shop == null)
            {
                return 1f;
            }

            var multiplier = 1f;

            for (var i = 0; i < room.DecorItemIds.Count; i++)
            {
                var item = shop.Get(room.DecorItemIds[i]);

                if (item != null)
                {
                    multiplier *= item.GetComfortMultiplier(need);
                }
            }

            return Mathf.Max(multiplier, MinMultiplier);
        }

        /// <summary>Prestige apporté par la chambre, somme des objets qui y sont posés.</summary>
        public static int GetPrestige(RoomState room, DecorShop shop)
        {
            if (room == null || shop == null)
            {
                return 0;
            }

            var total = 0;

            for (var i = 0; i < room.DecorItemIds.Count; i++)
            {
                var item = shop.Get(room.DecorItemIds[i]);

                if (item != null)
                {
                    total += item.PrestigeValue;
                }
            }

            return total;
        }

        /// <summary>Prestige total de la pension, toutes chambres confondues.</summary>
        public static int GetTotalPrestige(IReadOnlyList<RoomState> rooms, DecorShop shop)
        {
            if (rooms == null)
            {
                return 0;
            }

            var total = 0;

            for (var i = 0; i < rooms.Count; i++)
            {
                total += GetPrestige(rooms[i], shop);
            }

            return total;
        }
    }
}
