using System;
using System.Collections.Generic;
using System.Text;
using PensionRoyale.Dogs;
using PensionRoyale.Rooms;
using PensionRoyale.Saves;
using PensionRoyale.Shop;
using PensionRoyale.Stays;
using UnityEngine;

namespace PensionRoyale.Balancing
{
    /// <summary>Comment se comporte la joueuse simulée.</summary>
    public struct PlayStyle
    {
        /// <summary>Part des tâches accomplies avant le départ du chien, de 0 à 1.</summary>
        public float diligence;

        /// <summary>Dépense-t-elle ses pièces dès qu'elle peut ?</summary>
        public bool spendsEagerly;

        public static PlayStyle Attentive => new PlayStyle { diligence = 0.95f, spendsEagerly = true };
        public static PlayStyle Moyenne => new PlayStyle { diligence = 0.7f, spendsEagerly = true };
        public static PlayStyle Distraite => new PlayStyle { diligence = 0.4f, spendsEagerly = false };
    }

    /// <summary>Photographie de la partie à un instant donné.</summary>
    public struct EconomySnapshot
    {
        public int hour;
        public int coins;
        public int prestige;
        public int dogsServed;
        public int totalEarned;
        public int totalSpent;
        public int roomsUnlocked;
        public int decorOwned;
    }

    /// <summary>
    /// Déroule une partie sans écran pour voir si l'économie tient. Préparation du
    /// ticket J4-02.
    ///
    /// Fait maintenant plutôt qu'après avoir construit les écrans : découvrir qu'on gagne
    /// dix fois trop d'argent coûte un réglage de tableur aujourd'hui, et une refonte de
    /// la progression dans trois semaines.
    ///
    /// Ce n'est pas un test de plaisir de jeu, seulement de courbe : est-ce qu'on peut
    /// progresser sans s'ennuyer, et sans que tout soit acheté au bout de deux heures.
    /// </summary>
    public class EconomySimulator
    {
        private readonly BreedDatabase _breeds;
        private readonly TraitTable _traits;
        private readonly NeedSettings _needs;
        private readonly List<RoomDefinition> _rooms;
        private readonly List<DecorItem> _decor;

        public EconomySimulator(BreedDatabase breeds, TraitTable traits, NeedSettings needs,
            IEnumerable<RoomDefinition> rooms, IEnumerable<DecorItem> decor)
        {
            _breeds = breeds;
            _traits = traits;
            _needs = needs;
            _rooms = new List<RoomDefinition>(rooms ?? new RoomDefinition[0]);
            _decor = new List<DecorItem>(decor ?? new DecorItem[0]);
        }

        /// <summary>
        /// Simule <paramref name="hours"/> heures de jeu et renvoie une photographie
        /// par heure.
        /// </summary>
        public List<EconomySnapshot> Run(int hours, PlayStyle style, DateTime startUtc)
        {
            var game = new PensionGame(new SaveGame(), _breeds, _traits, _needs, _rooms, _decor);
            var snapshots = new List<EconomySnapshot>(hours + 1);

            var served = 0;
            var earned = 0;
            var spent = 0;
            var startingCoins = game.Wallet.Coins;

            game.Queue.LastRefillUtc = startUtc;

            for (var hour = 0; hour <= hours; hour++)
            {
                var now = startUtc.AddHours(hour);
                game.Tick(now);

                // 1. Accepter tout ce qu'on peut loger.
                for (var i = game.Queue.Count - 1; i >= 0; i--)
                {
                    var candidate = game.Queue.Candidates[i];

                    if (game.CanAccept(candidate.CandidateId) == AcceptResult.Ok)
                    {
                        game.Accept(candidate.CandidateId, now, out _);
                    }
                }

                // 2. S'occuper des chiens, selon l'assiduité de la joueuse simulée.
                foreach (var dog in game.Save.Dogs)
                {
                    var stay = game.Save.FindStay(dog.Id);

                    if (stay == null)
                    {
                        continue;
                    }

                    foreach (var task in stay.Tasks)
                    {
                        // Une tâche par heure et par ligne, tant que l'assiduité suit.
                        if (!task.IsDone && Deterministic(stay.BackgroundSeed, hour, task.Type) < style.diligence)
                        {
                            task.Advance();
                            RefillNeed(dog, task.Type);
                        }
                    }
                }

                // 3. Faire partir ceux qui ont fini, et encaisser.
                for (var i = game.Save.Dogs.Count - 1; i >= 0; i--)
                {
                    var dog = game.Save.Dogs[i];
                    var stay = game.Save.FindStay(dog.Id);

                    if (stay != null && stay.CanConclude(now) && game.EndStay(dog.Id, out var payment))
                    {
                        earned += payment.total;
                        served++;
                    }
                }

                // 4. Dépenser : d'abord les chambres, puis la déco la moins chère.
                if (style.spendsEagerly)
                {
                    spent += SpendWhatWeCan(game);
                }

                snapshots.Add(new EconomySnapshot
                {
                    hour = hour,
                    coins = game.Wallet.Coins,
                    prestige = game.Prestige,
                    dogsServed = served,
                    totalEarned = earned,
                    totalSpent = spent,
                    roomsUnlocked = game.Rooms.UnlockedCount,
                    decorOwned = game.Save.Inventory.Count
                });
            }

            // Contrôle de cohérence : ce qui rentre moins ce qui sort doit se retrouver
            // dans la bourse. Un écart signale une fuite quelque part.
            var expected = startingCoins + earned - spent;

            if (expected != game.Wallet.Coins)
            {
                Debug.LogWarning($"[Simulation] Écart de trésorerie : attendu {expected}, " +
                                 $"trouvé {game.Wallet.Coins}.");
            }

            return snapshots;
        }

        private static int SpendWhatWeCan(PensionGame game)
        {
            var spent = 0;

            foreach (var state in game.Rooms.States)
            {
                if (state.Unlocked)
                {
                    continue;
                }

                var definition = game.Rooms.GetDefinition(state.RoomId);

                if (definition != null && game.Wallet.Coins >= definition.UnlockPrice &&
                    game.UnlockRoom(state.RoomId))
                {
                    spent += definition.UnlockPrice;
                }
            }

            foreach (var item in game.Shop.GetShelf(game.Prestige))
            {
                if (game.Save.Inventory.Owns(item.ItemId))
                {
                    continue;
                }

                if (game.BuyDecor(item.ItemId) == PurchaseResult.Ok)
                {
                    spent += item.Price;
                    PlaceAnywhere(game, item.ItemId);
                }
            }

            return spent;
        }

        private static void PlaceAnywhere(PensionGame game, string itemId)
        {
            foreach (var state in game.Rooms.States)
            {
                if (state.Unlocked &&
                    game.PlaceDecor(state.RoomId, itemId) == DecorPlacementResult.Ok)
                {
                    return;
                }
            }
        }

        private static void RefillNeed(DogInstance dog, StayTaskType type)
        {
            switch (type)
            {
                case StayTaskType.Bath: dog.SetNeed(NeedType.Cleanliness, 1f); break;
                case StayTaskType.Feed: dog.AddNeed(NeedType.Hunger, 0.5f); break;
                case StayTaskType.Play: dog.AddNeed(NeedType.Play, 0.6f); break;
                case StayTaskType.Groom: dog.SetNeed(NeedType.Grooming, 1f); break;
                case StayTaskType.Social: dog.AddNeed(NeedType.Play, 0.4f); break;
                case StayTaskType.Walk: dog.AddNeed(NeedType.Play, 0.5f); break;
            }
        }

        /// <summary>
        /// Pseudo-aléatoire reproductible : deux exécutions de la même simulation doivent
        /// donner exactement le même rapport, sinon on ne peut rien comparer.
        ///
        /// La graine ne doit surtout **pas** venir de l'identifiant du chien : c'est un
        /// GUID tiré au hasard à chaque exécution, et la simulation divergeait d'un
        /// lancement à l'autre. On part de la graine de background, elle-même déterministe.
        /// </summary>
        private static float Deterministic(int stableSeed, int hour, StayTaskType type)
        {
            unchecked
            {
                var hash = stableSeed;
                hash = hash * 31 + hour;
                hash = hash * 31 + (int)type;
                return Mathf.Abs(hash % 1000) / 1000f;
            }
        }

        /// <summary>Rapport lisible, à coller dans un tableur ou dans la console.</summary>
        public static string Report(List<EconomySnapshot> snapshots, string title)
        {
            var builder = new StringBuilder();
            builder.AppendLine($"=== {title} ===");
            builder.AppendLine("heure ; pièces ; prestige ; chiens servis ; gagné ; dépensé ; chambres ; décos");

            for (var i = 0; i < snapshots.Count; i++)
            {
                // Une ligne toutes les deux heures, plus la dernière : un rapport de
                // quarante lignes ne se lit pas.
                if (i % 2 != 0 && i != snapshots.Count - 1)
                {
                    continue;
                }

                var s = snapshots[i];
                builder.AppendLine($"{s.hour} ; {s.coins} ; {s.prestige} ; {s.dogsServed} ; " +
                                   $"{s.totalEarned} ; {s.totalSpent} ; {s.roomsUnlocked} ; {s.decorOwned}");
            }

            return builder.ToString();
        }
    }
}
