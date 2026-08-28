using System.Collections.Generic;
using System.IO;
using PensionRoyale.Dogs;
using PensionRoyale.Rooms;
using PensionRoyale.Shop;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Génère les chambres (J1-14) et le catalogue de décoration (J1-17).
    /// Rejouable : un asset existant est mis à jour, pas dupliqué.
    /// </summary>
    public static class ContentSeeder
    {
        private const string RoomDir = "Assets/_Project/ScriptableObjects/Rooms";
        private const string DecorDir = "Assets/_Project/ScriptableObjects/Decor";
        private const string DogProps = "Assets/Synty/PolygonDog/Prefabs/Props";

        private struct RoomSeed
        {
            public string id, name;
            public DogSize maxSize;
            public int capacity, slots, price, prestige;
            public float calm;

            /// <summary>Non renseigné = Pension (valeur 0), donc aucune chambre existante à migrer.</summary>
            public RoomKind kind;
        }

        private struct DecorSeed
        {
            public string id, name, prefab;
            public DecorCategory category;
            public DecorSource source;
            public int price, prestigeRequired, prestigeValue;
            public NeedType comfortNeed;
            public float comfortMultiplier;
        }

        private static readonly RoomSeed[] Rooms =
        {
            // La chambre de départ accepte **toutes** les tailles. Sans ça, la seule race
            // disponible au prestige 0 est un grand chien et aucune chambre gratuite ne
            // peut l'accueillir : la partie est bloquée dès la première seconde. Un test
            // garde cet invariant, voir RoomAvailabilityTests.
            new RoomSeed { id = "chambre_accueil", name = "Chambre d'accueil", maxSize = DogSize.Large,  capacity = 1, slots = 4, calm = 0.6f,  price = 0,   prestige = 0 },
            new RoomSeed { id = "chambre_petite",  name = "Petite chambre",   maxSize = DogSize.Small,  capacity = 1, slots = 3, calm = 0.75f, price = 150, prestige = 0 },
            new RoomSeed { id = "chambre_moyenne", name = "Chambre moyenne",  maxSize = DogSize.Medium, capacity = 1, slots = 4, calm = 0.6f,  price = 280, prestige = 1 },
            new RoomSeed { id = "suite_royale",    name = "Suite royale",     maxSize = DogSize.Large,  capacity = 2, slots = 8, calm = 0.95f, price = 900, prestige = 5 },

            // L'agrandissement au-delà de la suite royale.
            //
            // Une partie avancée se retrouvait avec près de quatre mille pièces et **une
            // seule** pièce encore verrouillée, qui demandait plus de prestige qu'elle
            // n'en avait : plus rien à acheter, donc plus de raison de gagner. Ces trois
            // chambres donnent un emploi à l'argent et une suite à la progression.
            //
            // Le palier de prestige monte plus vite que le prix : le prestige ne s'achète
            // qu'en décorant, c'est donc lui qui rythme, et l'argent qui suit.
            new RoomSeed { id = "chambre_grande",  name = "Grande chambre",   maxSize = DogSize.Large,  capacity = 1, slots = 5, calm = 0.7f,  price = 1200, prestige = 3 },
            new RoomSeed { id = "chambre_double",  name = "Chambre double",   maxSize = DogSize.Medium, capacity = 2, slots = 6, calm = 0.65f, price = 1800, prestige = 6 },
            new RoomSeed { id = "suite_deluxe",    name = "Suite de luxe",    maxSize = DogSize.Large,  capacity = 2, slots = 8, calm = 0.95f, price = 2600, prestige = 9 },

            // Le chenil se débloque par prestige, jamais par un prix récurrent (GDD §2.1) :
            // le prix reste à 0, seul le palier de prestige gate le déblocage. chenil_01
            // est à prestige 0 : la joueuse commence toujours avec un résident à elle
            // (son propre chien, PensionGame.EnsureStarterResident), et sans une première
            // place de chenil dès le lancement, ce chien n'aurait nulle part où vivre.
            // Capacité inchangée à 2 : le résident de départ en occupe une, l'autre reste
            // libre pour la première adoption d'un pensionnaire attaché (GDD §2), sans
            // attendre chenil_02.
            new RoomSeed { id = "chenil_01", name = "Chenil",          maxSize = DogSize.Large, capacity = 2, slots = 4, calm = 0.8f,  price = 0, prestige = 0,  kind = RoomKind.Chenil },
            // Abaissé de 10 à 6. À dix, il était le dernier verrou d'une partie qui avait
            // déjà tout ouvert : la joueuse arrivait à sept de prestige avec quatre mille
            // pièces et n'avait plus aucun achat possible, sans qu'on lui dise que seul
            // le décor fait monter le prestige. Six se franchit avec deux ou trois
            // décorations, et le palier suivant reprend le relais.
            new RoomSeed { id = "chenil_02", name = "Chenil agrandi",  maxSize = DogSize.Large, capacity = 3, slots = 6, calm = 0.85f, price = 0, prestige = 6, kind = RoomKind.Chenil },
            new RoomSeed { id = "chenil_03", name = "Grand chenil",    maxSize = DogSize.Large, capacity = 3, slots = 8, calm = 0.9f,  price = 0, prestige = 12, kind = RoomKind.Chenil }
        };

        private static readonly DecorSeed[] Decor =
        {
            // Un panier sert à dormir, pas à jouer. Il portait un bonus de jeu de 0,9 pour
            // 120 pièces, quand le panier à jouets en donnait 0,8 pour 90 : le plus cher
            // était strictement moins bon, ce qui rend le choix absurde dès qu'on compare.
            // Il agit maintenant sur le toilettage — un chien qui dort au propre se salit
            // moins — et il est le meilleur de sa catégorie, ce que son prix promettait.
            new DecorSeed { id = "panier_moelleux", name = "Panier moelleux", prefab = "SM_Prop_Bed_01",
                category = DecorCategory.Couchage, source = DecorSource.Boutique, price = 120, prestigeValue = 2,
                comfortNeed = NeedType.Grooming, comfortMultiplier = 0.8f },

            new DecorSeed { id = "gamelle_bleue", name = "Gamelle bleue", prefab = "SM_Prop_Bowl_Blue_01",
                category = DecorCategory.Divers, source = DecorSource.Boutique, price = 45, prestigeValue = 1,
                comfortNeed = NeedType.Hunger, comfortMultiplier = 0.92f },

            new DecorSeed { id = "fontaine_a_eau", name = "Fontaine à eau", prefab = "SM_Prop_Bowl_Water_01",
                category = DecorCategory.Divers, source = DecorSource.Boutique, price = 70, prestigeValue = 1,
                comfortNeed = NeedType.Hunger, comfortMultiplier = 0.85f },

            new DecorSeed { id = "os_caoutchouc", name = "Os en caoutchouc", prefab = "SM_Prop_Toy_RubberBone_01",
                category = DecorCategory.Divers, source = DecorSource.Boutique, price = 55, prestigeValue = 1,
                comfortNeed = NeedType.Play, comfortMultiplier = 0.85f },

            new DecorSeed { id = "canard_couineur", name = "Canard couineur", prefab = "SM_Prop_Toy_Duck_01",
                category = DecorCategory.Divers, source = DecorSource.Boutique, price = 65, prestigeValue = 1,
                comfortNeed = NeedType.Play, comfortMultiplier = 0.85f },

            new DecorSeed { id = "panier_a_jouets", name = "Panier à jouets", prefab = "SM_Prop_Basket_01",
                category = DecorCategory.Mobilier, source = DecorSource.Boutique, price = 90, prestigeValue = 2,
                comfortNeed = NeedType.Play, comfortMultiplier = 0.8f },

            new DecorSeed { id = "niche_en_bois", name = "Niche en bois", prefab = "SM_Prop_House_01",
                category = DecorCategory.Couchage, source = DecorSource.Boutique, price = 260, prestigeRequired = 2, prestigeValue = 4,
                comfortNeed = NeedType.Cleanliness, comfortMultiplier = 0.88f },

            new DecorSeed { id = "tapis_tresse", name = "Tapis tressé", prefab = "SM_Prop_BathroomRug_01",
                category = DecorCategory.Sol, source = DecorSource.Boutique, price = 85, prestigeValue = 2,
                comfortNeed = NeedType.Grooming, comfortMultiplier = 0.95f },

            // Récompenses : elles ne s'achètent pas, elles se méritent (GDD §4.5).
            new DecorSeed { id = "medaille_coeur", name = "Médaille en cœur", prefab = "SM_Prop_Tag_Heart_01",
                category = DecorCategory.Divers, source = DecorSource.RecompenseSejourParfait, prestigeValue = 5,
                comfortNeed = NeedType.Play, comfortMultiplier = 1f },

            new DecorSeed { id = "poulet_trophee", name = "Poulet trophée", prefab = "SM_Prop_Toy_Chicken_01",
                category = DecorCategory.Divers, source = DecorSource.RecompenseConcours, prestigeValue = 6,
                comfortNeed = NeedType.Play, comfortMultiplier = 1f }
        };

        [MenuItem("Pension Royale/Générer chambres et décoration")]
        public static void Run()
        {
            Directory.CreateDirectory(RoomDir);
            Directory.CreateDirectory(DecorDir);
            AssetDatabase.Refresh();

            foreach (var seed in Rooms)
            {
                WriteRoom(seed);
            }

            var missing = 0;

            foreach (var seed in Decor)
            {
                if (!WriteDecor(seed))
                {
                    missing++;
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[ContentSeeder] {Rooms.Length} chambres et {Decor.Length} décorations générées" +
                      (missing > 0 ? $", dont {missing} sans prefab." : "."));
        }

        private static void WriteRoom(RoomSeed seed)
        {
            var path = $"{RoomDir}/Room_{seed.id}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<RoomDefinition>(path);

            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<RoomDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }

            var so = new SerializedObject(asset);
            so.FindProperty("roomId").stringValue = seed.id;
            so.FindProperty("displayName").stringValue = seed.name;
            so.FindProperty("roomKind").enumValueIndex = (int)seed.kind;
            so.FindProperty("maxSize").enumValueIndex = (int)seed.maxSize;
            so.FindProperty("capacity").intValue = seed.capacity;
            so.FindProperty("calm").floatValue = seed.calm;
            so.FindProperty("decorSlots").intValue = seed.slots;
            so.FindProperty("unlockPrice").intValue = seed.price;
            so.FindProperty("prestigeRequired").intValue = seed.prestige;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(asset);
        }

        private static bool WriteDecor(DecorSeed seed)
        {
            var path = $"{DecorDir}/Decor_{seed.id}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<DecorItem>(path);

            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<DecorItem>();
                AssetDatabase.CreateAsset(asset, path);
            }

            var prefab = FindPrefab(seed.prefab);

            if (prefab == null)
            {
                Debug.LogWarning($"[ContentSeeder] Prefab introuvable pour « {seed.id} » : {seed.prefab}");
            }

            var so = new SerializedObject(asset);
            so.FindProperty("itemId").stringValue = seed.id;
            so.FindProperty("displayName").stringValue = seed.name;
            so.FindProperty("category").enumValueIndex = (int)seed.category;
            so.FindProperty("source").enumValueIndex = (int)seed.source;
            so.FindProperty("prefab").objectReferenceValue = prefab;
            so.FindProperty("price").intValue = seed.price;
            so.FindProperty("prestigeRequired").intValue = seed.prestigeRequired;
            so.FindProperty("prestigeValue").intValue = seed.prestigeValue;

            var comfort = so.FindProperty("comfort");

            // Un multiplicateur de 1 n'apporte rien : on ne l'écrit pas, ça garde les
            // assets lisibles dans l'inspecteur.
            if (Mathf.Approximately(seed.comfortMultiplier, 1f))
            {
                comfort.arraySize = 0;
            }
            else
            {
                comfort.arraySize = 1;
                var element = comfort.GetArrayElementAtIndex(0);
                element.FindPropertyRelative("need").enumValueIndex = (int)seed.comfortNeed;
                element.FindPropertyRelative("decayMultiplier").floatValue = seed.comfortMultiplier;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return prefab != null;
        }

        private static GameObject FindPrefab(string assetName)
        {
            foreach (var guid in AssetDatabase.FindAssets($"{assetName} t:Prefab"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);

                if (Path.GetFileNameWithoutExtension(path) == assetName &&
                    path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
                {
                    return AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }
            }

            return null;
        }
    }
}
