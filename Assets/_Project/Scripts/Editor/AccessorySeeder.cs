using System.Collections.Generic;
using PensionRoyale.Shop;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Écrit le catalogue d'accessoires à porter. Ticket J1-17.
    ///
    /// Les types de maillage ne sont pas inventés : ils sont relevés sur la coque
    /// `Dog.prefab`, qui porte 90 maillages d'accessoires. Six gilets, déclinés par race,
    /// et quatre accessoires de tête, déclinés par taille. `AccessoryTests` vérifie que
    /// chacun d'eux se résout bien vers un maillage qui existe.
    ///
    /// Les prix montent avec l'allure de l'objet plutôt qu'avec un quelconque effet : un
    /// accessoire ne change aucun besoin, il fait plaisir et il se voit. C'est assumé —
    /// vendre un bonus de confort déguisé en collier obligerait à équiper tous les chiens
    /// pour jouer correctement, ce qui est exactement l'inverse du but.
    /// </summary>
    public static class AccessorySeeder
    {
        private const string Directory = "Assets/_Project/ScriptableObjects/Accessoires";

        private readonly struct Seed
        {
            public readonly string Id;
            public readonly string Name;
            public readonly AccessorySlot Slot;
            public readonly string MeshType;
            public readonly int Price;
            public readonly int Prestige;

            public Seed(string id, string name, AccessorySlot slot, string meshType,
                int price, int prestige)
            {
                Id = id;
                Name = name;
                Slot = slot;
                MeshType = meshType;
                Price = price;
                Prestige = prestige;
            }
        }

        private static readonly Seed[] Seeds =
        {
            new Seed("gilet_secours", "Gilet de secours", AccessorySlot.Corps, "Rescue", 70, 1),
            new Seed("gilet_fluo", "Gilet fluo", AccessorySlot.Corps, "HighVis", 55, 1),
            new Seed("gilet_police", "Gilet de police", AccessorySlot.Corps, "Police", 110, 2),
            new Seed("gilet_bat", "Petit bât", AccessorySlot.Corps, "Saddle", 130, 2),
            new Seed("gilet_expedition", "Harnais d'expédition", AccessorySlot.Corps, "Military", 160, 3),
            new Seed("gilet_parade", "Tenue de parade", AccessorySlot.Corps, "War", 240, 4),

            new Seed("lunettes", "Lunettes de soleil", AccessorySlot.Tete, "Goggles", 60, 1),
            new Seed("harnais_tete", "Harnais de tête", AccessorySlot.Tete, "Straps", 45, 1),
            new Seed("museliere", "Muselière souple", AccessorySlot.Tete, "Muzzle", 50, 0),
            new Seed("masque", "Masque d'aventurier", AccessorySlot.Tete, "GasMask", 200, 3)
        };

        [MenuItem("Pension Royale/Générer les accessoires")]
        public static void Run()
        {
            System.IO.Directory.CreateDirectory(Directory);
            AssetDatabase.Refresh();

            var created = new List<DogAccessory>();

            foreach (var seed in Seeds)
            {
                created.Add(CreateOrUpdate(seed));
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[AccessorySeeder] {created.Count} accessoires générés dans {Directory}.");
        }

        private static DogAccessory CreateOrUpdate(Seed seed)
        {
            var path = $"{Directory}/Accessoire_{seed.Id}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<DogAccessory>(path);

            // Un asset dont le script s'est perdu se lit null tout en existant sur disque,
            // et CreateAsset ne le remplace pas proprement. On l'efface d'abord. C'est
            // exactement le piège qui a vidé la table des traits de ses quinze entrées.
            if (asset == null && System.IO.File.Exists(path))
            {
                AssetDatabase.DeleteAsset(path);
            }

            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<DogAccessory>();
                AssetDatabase.CreateAsset(asset, path);
            }

            var so = new SerializedObject(asset);
            so.FindProperty("accessoryId").stringValue = seed.Id;
            so.FindProperty("displayName").stringValue = seed.Name;
            so.FindProperty("slot").enumValueIndex = (int)seed.Slot;
            so.FindProperty("meshType").stringValue = seed.MeshType;
            so.FindProperty("price").intValue = seed.Price;
            so.FindProperty("prestigeValue").intValue = seed.Prestige;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(asset);
            return asset;
        }
    }
}
