using System.Collections.Generic;
using System.IO;
using System.Linq;
using PensionRoyale.Dogs;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Crée les 4 races du jalon 1 et leur catalogue (ticket J1-03).
    /// Rejouable : une race déjà présente est mise à jour, pas dupliquée.
    ///
    /// Les valeurs ci-dessous sont le premier jet d'équilibrage. Elles seront reprises
    /// au ticket J4-02, sur tableur et pas à l'intuition.
    /// </summary>
    public static class BreedSeeder
    {
        private const string BreedDir = "Assets/_Project/ScriptableObjects/Breeds";
        private const string DbPath = "Assets/_Project/ScriptableObjects/BreedDatabase.asset";
        private const string PrefabDir = "Assets/Synty/PolygonDog/Prefabs/Dogs";
        private const string MaterialDir = "Assets/Synty/PolygonDog/Materials/Dogs";

        private struct Seed
        {
            public string id;
            public string display;
            public DogSize size;
            public DogRarity rarity;
            public string prefabName;
            public string meshObjectName;
            public string materialPrefix;
            public Temperament temperament;
            public NeedModifier[] needs;
            public int fee;
            public int prestige;
            public string dex;
        }

        private static readonly Seed[] Seeds =
        {
            new Seed
            {
                id = "golden_retriever",
                display = "Golden retriever",
                size = DogSize.Large,
                rarity = DogRarity.Common,
                prefabName = "SK_Dog_GoldenRetrieve_01",
                meshObjectName = "SK_Animal_Dog_GoldenRetriever_01",
                materialPrefix = "PolygonDog_GoldenRetriever",
                temperament = new Temperament(0.55f, 0.95f, 0.20f),
                needs = new[]
                {
                    new NeedModifier { need = NeedType.Grooming, decayMultiplier = 1.5f }
                },
                fee = 45,
                prestige = 0,
                dex = "Le chien qui aime tout le monde, y compris les chiens que personne " +
                      "n'aime. Son poil long demande deux fois plus de brossage, mais il se " +
                      "laisse faire sans broncher."
            },
            new Seed
            {
                id = "husky",
                display = "Husky sibérien",
                size = DogSize.Large,
                rarity = DogRarity.Common,
                prefabName = "SK_Dog_Husky_01",
                meshObjectName = "SK_Animal_Dog_Husky_01",
                materialPrefix = "PolygonDog_Husky",
                temperament = new Temperament(0.95f, 0.70f, 0.60f),
                needs = new[]
                {
                    new NeedModifier { need = NeedType.Play,   decayMultiplier = 2.2f },
                    new NeedModifier { need = NeedType.Hunger, decayMultiplier = 1.3f }
                },
                fee = 50,
                prestige = 1,
                dex = "Une pile électrique qui hurle dès qu'elle s'ennuie. Un husky qui " +
                      "n'a pas joué depuis deux heures réveille toute la pension."
            },
            new Seed
            {
                id = "shiba",
                display = "Shiba inu",
                size = DogSize.Small,
                rarity = DogRarity.Uncommon,
                prefabName = "SK_Dog_Shiba_01",
                meshObjectName = "SK_Animal_Dog_Shiba_01",
                materialPrefix = "PolygonDog_Shiba",
                temperament = new Temperament(0.50f, 0.25f, 0.85f),
                needs = new[]
                {
                    new NeedModifier { need = NeedType.Cleanliness, decayMultiplier = 0.55f },
                    new NeedModifier { need = NeedType.Play,        decayMultiplier = 0.85f }
                },
                fee = 55,
                prestige = 2,
                dex = "Propre comme un chat et têtu comme une mule. Il décide lui-même " +
                      "quand la séance de brossage est terminée."
            },
            new Seed
            {
                id = "dalmatian",
                display = "Dalmatien",
                size = DogSize.Medium,
                rarity = DogRarity.Uncommon,
                prefabName = "SK_Dog_Dalmatian_01",
                meshObjectName = "SK_Animal_Dog_Dalmatian_01",
                materialPrefix = "PolygonDog_Dalmatian",
                temperament = new Temperament(0.85f, 0.60f, 0.50f),
                needs = new[]
                {
                    new NeedModifier { need = NeedType.Play,     decayMultiplier = 1.7f },
                    new NeedModifier { need = NeedType.Grooming, decayMultiplier = 1.2f }
                },
                fee = 60,
                prestige = 3,
                dex = "Increvable. Conçu pour courir derrière une voiture à cheval toute " +
                      "une journée, il s'accommode mal d'une chambre sans sortie."
            }
        };

        [MenuItem("Pension Royale/Générer les races du jalon 1")]
        public static void Run()
        {
            Directory.CreateDirectory(BreedDir);
            AssetDatabase.Refresh();

            var created = new List<BreedDefinition>();

            foreach (var seed in Seeds)
            {
                created.Add(CreateOrUpdate(seed));
            }

            var db = AssetDatabase.LoadAssetAtPath<BreedDatabase>(DbPath);

            if (db == null)
            {
                db = ScriptableObject.CreateInstance<BreedDatabase>();
                AssetDatabase.CreateAsset(db, DbPath);
            }

            var dbSo = new SerializedObject(db);
            var list = dbSo.FindProperty("breeds");
            list.arraySize = created.Count;

            for (var i = 0; i < created.Count; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = created[i];
            }

            dbSo.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[BreedSeeder] {created.Count} races générées dans {BreedDir}.");
        }

        private static BreedDefinition CreateOrUpdate(Seed seed)
        {
            var path = $"{BreedDir}/Breed_{seed.id}.asset";
            var breed = AssetDatabase.LoadAssetAtPath<BreedDefinition>(path);

            if (breed == null)
            {
                breed = ScriptableObject.CreateInstance<BreedDefinition>();
                AssetDatabase.CreateAsset(breed, path);
            }

            var so = new SerializedObject(breed);

            so.FindProperty("breedId").stringValue = seed.id;
            so.FindProperty("displayName").stringValue = seed.display;
            so.FindProperty("size").enumValueIndex = (int)seed.size;
            so.FindProperty("rarity").enumValueIndex = (int)seed.rarity;
            so.FindProperty("baseDailyFee").intValue = seed.fee;
            so.FindProperty("prestigeRequired").intValue = seed.prestige;
            so.FindProperty("dexEntry").stringValue = seed.dex;
            so.FindProperty("meshObjectName").stringValue = seed.meshObjectName;

            var temp = so.FindProperty("temperament");
            temp.FindPropertyRelative("energy").floatValue = seed.temperament.energy;
            temp.FindPropertyRelative("sociability").floatValue = seed.temperament.sociability;
            temp.FindPropertyRelative("dominance").floatValue = seed.temperament.dominance;

            var mods = so.FindProperty("needModifiers");
            mods.arraySize = seed.needs.Length;

            for (var i = 0; i < seed.needs.Length; i++)
            {
                var el = mods.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("need").enumValueIndex = (int)seed.needs[i].need;
                el.FindPropertyRelative("decayMultiplier").floatValue = seed.needs[i].decayMultiplier;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{seed.prefabName}.prefab");

            if (prefab == null)
            {
                Debug.LogError($"[BreedSeeder] Prefab introuvable : {seed.prefabName}", breed);
            }

            so.FindProperty("modelPrefab").objectReferenceValue = prefab;

            // Les robes sont ramassées par préfixe : le pack en fournit 3 pour la plupart
            // des races, mais une seule pour le dalmatien. Ne pas coder le nombre en dur.
            var coats = AssetDatabase.FindAssets($"{seed.materialPrefix} t:Material", new[] { MaterialDir })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetFileNameWithoutExtension(p).StartsWith(seed.materialPrefix + "_"))
                .OrderBy(p => p)
                .Select(AssetDatabase.LoadAssetAtPath<Material>)
                .Where(m => m != null)
                .ToArray();

            if (coats.Length == 0)
            {
                Debug.LogError($"[BreedSeeder] Aucune robe trouvée pour « {seed.materialPrefix} ».", breed);
            }

            var coatProp = so.FindProperty("coatVariants");
            coatProp.arraySize = coats.Length;

            for (var i = 0; i < coats.Length; i++)
            {
                coatProp.GetArrayElementAtIndex(i).objectReferenceValue = coats[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(breed);

            Debug.Log($"[BreedSeeder] {seed.display} : {coats.Length} robe(s).");
            return breed;
        }
    }
}
