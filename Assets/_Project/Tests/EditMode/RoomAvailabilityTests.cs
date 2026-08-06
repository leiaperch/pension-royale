using System.Collections.Generic;
using NUnit.Framework;
using PensionRoyale.Dogs;
using PensionRoyale.Rooms;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>
    /// Garde l'invariant le plus important du contenu : **toute race qui peut se
    /// présenter doit pouvoir être logée**.
    ///
    /// Écrit après un blocage total découvert en jouant : au prestige 0 la seule race
    /// disponible était un grand chien, et les deux seules chambres gratuites
    /// n'acceptaient que du petit et du moyen. Aucun chien ne pouvait entrer, et rien
    /// dans le code ne le signalait.
    /// </summary>
    public class RoomAvailabilityTests
    {
        private const string BreedDir = "Assets/_Project/ScriptableObjects/Breeds";
        private const string RoomDir = "Assets/_Project/ScriptableObjects/Rooms";

        private static List<T> LoadAll<T>(string folder) where T : Object
        {
            var result = new List<T>();

            foreach (var guid in AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { folder }))
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));

                if (asset != null)
                {
                    result.Add(asset);
                }
            }

            return result;
        }

        [Test]
        public void Toute_race_disponible_a_un_prestige_donne_peut_etre_logee()
        {
            var breeds = LoadAll<BreedDefinition>(BreedDir);
            var rooms = LoadAll<RoomDefinition>(RoomDir);

            Assert.IsNotEmpty(breeds, "Lancer d'abord la génération des races.");
            Assert.IsNotEmpty(rooms, "Lancer d'abord la génération des chambres.");

            for (var prestige = 0; prestige <= 10; prestige++)
            {
                foreach (var breed in breeds)
                {
                    if (breed.PrestigeRequired > prestige)
                    {
                        continue;
                    }

                    var housed = false;

                    foreach (var room in rooms)
                    {
                        // Une chambre est atteignable si elle est gratuite ou si son
                        // palier de prestige est déjà franchi : dans les deux cas la
                        // joueuse peut finir par l'avoir.
                        if (room.Kind == RoomKind.Pension && room.PrestigeRequired <= prestige &&
                            room.Accepts(breed.Size))
                        {
                            housed = true;
                            break;
                        }
                    }

                    Assert.IsTrue(housed,
                        $"Au prestige {prestige}, « {breed.DisplayName} » ({breed.Size}) peut se " +
                        "présenter mais aucune chambre atteignable ne l'accepte.");
                }
            }
        }

        [Test]
        public void Au_demarrage_une_chambre_gratuite_accepte_toute_race_de_depart()
        {
            var breeds = LoadAll<BreedDefinition>(BreedDir);
            var rooms = LoadAll<RoomDefinition>(RoomDir);

            foreach (var breed in breeds)
            {
                if (breed.PrestigeRequired > 0)
                {
                    continue;
                }

                var housed = false;

                foreach (var room in rooms)
                {
                    if (room.Kind == RoomKind.Pension && room.UnlockPrice <= 0 &&
                        room.PrestigeRequired <= 0 && room.Accepts(breed.Size))
                    {
                        housed = true;
                        break;
                    }
                }

                Assert.IsTrue(housed,
                    $"« {breed.DisplayName} » se présente dès la première seconde mais aucune " +
                    "chambre déjà débloquée ne peut l'accueillir. Partie bloquée.");
            }
        }
    }
}
