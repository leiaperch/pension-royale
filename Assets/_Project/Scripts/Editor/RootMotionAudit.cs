using System.Text;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Les clips de locomotion avancent-ils leur racine ?
    ///
    /// Un clip de marche animé « sur place » ne bouge pas sa racine. Un clip animé avec
    /// déplacement la fait avancer pendant le cycle, puis la ramène au début à la boucle :
    /// avec le mouvement racine désactivé, ça donne un chien qui glisse en avant puis
    /// revient d'un coup — un à-coup à chaque tour, exactement ce qui se voit comme un
    /// « rechargement » de la marche.
    ///
    /// La correction se fait à l'import du FBX, pas dans le code : « Bake Into Pose » sur
    /// la position racine XZ enlève le déplacement du clip et le laisse sur place.
    /// </summary>
    public static class RootMotionAudit
    {
        private static readonly string[] Clips =
        {
            "_POLYGON_Dog_Locomotion_Walking",
            "_POLYGON_Dog_Locomotion_Running",
            "_POLYGON_Dog_Action_Standing_TailWag",
            "_POLYGON_Dog_Action_Standing_Eat"
        };

        public static string Execute()
        {
            var report = new StringBuilder();

            foreach (var name in Clips)
            {
                var path = FindModel(name);

                if (path == null)
                {
                    report.Append($"\n{name} : INTROUVABLE");
                    continue;
                }

                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                var clip = FindClip(path);

                report.Append($"\n{name}");

                if (clip != null)
                {
                    // Vitesse moyenne : non nulle = la racine avance dans le clip.
                    report.Append($"  vitesse racine={clip.averageSpeed.magnitude:0.00} m/s");
                    report.Append($"  boucle={clip.isLooping}");
                }

                if (importer != null && importer.clipAnimations.Length > 0)
                {
                    var setting = importer.clipAnimations[0];
                    report.Append($"  posXZ figee={setting.lockRootPositionXZ}");
                    report.Append($"  posY figee={setting.lockRootHeightY}");
                    report.Append($"  rotation figee={setting.lockRootRotation}");
                }
                else if (importer != null)
                {
                    // Aucun clip explicite : Unity utilise les réglages par défaut, et
                    // ceux-là ne figent rien.
                    report.Append("  aucun reglage de clip explicite (defauts : rien n est fige)");
                }
            }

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

        private static AnimationClip FindClip(string path)
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    return clip;
                }
            }

            return null;
        }
    }
}
