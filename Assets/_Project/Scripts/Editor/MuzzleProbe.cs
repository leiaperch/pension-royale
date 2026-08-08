using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Où est le museau du chien quand il mange ?
    ///
    /// La question n'est pas cosmétique : c'est elle qui donne la bonne distance d'arrêt
    /// devant une gamelle. Un chien fait deux mètres de long, son pivot est au milieu du
    /// corps, et le poser « à 55 cm de la gamelle » ne veut donc rien dire tant qu'on ne
    /// sait pas de combien sa tête dépasse ce pivot.
    ///
    /// On mesure sur le clip du repas, pas sur le repos : c'est en mangeant qu'il baisse
    /// la tête, et c'est cette position-là qui doit tomber sur la gamelle.
    /// </summary>
    public static class MuzzleProbe
    {
        private const string ShellPath = "Assets/_Project/Prefabs/Dog.prefab";
        private const string EatClip = "_POLYGON_Dog_Action_Standing_Eat";

        public static void Execute()
        {
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>(ShellPath);
            var clip = FindClip(EatClip);

            if (shell == null || clip == null)
            {
                Debug.LogError("[Museau] Coque ou clip de repas introuvable.");
                return;
            }

            var instance = Object.Instantiate(shell);
            var animator = instance.GetComponent<Animator>();
            animator.applyRootMotion = false;

            var graph = PlayableGraph.Create("Sonde museau");
            var report = new StringBuilder();

            try
            {
                var playable = AnimationClipPlayable.Create(graph, clip);
                var output = AnimationPlayableOutput.Create(graph, "Sortie", animator);
                output.SetSourcePlayable(playable);

                var bones = instance.GetComponentsInChildren<Transform>();

                // Les os de tête portent des noms variés selon les rigs : on prend le plus
                // avancé, ce qui est une définition tenable du museau.
                var candidates = bones
                    .Where(b => b.name.ToLower().Contains("head") ||
                                b.name.ToLower().Contains("jaw") ||
                                b.name.ToLower().Contains("nose") ||
                                b.name.ToLower().Contains("snout") ||
                                b.name.ToLower().Contains("mouth"))
                    .ToArray();

                report.AppendLine($"Os de tête trouvés : " +
                                  $"{string.Join(", ", candidates.Select(c => c.name))}");
                report.AppendLine($"Échelle de la coque : {instance.transform.localScale}");
                report.AppendLine();

                // Au milieu du clip : la tête est dans la gamelle, pas en train d'y aller.
                playable.SetTime(clip.length * 0.5f);
                graph.Evaluate();

                var root = instance.transform;

                foreach (var bone in candidates)
                {
                    var local = root.InverseTransformPoint(bone.position);
                    report.AppendLine($"  {bone.name,-28} devant le pivot : {local.z:0.00} m, " +
                                      $"hauteur {local.y:0.00} m, écart latéral {local.x:0.00} m");
                }

                // Et l'aplomb du corps, pour situer : jusqu'où va le maillage vers l'avant.
                var mesh = instance.GetComponentsInChildren<SkinnedMeshRenderer>()
                    .FirstOrDefault(r => r.enabled);

                if (mesh != null)
                {
                    var bounds = mesh.bounds;
                    var front = root.InverseTransformPoint(
                        new Vector3(bounds.center.x, bounds.center.y, bounds.max.z));

                    report.AppendLine();
                    report.AppendLine($"  Maillage « {mesh.name} » : longueur {bounds.size.z:0.00} m, " +
                                      $"avant à {front.z:0.00} m du pivot");
                }
            }
            finally
            {
                graph.Destroy();
                Object.DestroyImmediate(instance);
            }

            Debug.Log(report.ToString());
        }

        private static AnimationClip FindClip(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AnimationClip"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);

                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (asset is AnimationClip clip && clip.name == name)
                    {
                        return clip;
                    }
                }
            }

            return null;
        }
    }
}
