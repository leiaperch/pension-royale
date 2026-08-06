using System;
using UnityEngine;

namespace PensionRoyale.Economy
{
    /// <summary>
    /// Bourse de la pension. Ticket J1-16.
    ///
    /// Toute dépense passe par <see cref="TrySpend"/>, qui refuse proprement au lieu de
    /// laisser le solde devenir négatif. C'est le seul point de sortie d'argent du jeu :
    /// si un jour un compteur part en vrille, il n'y a qu'un endroit à regarder.
    /// </summary>
    [Serializable]
    public class Wallet
    {
        [SerializeField] private int coins;
        [SerializeField] private int contestTickets;

        public Wallet() { }

        public Wallet(int startingCoins, int startingTickets = 0)
        {
            coins = Mathf.Max(0, startingCoins);
            contestTickets = Mathf.Max(0, startingTickets);
        }

        public int Coins => coins;
        public int ContestTickets => contestTickets;

        /// <summary>Levé après tout mouvement, avec le nouveau solde en pièces.</summary>
        public event Action<int> CoinsChanged;

        public event Action<int> TicketsChanged;

        public void AddCoins(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            coins += amount;
            CoinsChanged?.Invoke(coins);
        }

        public void AddTickets(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            contestTickets += amount;
            TicketsChanged?.Invoke(contestTickets);
        }

        public bool CanAfford(int price) => price <= 0 || coins >= price;

        /// <summary>
        /// Retire des pièces si le solde le permet. Renvoie false sans rien changer
        /// sinon : à l'appelant d'afficher le refus, pas à la bourse.
        /// </summary>
        public bool TrySpend(int price)
        {
            if (price < 0)
            {
                Debug.LogError($"[Wallet] Prix négatif ({price}), dépense refusée.");
                return false;
            }

            if (price == 0)
            {
                return true;
            }

            if (coins < price)
            {
                return false;
            }

            coins -= price;
            CoinsChanged?.Invoke(coins);
            return true;
        }

        public bool TrySpendTickets(int price)
        {
            if (price < 0 || contestTickets < price)
            {
                return false;
            }

            contestTickets -= price;
            TicketsChanged?.Invoke(contestTickets);
            return true;
        }
    }
}
