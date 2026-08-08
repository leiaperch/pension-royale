using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Quel réglage d'import fait jouer la marche **sur place** ?
    ///
    /// Deux erreurs ont précédé ce banc, et elles valent d'être écrites.
    ///
    /// La première : « Bake Into Pose » avait été posé pour supprimer un à-coup, et c'est
    /// le contraire de ce qu'il fallait. Ranger le déplacement dans la pose, c'est le
    /// garder — le corps avance d'un mètre sur le cycle et revient d'un bond au bouclage.
    /// L'extraire comme mouvement racine le fait disparaître, notre animator ayant le
    /// mouvement racine désactivé.
    ///
    /// La seconde : le nœud dont on extrait ce mouvement est une propriété de **l'avatar**,
    /// donc du modèle qui porte le squelette, et pas des FBX d'animation. Le régler sur
    /// chaque clip ne fait rien du tout, en silence.
    ///
    /// On essaie donc les quatre combinaisons, on mesure chacune à travers un vrai
    /// animator, et on garde celle qui tient.
    /// </summary>
    public static class LocomotionExperiment
    {
        private const string ClipName = "_POLYGON_Dog_Locomotion_Walking";

        public static void Execute()
        {
            var skeleton = AvatarModel();
            var animation = FindModelByClip(ClipName);

            if (skeleton == null || animation == null)
            {
                Debug.LogError("[Essai] Modèle de squelette ou d'animation introuvable.");
                return;
            }

            var report = new StringBuilder();
            report.AppendLine($"Squelette : {skeleton}");
            report.AppendLine($"Animation : {animation}");
            report.AppendLine();

            var trials = new[]
            {
                (node: "", bake: true, nom: "avatar par défaut, rangé dans la pose"),
                (node: "", bake: false, nom: "avatar par défaut, extrait"),
                (node: "root_joint", bake: true, nom: "avatar sur root_joint, rangé dans la pose"),
                (node: "root_joint", bake: false, nom: "avatar sur root_joint, extrait")
            };

            foreach (var trial in trials)
            {
                SetMotionNode(skeleton, trial.node);
                SetBakeIntoPose(animation, trial.bake);

                report.AppendLine($"=== {trial.nom} ===");
                report.AppendLine(LocomotionRuntimeProbe.Measure(ClipName));
                report.AppendLine();
            }

            report.AppendLine("Le projet reste sur le dernier essai : reposer le bon réglage.");

            Debug.Log(report.ToString());
        }

        /// <summary>
        /// Repose les réglages d'import dans un état neutre et voulu.
        ///
        /// Le banc d'essai laisse le projet sur sa dernière combinaison, qui n'a aucune
        /// raison d'être la bonne. Et comme aucune des quatre ne change quoi que ce soit
        /// à l'image, autant que ce soit le réglage par défaut qui reste : « Bake Into
        /// Pose » suggère qu'on tient le déplacement par là, ce qui est faux et ferait
        /// perdre du temps au prochain qui cherchera.
        /// </summary>
        public static void Reset()
        {
            SetMotionNode(AvatarModel(), string.Empty);

            foreach (var clip in new[]
                     {
                         "_POLYGON_Dog_Locomotion_Walking",
                         "_POLYGON_Dog_Locomotion_Running"
                     })
            {
                var model = FindModelByClip(clip);

                if (model != null)
                {
                    SetBakeIntoPose(model, false);
                }
            }

            Debug.Log("[Essai] Réglages d'import remis au neutre. Le déplacement est " +
                      "retiré dans les copies, pas à l'import — voir BakeLocomotion.");
        }

        /// <summary>Le nœud dont l'avatar extrait le mouvement racine.</summary>
        public static void SetMotionNode(string modelPath, string motionNode)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
            importer.motionNodeName = motionNode;

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        /// <summary>« Bake Into Pose » sur la position XZ, clip par clip.</summary>
        public static void SetBakeIntoPose(string modelPath, bool bake)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);

            // Le FBX n'a aucun réglage explicite : on part de ceux que Unity déduit, sinon
            // on efface la découpe existante en écrivant un tableau vide.
            var clips = importer.clipAnimations.Length > 0
                ? importer.clipAnimations
                : importer.defaultClipAnimations;

            for (var i = 0; i < clips.Length; i++)
            {
                clips[i].lockRootPositionXZ = bake;
                clips[i].loopTime = true;
            }

            importer.clipAnimations = clips;

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        /// <summary>
        /// Le modèle qui porte l'avatar, remonté depuis la coque plutôt que deviné par son
        /// nom : « SK_Dog_ALL_01 » est un prefab, et son avatar vient d'un tout autre
        /// fichier. Chercher le modèle au nom du prefab ne rend rien, sans rien dire.
        /// </summary>
        public static string AvatarModel()
        {
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/Dog.prefab");
            var animator = shell != null ? shell.GetComponent<Animator>() : null;

            return animator != null && animator.avatar != null
                ? AssetDatabase.GetAssetPath(animator.avatar)
                : null;
        }

        public static string FindModelByClip(string clipName)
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
    }
}
