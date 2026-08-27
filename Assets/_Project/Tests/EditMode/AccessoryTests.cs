using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using PensionRoyale.Dogs;
using PensionRoyale.Shop;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>
    /// Le catalogue d'accessoires reconstruit des noms de maillage à partir d'un motif.
    /// Un motif faux ne plante pas : il allume simplement rien, et l'accessoire acheté
    /// n'apparaît jamais. Ces tests confrontent donc chaque nom reconstruit à ce que la
    /// coque contient réellement.
    /// </summary>
    public class AccessoryTests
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

        private static HashSet<string> ShellMeshes()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/Dog.prefab");

            Assert.IsNotNull(prefab, "La coque du chien doit exister.");

            var names = new HashSet<string>();

            foreach (var part in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                names.Add(part.gameObject.name);
            }

            return names;
        }

        private BreedDefinition Breed(string meshName, DogSize size)
        {
            var breed = ScriptableObject.CreateInstance<BreedDefinition>();
            _assets.Add(breed);

            var so = new SerializedObject(breed);
            so.FindProperty("meshObjectName").stringValue = meshName;
            so.FindProperty("size").enumValueIndex = (int)size;
            so.ApplyModifiedPropertiesWithoutUndo();
            return breed;
        }

        private DogAccessory Accessory(AccessorySlot slot, string meshType)
        {
            var accessory = ScriptableObject.CreateInstance<DogAccessory>();
            _assets.Add(accessory);

            typeof(DogAccessory).GetField("slot", Hidden).SetValue(accessory, slot);
            typeof(DogAccessory).GetField("meshType", Hidden).SetValue(accessory, meshType);
            return accessory;
        }

        [Test]
        public void La_famille_se_deduit_du_nom_du_maillage()
        {
            Assert.AreEqual("GoldenRetriever",
                Breed("SK_Animal_Dog_GoldenRetriever_01", DogSize.Large).AccessoryFamily);
            Assert.AreEqual("Shiba",
                Breed("SK_Animal_Dog_Shiba_01", DogSize.Small).AccessoryFamily);
        }

        [Test]
        public void Un_nom_de_maillage_vide_ne_plante_pas()
        {
            Assert.AreEqual(string.Empty, Breed("", DogSize.Medium).AccessoryFamily);
            Assert.AreEqual(string.Empty, Breed("nimportequoi", DogSize.Medium).AccessoryFamily);
        }

        [Test]
        public void Chaque_gilet_resolu_existe_vraiment_sur_la_coque()
        {
            var meshes = ShellMeshes();

            // Les quatre races du catalogue, et les six gilets du pack.
            foreach (var family in new[] { "GoldenRetriever", "Husky", "Shiba", "Dalmatian" })
            {
                var breed = Breed($"SK_Animal_Dog_{family}_01", DogSize.Medium);

                foreach (var type in new[] { "Rescue", "Police", "HighVis", "Military", "Saddle", "War" })
                {
                    var resolved = Accessory(AccessorySlot.Corps, type).ResolveMeshName(breed);

                    Assert.IsTrue(meshes.Contains(resolved),
                        $"Le maillage « {resolved} » n'existe pas sur la coque. " +
                        "L'accessoire serait vendu et n'apparaîtrait jamais.");
                }
            }
        }

        [Test]
        public void Chaque_accessoire_de_tete_resolu_existe_vraiment()
        {
            var meshes = ShellMeshes();

            foreach (var size in new[] { DogSize.Small, DogSize.Medium, DogSize.Large })
            {
                var breed = Breed("SK_Animal_Dog_Husky_01", size);

                foreach (var type in new[] { "Goggles", "Muzzle", "Straps", "GasMask" })
                {
                    var resolved = Accessory(AccessorySlot.Tete, type).ResolveMeshName(breed);

                    Assert.IsTrue(meshes.Contains(resolved),
                        $"Le maillage « {resolved} » n'existe pas sur la coque.");
                }
            }
        }

        /// <summary>
        /// Les quatre races du test précédent sont écrites à la main et ne couvrent pas
        /// le catalogue réel : <c>Breed_berger_allemand.asset</c>, ajouté après ce fichier,
        /// a pour maillage « SK_Animal_Dog_GermanShepherd_01 », dont la famille déduite est
        /// « GermanShepherd ». Or le pack ne décline le berger allemand qu'en « Shepherd »,
        /// et seulement en « _02 » — mesuré directement dans <c>Dog.prefab</c>, où
        /// « SK_Chr_Attach_Vest_HighVis_GermanShepherd_01 » n'existe pas, mais
        /// « SK_Chr_Attach_Vest_HighVis_Shepherd_02 » si. Un accessoire vendu pour cette
        /// race s'essayait donc dans le vide, sans la moindre erreur.
        ///
        /// Ce test scanne les vraies races du projet, pas une liste recopiée : c'est ce
        /// qui l'aurait attrapé avant qu'une joueuse ne l'attrape à sa place.
        /// </summary>
        [Test]
        public void Chaque_race_reelle_du_projet_resout_ses_gilets_vers_un_maillage_existant()
        {
            var meshes = ShellMeshes();
            var guids = AssetDatabase.FindAssets("t:BreedDefinition");

            Assert.Greater(guids.Length, 0, "Aucune race trouvée : le catalogue est-il au bon endroit ?");

            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var breed = AssetDatabase.LoadAssetAtPath<BreedDefinition>(path);

                if (breed == null || string.IsNullOrEmpty(breed.AccessoryFamily))
                {
                    continue;
                }

                foreach (var type in new[] { "Rescue", "Police", "HighVis", "Military", "Saddle", "War" })
                {
                    var resolved = Accessory(AccessorySlot.Corps, type).ResolveMeshName(breed);

                    if (string.IsNullOrEmpty(resolved))
                    {
                        continue;
                    }

                    Assert.IsTrue(meshes.Contains(resolved),
                        $"« {breed.BreedId} » ({path}) : le maillage « {resolved} » n'existe pas " +
                        "sur la coque. L'accessoire serait vendu et l'essayage n'afficherait rien.");
                }
            }
        }

        [Test]
        public void Une_race_sans_famille_ne_resout_aucun_gilet()
        {
            var resolved = Accessory(AccessorySlot.Corps, "Rescue").ResolveMeshName(Breed("", DogSize.Medium));

            Assert.AreEqual(string.Empty, resolved,
                "Mieux vaut ne rien résoudre qu'un nom inventé : le second allumerait " +
                "un maillage au hasard ou rien du tout, sans qu'on sache lequel.");
        }
    }
}
