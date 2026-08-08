using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Fait jouer les clips de locomotion **sur place**, en copie.
    ///
    /// Le clip d'origine avance : mesuré à travers un vrai animator, le corps du chien
    /// parcourt 101 cm en Z sur un cycle de marche et revient d'un bond au bouclage,
    /// 214 cm au galop. C'est le « rechargement » qu'on voyait. Notre code déplaçant
    /// lui-même le chien, ce déplacement-là n'avance à rien et ne fait que se voir.
    ///
    /// Ce n'est pas un réglage d'import. Les quatre combinaisons de « Root Motion Node » et
    /// de « Bake Into Pose » ont été essayées et mesurées : **toutes les quatre rendent
    /// exactement 101,1 cm**. La translation n'est pas portée par la racine que Unity
    /// extrait, mais par un os du squelette, « root_joint », qui déforme le maillage comme
    /// n'importe quel autre.
    ///
    /// On la retire donc nous-mêmes, dans une copie éditable — un FBX ne se modifie pas.
    /// La courbe n'est pas supprimée mais aplatie sur sa valeur de départ : l'os garde son
    /// décalage d'origine, il cesse seulement de voyager.
    /// </summary>
    public static class BakeLocomotion
    {
        private const string OutputDir = "Assets/_Project/Animations";

        /// <summary>L'os qui porte la translation, et le chemin où l'animator le cherche.</summary>
        private const string TravellingBone = "base_joint/root_joint";

        private static readonly string[] Clips =
        {
            "_POLYGON_Dog_Locomotion_Walking",
            "_POLYGON_Dog_Locomotion_Running"
        };

        /// <summary>Le nom d'une copie sur place, à partir du clip d'origine.</summary>
        public static string CopyName(string clipName) => clipName + "_SurPlace";

        public static string CopyPath(string clipName) =>
            $"{OutputDir}/{CopyName(clipName)}.anim";

        [MenuItem("Pension Royale/Figer la racine des clips de marche")]
        public static string Execute()
        {
            Directory.CreateDirectory(OutputDir);
            AssetDatabase.Refresh();

            var report = new System.Text.StringBuilder();

            foreach (var name in Clips)
            {
                report.Append($"\n{Freeze(name)}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var text = report.ToString();
            Debug.Log($"[Locomotion]{text}");
            return text;
        }

        private static string Freeze(string clipName)
        {
            var source = FindClip(clipName);

            if (source == null)
            {
                return $"{clipName} : introuvable";
            }

            var copy = Object.Instantiate(source);
            copy.name = CopyName(clipName);

            var flattened = 0;

            foreach (var binding in AnimationUtility.GetCurveBindings(copy))
            {
                if (binding.path != TravellingBone ||
                    !binding.propertyName.StartsWith("m_LocalPosition"))
                {
                    continue;
                }

                var curve = AnimationUtility.GetEditorCurve(copy, binding);

                if (curve == null || curve.length == 0)
                {
                    continue;
                }

                // Aplatie sur la valeur de départ : deux clés, même valeur, pour que la
                // courbe existe encore et écrase proprement la pose du prefab.
                var start = curve.Evaluate(0f);
                var flat = new AnimationCurve(
                    new Keyframe(0f, start),
                    new Keyframe(copy.length, start));

                AnimationUtility.SetEditorCurve(copy, binding, flat);
                flattened++;
            }

            var settings = AnimationUtility.GetAnimationClipSettings(copy);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(copy, settings);

            var path = CopyPath(clipName);
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(copy, path);

            return $"{clipName} : {flattened} courbe(s) aplatie(s) → {path}";
        }

        private static AnimationClip FindClip(string clipName)
        {
            foreach (var guid in AssetDatabase.FindAssets($"{clipName} t:Model"))
            {
                var modelPath = AssetDatabase.GUIDToAssetPath(guid);

                if (Path.GetFileNameWithoutExtension(modelPath) != clipName)
                {
                    continue;
                }

                return AssetDatabase.LoadAllAssetsAtPath(modelPath)
                    .OfType<AnimationClip>()
                    .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            }

            return null;
        }
    }
}
