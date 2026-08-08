using System.Collections.Generic;
using PensionRoyale.Rooms;
using UnityEngine;

namespace PensionRoyale.UI
{
    /// <summary>
    /// Ce qui manque pour ouvrir une pièce encore verrouillée.
    ///
    /// <see cref="PensionGame.UnlockRoom"/> ne rend qu'un booléen : il refuse sans dire
    /// pourquoi, alors que les deux refus n'appellent pas du tout le même geste. Manquer
    /// de pièces se règle en jouant ; manquer de prestige **ne se règle qu'en décorant**,
    /// puisque le prestige est la somme des décorations posées et rien d'autre. Attendre
    /// n'y change jamais rien, et c'est exactement ce qu'une joueuse suppose.
    ///
    /// Le calcul vit ici et pas dans l'écran : c'est la seule règle de l'agrandissement
    /// que l'interface a le droit de connaître, et elle mérite d'être lisible d'un bloc.
    /// </summary>
    public readonly struct RoomUnlockOffer
    {
        public readonly RoomDefinition Definition;

        /// <summary>Prestige et pièces au moment où l'offre a été relevée.</summary>
        private readonly int _prestige;
        private readonly int _coins;

        public RoomUnlockOffer(RoomDefinition definition, int prestige, int coins)
        {
            Definition = definition;
            _prestige = prestige;
            _coins = coins;
        }

        public string RoomId => Definition.RoomId;

        public int MissingPrestige => Mathf.Max(0, Definition.PrestigeRequired - _prestige);
        public int MissingCoins => Mathf.Max(0, Definition.UnlockPrice - _coins);

        public bool Affordable => MissingPrestige == 0 && MissingCoins == 0;

        /// <summary>
        /// Le motif du refus, tel qu'il s'affiche sur la fiche. Le prestige passe devant
        /// quand les deux manquent : c'est le verrou le plus long à lever, et celui qui
        /// demande de changer de geste.
        /// </summary>
        public string Refusal
        {
            get
            {
                if (MissingPrestige > 0)
                {
                    return $"Prestige {Definition.PrestigeRequired}\ntu en as {_prestige}";
                }

                return MissingCoins > 0 ? $"Il manque\n{MissingCoins} pièces" : "";
            }
        }

        /// <summary>Vrai dès qu'une pièce au moins attend du prestige, pas des sous.</summary>
        public static bool AnyWaitsOnPrestige(IReadOnlyList<RoomUnlockOffer> offers)
        {
            for (var i = 0; i < offers.Count; i++)
            {
                if (offers[i].MissingPrestige > 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Les pièces encore fermées, la plus proche d'être ouverte en tête. On trie par
        /// prestige requis puis par prix : la joueuse lit ainsi son agrandissement dans
        /// l'ordre où il va lui arriver, et non dans celui des assets.
        /// </summary>
        public static List<RoomUnlockOffer> Collect(PensionRooms rooms, int prestige, int coins)
        {
            var offers = new List<RoomUnlockOffer>();

            if (rooms == null)
            {
                return offers;
            }

            var states = rooms.States;

            for (var i = 0; i < states.Count; i++)
            {
                if (states[i].Unlocked)
                {
                    continue;
                }

                var definition = rooms.GetDefinition(states[i].RoomId);

                if (definition == null)
                {
                    continue;
                }

                offers.Add(new RoomUnlockOffer(definition, prestige, coins));
            }

            offers.Sort((a, b) =>
            {
                var byPrestige = a.Definition.PrestigeRequired.CompareTo(b.Definition.PrestigeRequired);
                return byPrestige != 0
                    ? byPrestige
                    : a.Definition.UnlockPrice.CompareTo(b.Definition.UnlockPrice);
            });

            return offers;
        }
    }
}
