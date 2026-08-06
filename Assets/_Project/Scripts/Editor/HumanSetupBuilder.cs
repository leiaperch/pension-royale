using System.IO;
using PensionRoyale.People;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Construit la coquille des humains, sur le même principe que celle des chiens : un
    /// seul squelette partagé, neuf maillages, et un seul actif à la fois.
    ///
    /// Les prefabs « SM_Chr_ » livrés par le pack sont les variantes **statiques**, figées
    /// en croix. Le FBX, lui, contient un avatar Humanoïde valide de quarante-neuf os. On
    /// part donc du FBX et jamais des prefabs : c'est toute la différence entre un client
    /// et un mannequin de vitrine.
    /// </summary>
    public static class HumanSetupBuilder
    {
        private const string ModelPath = "Assets/Synty/PolygonTown/Models/Characters/Characters.fbx";
        private const string PrefabDir = "Assets/_Project/Prefabs";
        private const string PrefabPath = PrefabDir + "/Humain.prefab";

        [MenuItem("Pension Royale/Construire la coquille des humains")]
        public static void Execute()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);

            if (model == null)
            {
                Debug.LogError($"[Humains] Modèle introuvable : {ModelPath}");
                return;
            }

            Directory.CreateDirectory(PrefabDir);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely,
                InteractionMode.AutomatedAction);
            instance.name = "Humain";

            var animator = instance.GetComponent<Animator>();

            if (animator == null)
            {
                animator = instance.AddComponent<Animator>();
            }

            var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            animator.avatar = AssetDatabase.LoadAssetAtPath<Avatar>(ModelPath) ?? importer.sourceAvatar;
            animator.applyRootMotion = false;

            ApplyMaterial(instance);
            RestPose(animator);

            // Le volume de sélection est porté par la racine : les maillages sont échangés
            // à l'exécution et un collider posé sur l'un d'eux disparaîtrait avec lui.
            var capsule = instance.AddComponent<CapsuleCollider>();
            capsule.height = 1.8f;
            capsule.radius = 0.32f;
            capsule.center = new Vector3(0f, 0.9f, 0f);

            instance.AddComponent<HumanView>();
            instance.AddComponent<HumanAgent>();

            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            Object.DestroyImmediate(instance);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[Humains] Coquille enregistrée : {PrefabPath}");
        }

        /// <summary>
        /// Descend les bras le long du corps.
        ///
        /// On ne devine aucun axe : on mesure la direction actuelle du segment, et on
        /// applique la rotation qui l'amène où on la veut. Une rotation locale en degrés
        /// dépend de l'orientation que le pack a donnée à ses os, et le premier essai a
        /// envoyé les deux bras en l'air.
        /// </summary>
        private static void RestPose(Animator animator)
        {
            if (animator.avatar == null || !animator.avatar.isValid)
            {
                Debug.LogWarning("[Humains] Avatar absent ou invalide : la pose en croix restera.");
                return;
            }

            // Les bras tombent, très légèrement écartés du corps.
            PointSegment(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm,
                new Vector3(-0.18f, -1f, 0f));
            PointSegment(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
                new Vector3(0.18f, -1f, 0f));

            // Les avant-bras suivent, un rien vers l'avant : parfaitement verticaux, ils
            // donnent une raideur de soldat au garde-à-vous.
            PointSegment(animator, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
                new Vector3(-0.12f, -1f, 0.22f));
            PointSegment(animator, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
                new Vector3(0.12f, -1f, 0.22f));
        }

        /// <summary>
        /// Oriente l'os pour que le segment qui va de <paramref name="from"/> à
        /// <paramref name="to"/> pointe dans la direction voulue, exprimée dans le repère
        /// du personnage.
        /// </summary>
        private static void PointSegment(Animator animator, HumanBodyBones from,
            HumanBodyBones to, Vector3 wantedLocalDirection)
        {
            var bone = animator.GetBoneTransform(from);
            var child = animator.GetBoneTransform(to);

            if (bone == null || child == null)
            {
                Debug.LogWarning($"[Humains] Os absent de l'avatar : {from} ou {to}");
                return;
            }

            var current = child.position - bone.position;

            if (current.sqrMagnitude < 0.0001f)
            {
                return;
            }

            var wanted = animator.transform.TransformDirection(wantedLocalDirection.normalized);
            bone.rotation = Quaternion.FromToRotation(current.normalized, wanted) * bone.rotation;
        }

        /// <summary>
        /// Réassigne le matériau du pack. Les maillages d'un FBX sortent sans matériau
        /// extrait et rendent tout en gris uni : c'est le piège classique, déjà payé une
        /// fois sur les chiens, où l'on croit à un problème d'éclairage.
        /// </summary>
        private static void ApplyMaterial(GameObject instance)
        {
            const string materialPath = "Assets/Synty/PolygonTown/Materials/Alts/PolygonTown_01_A.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);

            if (material == null)
            {
                Debug.LogWarning($"[Humains] Matériau introuvable : {materialPath}");
                return;
            }

            foreach (var renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                renderer.sharedMaterial = material;
            }
        }
    }
}
