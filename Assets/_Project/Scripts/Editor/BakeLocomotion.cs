using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Fige la position racine des clips de locomotion, pour qu'ils jouent **sur place**.
    ///
    /// Mesuré : la marche déplace sa racine à 1,31 m/s et la course à 4,93. Le mouvement
    /// racine est désactivé sur l'animator — c'est notre code qui déplace le chien — donc
    /// ce déplacement n'avance à rien, mais il n'est pas neutre pour autant : la racine
    /// glisse en avant pendant le cycle puis revient d'un coup au bouclage. Un à-coup
    /// toutes les 0,80 s au pas, toutes les 0,47 s au galop. C'est ce qui se voyait comme
    /// un rechargement de la marche.
    ///
    /// « Bake Into Pose » sur la position XZ range ce déplacement dans la pose au lieu de
    /// le laisser sur la racine : le clip joue sur place, et le bouclage devient invisible.
    /// </summary>
    public static class BakeLocomotion
    {
        private static readonly string[] Clips =
        {
            "_POLYGON_Dog_Locomotion_Walking",
            "_POLYGON_Dog_Locomotion_Running"
        };

        [MenuItem("Pension Royale/Figer la racine des clips de marche")]
        public static string Execute()
        {
            var report = new System.Text.StringBuilder();

            foreach (var name in Clips)
            {
                var path = FindModel(name);

                if (path == null)
                {
                    report.Append($"\n{name} : introuvable");
                    continue;
                }

                var importer = (ModelImporter)AssetImporter.GetAtPath(path);

                // Le FBX n'a aucun réglage de clip explicite : on part de ceux que Unity
                // déduit, sinon on efface la découpe existante en écrivant un tableau vide.
                var clips = importer.clipAnimations.Length > 0
                    ? importer.clipAnimations
                    : importer.defaultClipAnimations;

                for (var i = 0; i < clips.Length; i++)
                {
                    clips[i].lockRootPositionXZ = true;

                    // La hauteur reste libre : le chien monte et descend en marchant, et
                    // la figer écrase ce ballant.
                    clips[i].loopTime = true;
                }

                importer.clipAnimations = clips;
                EditorUtility.SetDirty(importer);
                importer.SaveAndReimport();

                report.Append($"\n{name} : {clips.Length} clip(s) figé(s) sur place");
            }

            AssetDatabase.Refresh();
            return report.ToString();
        }

        private static string FindModel(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets($"{name} t:Model"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);

                if (System.IO.Path.GetFileNameWithoutExtension(path) == name)
                {
                    return path;
                }
            }

            return null;
        }
    }
}
