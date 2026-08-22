using System.Collections.Generic;
using NUnit.Framework;
using PensionRoyale.Dogs;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>
    /// Les robes s'affichaient par leur index (« Robe 1 », « Robe 2 »...) faute de nom :
    /// pas ce qu'une joueuse attend d'un écran d'élevage. Vérifie que chaque race du
    /// projet nomme bien toutes ses robes, et que l'absence d'un nom ne casse jamais
    /// l'affichage.
    /// </summary>
    public class CoatNamingTests
    {
        private const string BreedDir = "Assets/_Project/ScriptableObjects/Breeds";

        private static List<BreedDefinition> LoadAllBreeds()
        {
            var result = new List<BreedDefinition>();

            foreach (var guid in AssetDatabase.FindAssets("t:BreedDefinition", new[] { BreedDir }))
            {
                var breed = AssetDatabase.LoadAssetAtPath<BreedDefinition>(AssetDatabase.GUIDToAssetPath(guid));

                if (breed != null)
                {
                    result.Add(breed);
                }
            }

            return result;
        }

        [Test]
        public void Chaque_race_du_projet_nomme_toutes_ses_robes()
        {
            var breeds = LoadAllBreeds();
            Assert.IsNotEmpty(breeds, "Aucune race trouvée : le test ne vérifie plus rien.");

            foreach (var breed in breeds)
            {
                Assert.AreEqual(breed.CoatVariants.Count, breed.CoatNames.Count,
                    $"« {breed.DisplayName} » a {breed.CoatVariants.Count} robe(s) mais " +
                    $"{breed.CoatNames.Count} nom(s) : au moins une robe s'affichera en repli.");

                foreach (var coatName in breed.CoatNames)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(coatName),
                        $"« {breed.DisplayName} » a un nom de robe vide.");
                }
            }
        }

        [Test]
        public void Un_index_de_robe_sans_nom_retombe_sur_Robe_N()
        {
            var breed = ScriptableObject.CreateInstance<BreedDefinition>();

            try
            {
                var so = new SerializedObject(breed);
                var namesProp = so.FindProperty("coatNames");
                namesProp.arraySize = 1;
                namesProp.GetArrayElementAtIndex(0).stringValue = "roux";
                so.ApplyModifiedPropertiesWithoutUndo();

                Assert.AreEqual("roux", breed.GetCoatName(0));

                // Index 5 : au-delà du seul nom renseigné, et au-delà de tout tableau
                // de robes plausible. Le repli doit rester lisible, pas planter.
                Assert.AreEqual("Robe 6", breed.GetCoatName(5));
            }
            finally
            {
                Object.DestroyImmediate(breed);
            }
        }

        [Test]
        public void Une_race_sans_aucun_nom_de_robe_retombe_toujours_sur_Robe_N()
        {
            var breed = ScriptableObject.CreateInstance<BreedDefinition>();

            try
            {
                Assert.AreEqual("Robe 1", breed.GetCoatName(0));
                Assert.AreEqual("Robe 3", breed.GetCoatName(2));
            }
            finally
            {
                Object.DestroyImmediate(breed);
            }
        }

        /// <summary>
        /// Passage de 4 à 10 races (ticket équilibrage longévité) : deux races au même
        /// identifiant s'écraseraient silencieusement dans <see cref="BreedDatabase"/>
        /// (voir <c>EnsureIndex</c>, qui journalise et ignore la seconde plutôt que de
        /// planter). Un doublon ne casserait donc jamais le jeu, seulement une race.
        /// </summary>
        [Test]
        public void Chaque_race_du_projet_a_un_identifiant_unique()
        {
            var breeds = LoadAllBreeds();
            Assert.IsNotEmpty(breeds, "Aucune race trouvée : le test ne vérifie plus rien.");

            var seen = new HashSet<string>();

            foreach (var breed in breeds)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(breed.BreedId),
                    $"« {breed.DisplayName} » n'a pas d'identifiant.");
                Assert.IsTrue(seen.Add(breed.BreedId),
                    $"Identifiant « {breed.BreedId} » utilisé par au moins deux races.");
            }
        }

        /// <summary>
        /// Le pool anime le chien en activant, à l'intérieur de la coque commune, le
        /// maillage nommé par <see cref="BreedDefinition.MeshObjectName"/> (voir
        /// commentaire de ce champ). Une race sans nom de maillage renseigné resterait
        /// invisible en jeu sans qu'aucune erreur ne le signale ailleurs.
        /// </summary>
        [Test]
        public void Chaque_race_du_projet_renseigne_son_maillage()
        {
            var breeds = LoadAllBreeds();
            Assert.IsNotEmpty(breeds, "Aucune race trouvée : le test ne vérifie plus rien.");

            foreach (var breed in breeds)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(breed.MeshObjectName),
                    $"« {breed.DisplayName} » n'a pas de maillage renseigné : invisible en jeu.");
            }
        }

        [Test]
        public void Chaque_race_du_projet_a_un_tarif_positif()
        {
            var breeds = LoadAllBreeds();
            Assert.IsNotEmpty(breeds, "Aucune race trouvée : le test ne vérifie plus rien.");

            foreach (var breed in breeds)
            {
                Assert.Greater(breed.BaseDailyFee, 0,
                    $"« {breed.DisplayName} » a un tarif nul ou négatif.");
            }
        }
    }
}
