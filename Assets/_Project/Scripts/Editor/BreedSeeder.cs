using System.Collections.Generic;
using System.IO;
using System.Linq;
using PensionRoyale.Dogs;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Crée les races du catalogue et le catalogue lui-même (ticket J1-03, étendu à 10
    /// races faute de longueur de vie perçue une fois le carnet de collection en place).
    /// Rejouable : une race déjà présente est mise à jour, pas dupliquée. Le nom du menu
    /// garde sa mention « jalon 1 » : <see cref="DogSetupBuilder"/> s'y réfère textuellement.
    ///
    /// Les valeurs ci-dessous sont des choix d'équilibrage, pas des mesures. Elles seront
    /// reprises au ticket J4-02, sur tableur et pas à l'intuition.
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

            // Nom de chaque robe, dans le même ordre que les matériaux ramassés par
            // préfixe. Le seeder ne remplissait pas ce champ : les quatre races du
            // jalon 1 avaient leurs noms de robe saisis à la main sur l'asset, jamais
            // rejouables. Ils sont repris ici pour que la graine redevienne la source
            // unique.
            public string[] coatNames;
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
                      "laisse faire sans broncher.",
                coatNames = new[] { "crème", "doré", "roux" }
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
                      "n'a pas joué depuis deux heures réveille toute la pension.",
                coatNames = new[] { "gris et blanc", "noir et blanc", "rouge et blanc" }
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
                      "quand la séance de brossage est terminée.",
                coatNames = new[] { "roux", "noir et feu", "sésame" }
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
                      "une journée, il s'accommode mal d'une chambre sans sortie.",
                coatNames = new[] { "taches noires" }
            },
            new Seed
            {
                id = "labrador",
                display = "Labrador retriever",
                size = DogSize.Medium,
                rarity = DogRarity.Common,
                prefabName = "SK_Dog_Labrador_01",
                meshObjectName = "SK_Animal_Dog_Labrador_01",
                materialPrefix = "PolygonDog_Labrador",
                temperament = new Temperament(0.65f, 0.95f, 0.25f),
                needs = new[]
                {
                    new NeedModifier { need = NeedType.Hunger,   decayMultiplier = 2.0f },
                    new NeedModifier { need = NeedType.Grooming, decayMultiplier = 1.3f }
                },
                fee = 42,
                prestige = 0,
                dex = "Un labrador ne dit jamais non à une gamelle, même la sienne finie " +
                      "deux fois. Sa gourmandise ne connaît pas de fond ; le surveiller " +
                      "compte plus que le nourrir.",
                coatNames = new[] { "noir", "sable", "chocolat" }
            },
            new Seed
            {
                id = "berger_allemand",
                display = "Berger allemand",
                size = DogSize.Large,
                rarity = DogRarity.Uncommon,
                prefabName = "SK_Dog_GermanShepherd_01",
                meshObjectName = "SK_Animal_Dog_GermanShepherd_01",
                materialPrefix = "PolygonDog_GermanShepherd",
                temperament = new Temperament(0.75f, 0.55f, 0.75f),
                needs = new[]
                {
                    new NeedModifier { need = NeedType.Play,     decayMultiplier = 1.6f },
                    new NeedModifier { need = NeedType.Grooming, decayMultiplier = 1.4f }
                },
                fee = 58,
                prestige = 2,
                dex = "Toujours au travail, même sans consigne. Un berger allemand qui " +
                      "tourne en rond depuis une heure n'attend pas une caresse, il attend " +
                      "une tâche — sa jauge de jeu, faute de mieux.",
                coatNames = new[] { "noir et feu", "sable", "noir uni" }
            },
            new Seed
            {
                id = "braque",
                display = "Braque",
                size = DogSize.Medium,
                rarity = DogRarity.Uncommon,
                prefabName = "SK_Dog_Pointer_01",
                meshObjectName = "SK_Animal_Dog_Pointer_01",
                materialPrefix = "PolygonDog_Pointer",
                temperament = new Temperament(0.85f, 0.65f, 0.30f),
                needs = new[]
                {
                    new NeedModifier { need = NeedType.Play,   decayMultiplier = 2.3f },
                    new NeedModifier { need = NeedType.Hunger, decayMultiplier = 1.2f }
                },
                fee = 56,
                prestige = 3,
                dex = "Le nez au sol et les pattes en mouvement. Un braque laissé sans " +
                      "sortie invente son propre parcours dans la chambre, et rien n'y " +
                      "résiste longtemps.",
                coatNames = new[] { "foie et blanc", "noir et blanc", "orange et blanc" }
            },
            new Seed
            {
                id = "doberman",
                display = "Dobermann",
                size = DogSize.Large,
                rarity = DogRarity.Rare,
                prefabName = "SK_Dog_Doberman_01",
                meshObjectName = "SK_Animal_Dog_Doberman_01",
                materialPrefix = "PolygonDog_Doberman",
                temperament = new Temperament(0.70f, 0.40f, 0.80f),
                needs = new[]
                {
                    new NeedModifier { need = NeedType.Grooming, decayMultiplier = 0.5f },
                    new NeedModifier { need = NeedType.Play,     decayMultiplier = 1.4f }
                },
                fee = 68,
                prestige = 5,
                dex = "Le poil ras ne retient ni la boue ni le temps de brossage, mais la " +
                      "vigilance ne se coupe jamais : un dobermann garde un œil sur la " +
                      "porte même en dormant.",
                coatNames = new[] { "noir et feu", "marron et feu", "bleu et feu" }
            },
            new Seed
            {
                id = "levrier",
                display = "Lévrier",
                size = DogSize.Large,
                rarity = DogRarity.Rare,
                prefabName = "SK_Dog_Greyhound_01",
                meshObjectName = "SK_Animal_Dog_Greyhound_01",
                materialPrefix = "PolygonDog_Greyhound",
                temperament = new Temperament(0.25f, 0.60f, 0.20f),
                needs = new[]
                {
                    new NeedModifier { need = NeedType.Play,        decayMultiplier = 0.4f },
                    new NeedModifier { need = NeedType.Cleanliness, decayMultiplier = 0.6f },
                    new NeedModifier { need = NeedType.Hunger,      decayMultiplier = 1.3f }
                },
                fee = 72,
                prestige = 6,
                dex = "Deux minutes à l'allure d'un sprint, puis vingt-deux heures de " +
                      "canapé. Le plus rapide des pensionnaires est aussi celui qui use " +
                      "le moins sa jauge de jeu.",
                coatNames = new[] { "bringé", "fauve", "noir" }
            },
            new Seed
            {
                id = "ridgeback",
                display = "Ridgeback de Rhodésie",
                size = DogSize.Large,
                rarity = DogRarity.Exotic,
                prefabName = "SK_Dog_Ridgeback_01",
                meshObjectName = "SK_Animal_Dog_Ridgeback_01",
                materialPrefix = "PolygonDog_Ridgeback",
                temperament = new Temperament(0.60f, 0.30f, 0.90f),
                needs = new[]
                {
                    new NeedModifier { need = NeedType.Grooming,    decayMultiplier = 0.45f },
                    new NeedModifier { need = NeedType.Cleanliness, decayMultiplier = 0.7f },
                    new NeedModifier { need = NeedType.Play,        decayMultiplier = 1.1f }
                },
                fee = 88,
                prestige = 8,
                dex = "Élevé pour tenir tête à un lion, il ne cède pas devant un autre " +
                      "chien. Affectueux avec les siens, mais la ligne de crête qui lui " +
                      "donne son nom n'est pas la seule chose qui se hérisse facilement.",
                coatNames = new[] { "froment clair", "froment", "froment roux" }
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

            // Le champ coatNames n'a longtemps été rempli qu'à la main sur l'asset : une
            // race créée par le seeder n'avait donc aucun nom de robe. La graine porte
            // maintenant ces noms, dans le même ordre que les matériaux ramassés ci-dessus.
            var names = seed.coatNames ?? System.Array.Empty<string>();

            if (names.Length != coats.Length)
            {
                Debug.LogWarning($"[BreedSeeder] {seed.display} : {names.Length} nom(s) de robe " +
                                  $"pour {coats.Length} robe(s) trouvée(s) — vérifier la graine.", breed);
            }

            var coatNamesProp = so.FindProperty("coatNames");
            coatNamesProp.arraySize = names.Length;

            for (var i = 0; i < names.Length; i++)
            {
                coatNamesProp.GetArrayElementAtIndex(i).stringValue = names[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(breed);

            Debug.Log($"[BreedSeeder] {seed.display} : {coats.Length} robe(s).");
            return breed;
        }
    }
}
