using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Configuration initiale du projet (ticket J1-02). Rejouable sans dommage :
    /// chaque étape vérifie l'existant avant de créer.
    /// </summary>
    public static class ProjectBootstrap
    {
        private const string SettingsDir = "Assets/_Project/Settings";
        private const string ScenesDir = "Assets/_Project/Scenes";
        private const string UrpAssetPath = SettingsDir + "/PensionRoyale_URP.asset";
        private const string RendererPath = SettingsDir + "/PensionRoyale_Renderer.asset";
        private const string ScenePath = ScenesDir + "/Pension.unity";

        private static readonly string[] ProjectFolders =
        {
            "Assets/_Project",
            "Assets/_Project/Art",
            "Assets/_Project/Prefabs",
            "Assets/_Project/Scenes",
            "Assets/_Project/ScriptableObjects",
            "Assets/_Project/Scripts",
            "Assets/_Project/Scripts/Editor",
            "Assets/_Project/Settings",
            "Assets/_Project/UI"
        };

        public static void Run()
        {
            CreateFolders();
            var urp = CreateUrpPipeline();
            ApplyPipeline(urp);
            ApplyPlayerSettings();
            CreateMainScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Bootstrap] Configuration terminée.");
        }

        private static void CreateFolders()
        {
            foreach (var folder in ProjectFolders)
            {
                if (AssetDatabase.IsValidFolder(folder)) continue;
                var parent = Path.GetDirectoryName(folder).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
                Debug.Log($"[Bootstrap] Dossier créé : {folder}");
            }

            AssetDatabase.Refresh();
        }

        private static UniversalRenderPipelineAsset CreateUrpPipeline()
        {
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);

            if (urp == null)
            {
                var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, RendererPath);

                urp = UniversalRenderPipelineAsset.Create(rendererData);
                urp.name = "PensionRoyale_URP";
                AssetDatabase.CreateAsset(urp, UrpAssetPath);
                Debug.Log("[Bootstrap] Pipeline URP créé.");
            }

            // Réglages réappliqués à chaque exécution, y compris sur un asset existant,
            // sinon changer une valeur ici resterait sans effet.
            urp.msaaSampleCount = 2;
            urp.shadowDistance = 30f;
            urp.shadowCascadeCount = 1;

            // HDR activé : sans lui les valeurs sont tranchées à 1 avant le tone mapping,
            // et les aplats saturés de Synty virent au blanc.
            urp.supportsHDR = true;

            EditorUtility.SetDirty(urp);
            return urp;
        }

        private static void ApplyPipeline(UniversalRenderPipelineAsset urp)
        {
            GraphicsSettings.defaultRenderPipeline = urp;

            var current = QualitySettings.GetQualityLevel();
            for (var i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }

            QualitySettings.SetQualityLevel(current, false);
            Debug.Log($"[Bootstrap] URP assigné sur {QualitySettings.names.Length} niveaux de qualité.");
        }

        private static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "Leia";
            PlayerSettings.productName = "Pension Royale";
            PlayerSettings.colorSpace = ColorSpace.Linear;

            // Paysage : on regarde dans une chambre en 3D, le portrait l'écraserait.
            // Décidé le 2026-08-06, voir GDD §7.3.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.leia.pensionroyale");
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);

            Debug.Log("[Bootstrap] PlayerSettings appliqués.");
        }

        private static void CreateMainScene()
        {
            if (File.Exists(ScenePath))
            {
                Debug.Log("[Bootstrap] Scène Pension déjà présente, conservée.");
                RegisterScene();
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var camera = Camera.main;
            if (camera != null)
            {
                camera.transform.SetPositionAndRotation(new Vector3(0f, 6f, -7f), Quaternion.Euler(35f, 0f, 0f));
                camera.clearFlags = CameraClearFlags.Skybox;
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterScene();
            Debug.Log("[Bootstrap] Scène Pension créée.");
        }

        private static void RegisterScene()
        {
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }
}
