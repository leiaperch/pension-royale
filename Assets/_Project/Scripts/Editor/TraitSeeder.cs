using System.Collections.Generic;
using System.IO;
using PensionRoyale.Dogs;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Écrit les traits de caractère du jalon 1 (ticket J1-08) et leur table.
    /// Rejouable : un trait existant est mis à jour, pas dupliqué.
    ///
    /// Les fragments sont volontairement écrits sans majuscule ni point final : c'est
    /// <see cref="BackgroundComposer"/> qui les met en forme, pour qu'on puisse en
    /// ajouter sans se soucier de la ponctuation.
    /// </summary>
    public static class TraitSeeder
    {
        private const string Directory = "Assets/_Project/ScriptableObjects/Traits";
        private const string TablePath = "Assets/_Project/ScriptableObjects/TraitTable.asset";

        private static NeedModifier Mod(NeedType need, float multiplier) =>
            new NeedModifier { need = need, decayMultiplier = multiplier };

        private static readonly TraitData[] Seeds =
        {
            new TraitData("craintif", "il sursaute au moindre bruit",
                new[] { "peureux" }, new[] { "casse-cou" },
                new[] { Mod(NeedType.Cleanliness, 1.6f) }, TraitEffect.RefusesFirstBath, 1.2f),

            new TraitData("refuge", "il vient d'un refuge et met du temps à faire confiance",
                new[] { "peureux" }, new[] { "casse-cou" },
                new[] { Mod(NeedType.Play, 0.8f) }, TraitEffect.None),

            new TraitData("casse_cou", "il saute par-dessus tout ce qui dépasse",
                new[] { "casse-cou" }, new[] { "peureux", "pantouflard" },
                new[] { Mod(NeedType.Play, 1.8f) }, TraitEffect.None),

            new TraitData("pantouflard", "il passe ses journées à dormir sur le canapé",
                new[] { "pantouflard" }, new[] { "casse-cou" },
                new[] { Mod(NeedType.Play, 0.5f) }, TraitEffect.None),

            new TraitData("solitude", "il déteste rester seul plus de dix minutes",
                new[] { "social" }, new[] { "solitaire" },
                new NeedModifier[0], TraitEffect.HatesSolitude, 1.3f),

            new TraitData("solitaire", "il préfère nettement la compagnie des humains à celle des chiens",
                new[] { "solitaire" }, new[] { "social" },
                new NeedModifier[0], TraitEffect.None),

            new TraitData("proprietaire_absent", "sa maîtresse travaille de nuit toute la semaine",
                new[] { "social" }, new string[0],
                new NeedModifier[0], TraitEffect.HatesSolitude),

            new TraitData("aime_eau", "il se jette dans toutes les flaques qu'il croise",
                new[] { "eau", "sale" }, new[] { "deteste-eau" },
                new[] { Mod(NeedType.Cleanliness, 1.5f) }, TraitEffect.LovesWater),

            new TraitData("deteste_eau", "il tremble dès qu'il aperçoit une baignoire",
                new[] { "deteste-eau" }, new[] { "eau" },
                new NeedModifier[0], TraitEffect.RefusesFirstBath),

            new TraitData("boueux", "il a trouvé la seule flaque de boue du quartier avant d'arriver",
                new[] { "sale" }, new string[0],
                new[] { Mod(NeedType.Cleanliness, 2f) }, TraitEffect.None, 0.8f),

            new TraitData("convalescent", "il sort tout juste de chez le vétérinaire",
                new[] { "soin" }, new[] { "casse-cou" },
                new[] { Mod(NeedType.Grooming, 1.4f) }, TraitEffect.Convalescent, 0.6f),

            new TraitData("gourmand", "il a déjà vidé deux fois le placard à croquettes",
                new[] { "gourmand" }, new[] { "difficile" },
                new[] { Mod(NeedType.Hunger, 1.6f) }, TraitEffect.None),

            new TraitData("difficile", "il boude sa gamelle un jour sur deux",
                new[] { "difficile" }, new[] { "gourmand" },
                new[] { Mod(NeedType.Hunger, 0.7f) }, TraitEffect.None),

            new TraitData("bavard", "il hurle dès que quelqu'un passe devant la porte",
                new[] { "bruyant" }, new string[0],
                new NeedModifier[0], TraitEffect.Vocal),

            new TraitData("poil_long", "son poil s'emmêle en une seule nuit",
                new[] { "toilettage" }, new string[0],
                new[] { Mod(NeedType.Grooming, 1.7f) }, TraitEffect.None)
        };

        [MenuItem("Pension Royale/Générer les traits du jalon 1")]
        public static void Run()
        {
            System.IO.Directory.CreateDirectory(Directory);
            AssetDatabase.Refresh();

            var created = new List<DogTrait>();

            foreach (var seed in Seeds)
            {
                created.Add(CreateOrUpdate(seed));
            }

            var table = AssetDatabase.LoadAssetAtPath<TraitTable>(TablePath);

            if (table == null)
            {
                table = ScriptableObject.CreateInstance<TraitTable>();
                AssetDatabase.CreateAsset(table, TablePath);
            }

            var so = new SerializedObject(table);
            var list = so.FindProperty("traits");
            list.arraySize = created.Count;

            for (var i = 0; i < created.Count; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = created[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            // L'instance vit toute la session : sans ça elle garde la vue en données
            // qu'elle avait avant d'être remplie.
            table.Invalidate();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[TraitSeeder] {created.Count} traits générés dans {Directory}.");
        }

        private static DogTrait CreateOrUpdate(TraitData seed)
        {
            var path = $"{Directory}/Trait_{seed.Id}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<DogTrait>(path);

            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<DogTrait>();
                AssetDatabase.CreateAsset(asset, path);
            }

            var so = new SerializedObject(asset);
            var data = so.FindProperty("data");

            data.FindPropertyRelative("id").stringValue = seed.Id;
            data.FindPropertyRelative("fragment").stringValue = seed.Fragment;
            data.FindPropertyRelative("effects").intValue = (int)seed.Effects;
            data.FindPropertyRelative("weight").floatValue = seed.Weight;

            WriteStrings(data.FindPropertyRelative("tags"), seed.Tags);
            WriteStrings(data.FindPropertyRelative("conflictsWith"), seed.ConflictsWith);

            var mods = data.FindPropertyRelative("needModifiers");
            mods.arraySize = seed.NeedModifiers.Length;

            for (var i = 0; i < seed.NeedModifiers.Length; i++)
            {
                var element = mods.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("need").enumValueIndex = (int)seed.NeedModifiers[i].need;
                element.FindPropertyRelative("decayMultiplier").floatValue = seed.NeedModifiers[i].decayMultiplier;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void WriteStrings(SerializedProperty property, string[] values)
        {
            property.arraySize = values.Length;

            for (var i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).stringValue = values[i];
            }
        }
    }
}
