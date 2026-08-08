using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Ce que le chien fait **vraiment** quand l'animator joue la marche.
    ///
    /// La sonde précédente échantillonnait le clip directement, et c'est ce qui l'a rendue
    /// aveugle : <c>SampleAnimation</c> applique les courbes brutes, sans rien savoir du
    /// mouvement racine. Les quatre réglages d'import donnaient donc quatre fois le même
    /// chiffre, alors que c'est justement là que tout se joue.
    ///
    /// Ici on monte un vrai graphe de lecture sur un Animator, avec le mouvement racine
    /// désactivé comme dans le jeu, et on l'évalue. C'est la lecture du jeu, sans le mode
    /// Play — lequel tue le pont d'outillage à tous les coups.
    /// </summary>
    public static class LocomotionRuntimeProbe
    {
        private const string ShellPath = "Assets/_Project/Prefabs/Dog.prefab";

        private static readonly string[] Clips =
        {
            "_POLYGON_Dog_Locomotion_Walking",
            "_POLYGON_Dog_Locomotion_Running"
        };

        public static void Execute()
        {
            var report = new StringBuilder();

            foreach (var name in Clips)
            {
                report.AppendLine(Measure(name));
                report.AppendLine(Measure(BakeLocomotion.CopyName(name)));
                report.AppendLine();
            }

            report.AppendLine(Airborne("_POLYGON_Dog_Locomotion_Jump_Running"));

            // Et surtout : ce que le contrôleur joue vraiment. Mesurer le bon clip pendant
            // que le jeu en joue un autre est le genre de vérification qui rassure à tort.
            report.AppendLine("=== Ce que le contrôleur du chien pointe ===");

            var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(
                "Assets/_Project/Settings/Dog_Animations.controller");

            if (controller == null)
            {
                report.AppendLine("  contrôleur introuvable");
            }
            else
            {
                foreach (var state in controller.layers[0].stateMachine.states)
                {
                    var motion = state.state.motion;
                    report.AppendLine($"  {state.state.name,-10} → " +
                                      $"{(motion != null ? motion.name : "aucun")}");
                }
            }

            Debug.Log(report.ToString());
        }

        /// <summary>
        /// Quelle part d'un clip de saut se passe en l'air ?
        ///
        /// La question n'est pas rhétorique : « Jump_Running » dure 1,43 s, ce qui à
        /// 3,6 m/s ferait 5,20 m de vol — plus que la traversée entière d'une haie. Le clip
        /// contient donc de l'élan et une réception, et prendre sa durée pour du temps en
        /// l'air fait sauter le chien du départ à l'arrivée.
        ///
        /// On mesure la hauteur des pattes : elles quittent le sol, et c'est ça, sauter.
        /// </summary>
        public static string Airborne(string clipName)
        {
            var clip = FindClip(clipName);
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>(ShellPath);

            if (clip == null || shell == null)
            {
                return $"{clipName} : introuvable";
            }

            var instance = Object.Instantiate(shell);
            var animator = instance.GetComponent<Animator>();
            animator.applyRootMotion = false;

            var graph = PlayableGraph.Create("Sonde saut");

            try
            {
                var playable = AnimationClipPlayable.Create(graph, clip);
                var output = AnimationPlayableOutput.Create(graph, "Sortie", animator);
                output.SetSourcePlayable(playable);

                // Les pattes : les os les plus bas du squelette déformant.
                var bones = instance.GetComponentsInChildren<SkinnedMeshRenderer>()
                    .SelectMany(r => r.bones)
                    .Where(b => b != null)
                    .Distinct()
                    .ToArray();

                var step = 1f / Mathf.Max(1f, clip.frameRate);
                var floor = float.MaxValue;
                var samples = new System.Collections.Generic.List<(float time, float low)>();

                for (var frame = 0; frame * step <= clip.length; frame++)
                {
                    var time = frame * step;
                    playable.SetTime(time);
                    graph.Evaluate();

                    var low = float.MaxValue;

                    foreach (var bone in bones)
                    {
                        low = Mathf.Min(low, bone.position.y - instance.transform.position.y);
                    }

                    samples.Add((time, low));
                    floor = Mathf.Min(floor, low);
                }

                // « En l'air » : la patte la plus basse est à plus de dix centimètres du
                // point le plus bas du cycle. En deçà, elle est posée ou elle l'effleure.
                var first = -1f;
                var last = -1f;

                foreach (var sample in samples)
                {
                    if (sample.low - floor <= 0.10f)
                    {
                        continue;
                    }

                    if (first < 0f)
                    {
                        first = sample.time;
                    }

                    last = sample.time;
                }

                if (first < 0f)
                {
                    return $"{clipName} : les pattes ne quittent jamais le sol.";
                }

                var span = last - first;

                return $"{clipName}  durée {clip.length:0.00} s\n" +
                       $"    en l'air de {first:0.00} à {last:0.00} s, soit {span:0.00} s\n" +
                       $"    à 3,6 m/s : {span * 3.6f:0.0} m de vol, sur {clip.length * 3.6f:0.0} m de clip";
            }
            finally
            {
                graph.Destroy();
                Object.DestroyImmediate(instance);
            }
        }

        public static string Measure(string clipName)
        {
            var clip = FindClip(clipName);
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>(ShellPath);

            if (clip == null || shell == null)
            {
                return $"{clipName} : clip ou coque introuvable";
            }

            var instance = Object.Instantiate(shell);
            var animator = instance.GetComponent<Animator>();

            if (animator == null)
            {
                Object.DestroyImmediate(instance);
                return $"{clipName} : la coque n'a pas d'Animator";
            }

            // Comme dans le jeu : c'est notre code qui déplace le chien.
            animator.applyRootMotion = false;

            var graph = PlayableGraph.Create("Sonde locomotion");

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

                var step = 1f / Mathf.Max(1f, clip.frameRate);

                // Course du corps sur un cycle : de combien le chien avance-t-il dans sa
                // propre coque, alors qu'il est censé pédaler sur place ?
                var min = Vector3.positiveInfinity;
                var max = Vector3.negativeInfinity;
                var previous = Vector3.zero;
                var worstStep = 0f;
                var worstAt = 0f;

                for (var frame = 0; frame * step <= clip.length; frame++)
                {
                    var time = frame * step;
                    playable.SetTime(time);
                    graph.Evaluate();

                    var body = Body(bones);
                    min = Vector3.Min(min, body);
                    max = Vector3.Max(max, body);

                    if (frame > 0)
                    {
                        var travelled = Vector3.Distance(previous, body);

                        if (travelled > worstStep)
                        {
                            worstStep = travelled;
                            worstAt = time;
                        }
                    }

                    previous = body;
                }

                // Et la couture : de la dernière image à la première.
                playable.SetTime(clip.length - step);
                graph.Evaluate();
                var last = Body(bones);

                playable.SetTime(0f);
                graph.Evaluate();
                var first = Body(bones);

                var seam = Vector3.Distance(last, first);
                var travel = max - min;

                var verdict = seam > 0.15f
                    ? $"RECHARGEMENT — le corps saute de {seam * 100f:0} cm au bouclage"
                    : "bouclage sur place";

                return $"{clipName}\n" +
                       $"    course du corps sur le cycle : X {travel.x * 100f:0.0} cm, " +
                       $"Y {travel.y * 100f:0.0} cm, Z {travel.z * 100f:0.0} cm\n" +
                       $"    pire déplacement entre deux images : {worstStep * 100f:0.0} cm " +
                       $"à {worstAt:0.00} s\n" +
                       $"    couture : {seam * 100f:0.0} cm\n" +
                       $"    {verdict}";
            }
            finally
            {
                graph.Destroy();
                Object.DestroyImmediate(instance);
            }
        }

        /// <summary>
        /// Le centre du squelette déformant. Plus stable qu'un os choisi : la patte va et
        /// vient à chaque pas, le corps entier ne devrait aller nulle part.
        /// </summary>
        private static Vector3 Body(Transform[] bones)
        {
            var sum = Vector3.zero;

            foreach (var bone in bones)
            {
                sum += bone.position;
            }

            return sum / Mathf.Max(1, bones.Length);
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
