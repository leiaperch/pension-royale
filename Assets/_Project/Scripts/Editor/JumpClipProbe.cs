using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// À quoi ressemble le clip de saut, image par image ?
    ///
    /// La sonde précédente répondait « les pattes ne quittent jamais le sol », ce qui pour
    /// un clip nommé « Jump_Running » veut dire l'une de deux choses : soit le clip ne
    /// saute pas, soit l'élévation est ailleurs que là où on la cherchait. Un verdict
    /// binaire ne permet pas de trancher entre les deux, alors on sort la courbe.
    ///
    /// Trois hauteurs sont suivies : la racine du squelette, le centre du corps, et l'os
    /// le plus bas. Un vrai saut les fait monter ensemble ; une course sur place n'en fait
    /// bouger aucune ; un saut dont le mouvement est dans le root motion ne fait bouger
    /// que la racine — et c'est précisément celui-là que notre code annule.
    /// </summary>
    public static class JumpClipProbe
    {
        private const string ShellPath = "Assets/_Project/Prefabs/Dog.prefab";

        public static void Execute()
        {
            var report = new StringBuilder();

            foreach (var name in AllClipNames())
            {
                report.AppendLine(Curve(name));

                // Et son déplacement au sol : un clip qui avance dans sa propre coque fait
                // glisser le chien devant son pivot puis le ramène d'un coup à la fin. On
                // s'est déjà fait avoir sur la marche, qui avançait de 101 cm par cycle.
                report.AppendLine(LocomotionRuntimeProbe.Measure(name));
                report.AppendLine();
            }

            Debug.Log(report.ToString());
        }

        /// <summary>
        /// Tous les clips de saut du pack, pas seulement celui qu'on utilise : si celui du
        /// contrôleur ne saute pas, il faut savoir lequel saute.
        /// </summary>
        private static string[] AllClipNames()
        {
            return AssetDatabase.FindAssets("t:AnimationClip")
                .Select(AssetDatabase.GUIDToAssetPath)
                .SelectMany(AssetDatabase.LoadAllAssetsAtPath)
                .OfType<AnimationClip>()
                .Select(c => c.name)
                .Where(n => n.Contains("Jump") || n.Contains("Locomotion_Running"))
                .Distinct()
                .OrderBy(n => n)
                .ToArray();
        }

        public static string Curve(string clipName)
        {
            var clip = FindClip(clipName);
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>(ShellPath);

            if (clip == null || shell == null)
            {
                return $"{clipName} : introuvable";
            }

            var instance = Object.Instantiate(shell);
            var animator = instance.GetComponent<Animator>();

            // Comme dans le jeu.
            animator.applyRootMotion = false;

            var graph = PlayableGraph.Create("Sonde saut");

            try
            {
                var playable = AnimationClipPlayable.Create(graph, clip);
                var output = AnimationPlayableOutput.Create(graph, "Sortie", animator);
                output.SetSourcePlayable(playable);

                var bones = instance.GetComponentsInChildren<SkinnedMeshRenderer>()
                    .SelectMany(r => r.bones)
                    .Where(b => b != null)
                    .Distinct()
                    .ToArray();

                var root = bones.OrderBy(b => Depth(b, instance.transform)).FirstOrDefault();

                var text = new StringBuilder();
                text.AppendLine($"{clipName}  durée {clip.length:0.00} s, " +
                                $"{clip.frameRate:0} img/s, {bones.Length} os");
                text.AppendLine($"  racine : {(root != null ? root.name : "aucune")}");
                text.AppendLine("     t     racine    corps    plus bas");

                var step = 0.05f;
                var rootMin = float.MaxValue;
                var rootMax = float.MinValue;
                var lowMin = float.MaxValue;
                var lowMax = float.MinValue;

                for (var time = 0f; time <= clip.length + 0.0001f; time += step)
                {
                    playable.SetTime(Mathf.Min(time, clip.length));
                    graph.Evaluate();

                    var origin = instance.transform.position.y;
                    var rootY = root != null ? root.position.y - origin : 0f;
                    var bodyY = bones.Average(b => b.position.y) - origin;
                    var lowY = bones.Min(b => b.position.y) - origin;

                    rootMin = Mathf.Min(rootMin, rootY);
                    rootMax = Mathf.Max(rootMax, rootY);
                    lowMin = Mathf.Min(lowMin, lowY);
                    lowMax = Mathf.Max(lowMax, lowY);

                    text.AppendLine($"  {time,5:0.00}{rootY,9:0.000}{bodyY,9:0.000}{lowY,12:0.000}");
                }

                text.AppendLine($"  amplitude racine {(rootMax - rootMin) * 100f:0.0} cm, " +
                                $"plus bas {(lowMax - lowMin) * 100f:0.0} cm");

                return text.ToString();
            }
            finally
            {
                graph.Destroy();
                Object.DestroyImmediate(instance);
            }
        }

        private static int Depth(Transform bone, Transform root)
        {
            var depth = 0;

            for (var t = bone; t != null && t != root; t = t.parent)
            {
                depth++;
            }

            return depth;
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
