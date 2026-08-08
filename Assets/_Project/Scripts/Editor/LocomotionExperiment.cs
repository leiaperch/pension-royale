using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Quel réglage d'import fait jouer la marche **sur place** ?
    ///
    /// Le raisonnement seul n'a pas suffi : « Bake Into Pose » a été posé pour supprimer un
    /// à-coup, et il en a créé un autre. Ranger le déplacement dans la pose, c'est
    /// justement le garder — le corps avance sur le cycle et revient d'un bond au
    /// bouclage. L'inverse, l'extraire comme mouvement racine, le fait disparaître, notre
    /// animator ayant le mouvement racine désactivé.
    ///
    /// Encore faut-il l'extraire du bon nœud : Unity le prend sur celui qu'il croit être
    /// la racine, et ici c'est « root_joint » qui porte la translation.
    ///
    /// On essaie donc, on mesure, on garde. Chaque essai réimporte le FBX et
    /// ré-échantillonne le clip sur le vrai squelette.
    /// </summary>
    public static class LocomotionExperiment
    {
        private const string ShellPath = "Assets/_Project/Prefabs/Dog.prefab";
        private const string ClipName = "_POLYGON_Dog_Locomotion_Walking";

        public static void Execute()
        {
            var path = FindModel(ClipName);

            if (path == null)
            {
                Debug.LogError($"[Essai] Modèle introuvable pour {ClipName}");
                return;
            }

            var report = new StringBuilder();
            report.AppendLine($"Modèle : {path}");
            report.AppendLine(Hierarchy());
            report.AppendLine();

            var trials = new[]
            {
                (node: "", bake: true,  nom: "nœud par défaut, rangé dans la pose (actuel)"),
                (node: "", bake: false, nom: "nœud par défaut, extrait"),
                (node: "root_joint", bake: true,  nom: "root_joint, rangé dans la pose"),
                (node: "root_joint", bake: false, nom: "root_joint, extrait")
            };

            foreach (var trial in trials)
            {
                Apply(path, trial.node, trial.bake);
                report.AppendLine($"  {trial.nom,-45} : {Seam()}");
            }

            report.AppendLine();
            report.AppendLine("Le FBX reste sur le dernier essai : relire avant de conclure.");

            Debug.Log(report.ToString());
        }

        /// <summary>Pose un réglage et réimporte, pour que la mesure porte sur le résultat.</summary>
        private static void Apply(string path, string motionNode, bool bakeIntoPose)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);

            var clips = importer.clipAnimations.Length > 0
                ? importer.clipAnimations
                : importer.defaultClipAnimations;

            for (var i = 0; i < clips.Length; i++)
            {
                clips[i].lockRootPositionXZ = bakeIntoPose;
                clips[i].loopTime = true;
            }

            importer.clipAnimations = clips;
            importer.motionNodeName = motionNode;

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        /// <summary>Le saut de position à la couture, en centimètres, sur les os du maillage.</summary>
        private static string Seam()
        {
            var clip = FindClip(ClipName);
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>(ShellPath);

            if (clip == null || shell == null)
            {
                return "clip ou coque introuvable";
            }

            var instance = Object.Instantiate(shell);

            try
            {
                var skinned = instance.GetComponentsInChildren<SkinnedMeshRenderer>()
                    .SelectMany(r => r.bones)
                    .Where(b => b != null)
                    .Distinct()
                    .ToArray();

                var step = 1f / Mathf.Max(1f, clip.frameRate);

                var seam = Jump(clip, instance, skinned, clip.length - step, 0f);
                var stride = Jump(clip, instance, skinned, clip.length * 0.5f,
                    clip.length * 0.5f + step);

                return $"couture {seam.distance * 100f,6:0.0} cm ({seam.bone}), " +
                       $"image courante {stride.distance * 100f:0.0} cm";
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static (float distance, string bone) Jump(AnimationClip clip,
            GameObject instance, Transform[] bones, float from, float to)
        {
            clip.SampleAnimation(instance, from);
            var before = bones.Select(b => b.localPosition).ToArray();

            clip.SampleAnimation(instance, to);

            var worst = 0f;
            var name = "-";

            for (var i = 0; i < bones.Length; i++)
            {
                var distance = Vector3.Distance(before[i], bones[i].localPosition);

                if (distance > worst)
                {
                    worst = distance;
                    name = bones[i].name;
                }
            }

            return (worst, name);
        }

        /// <summary>La chaîne du haut du squelette : qui est sous qui.</summary>
        private static string Hierarchy()
        {
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>(ShellPath);

            if (shell == null)
            {
                return "coque introuvable";
            }

            var instance = Object.Instantiate(shell);

            try
            {
                var node = instance.GetComponentsInChildren<Transform>()
                    .FirstOrDefault(t => t.name == "root_joint");

                if (node == null)
                {
                    return "pas de « root_joint »";
                }

                var chain = new System.Collections.Generic.List<string>();

                for (var t = node; t != null; t = t.parent)
                {
                    chain.Insert(0, t.name);
                }

                return "Chaîne : " + string.Join(" > ", chain);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static string FindModel(string clipName)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);

                if (AssetDatabase.LoadAllAssetsAtPath(path)
                    .Any(a => a is AnimationClip clip && clip.name == clipName))
                {
                    return path;
                }
            }

            return null;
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
