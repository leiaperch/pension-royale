using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Déclencheur de reconstruction, appelable sans passer par le menu. Sert au pilotage
    /// de l'éditeur à distance, où l'on ne peut pas cliquer.
    /// </summary>
    public static class RebuildNow
    {
        /// <summary>
        /// L'ordre compte : la première est celle qui démarre le jeu.
        /// </summary>
        private static readonly string[] Scenes =
        {
            "Assets/_Project/Scenes/MainMenu.unity",
            "Assets/_Project/Scenes/Pension.unity",
            "Assets/_Project/Scenes/Bain.unity"
        };

        [MenuItem("Pension Royale/Tout reconstruire")]
        public static void Execute()
        {
            PensionSceneBuilder.Run();
            RegisterScenes();
            Debug.Log("[Pension] Reconstruction terminée.");
        }

        /// <summary>
        /// Déclare les scènes dans les réglages de build.
        ///
        /// Sans ça, `SceneManager.LoadScene` échoue **à l'exécution seulement**, avec une
        /// erreur qui parle d'une scène absente alors que le fichier est bien là. Partir
        /// au bain planterait donc en jeu et nulle part ailleurs.
        /// </summary>
        [MenuItem("Pension Royale/Déclarer les scènes du build")]
        public static void RegisterScenes()
        {
            var entries = new List<EditorBuildSettingsScene>();

            foreach (var path in Scenes)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                {
                    Debug.LogWarning($"[Pension] Scène absente, non déclarée : {path}");
                    continue;
                }

                entries.Add(new EditorBuildSettingsScene(path, true));
            }

            EditorBuildSettings.scenes = entries.ToArray();
            Debug.Log($"[Pension] {entries.Count} scènes déclarées dans le build.");
        }
    }
}
