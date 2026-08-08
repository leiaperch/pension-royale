using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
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
            "Assets/_Project/Scenes/Bain.unity",
            "Assets/_Project/Scenes/Elevage.unity",
            "Assets/_Project/Scenes/Agility.unity"
        };

        [MenuItem("Pension Royale/Tout reconstruire")]
        public static void Execute()
        {
            // Le menu d'abord, et il manquait à l'appel.
            //
            // « Tout reconstruire » refaisait tout **sauf lui** : la scène enregistrée
            // datait du 6 août et ne contenait plus qu'une caméra et un canevas vide —
            // zéro bouton, zéro texte, aucun EventSystem. Sur un téléphone comme sur un
            // PC, ça donne un écran bleu où rien ne répond au doigt, et rien dans les
            // journaux, puisqu'il n'y a aucune erreur : il n'y a rien du tout.
            //
            // Une scène qu'un constructeur fabrique et qu'une commande « tout
            // reconstruire » ignore finira toujours par dériver.
            MainMenuSceneBuilder.Run();

            PensionSceneBuilder.Run();

            // La scène d'élevage est refaite ici, contrairement à celle du bain : elle est
            // toute neuve et son constructeur bouge encore. La laisser de côté ferait
            // tourner le jeu sur une version périmée de la pièce sans que rien ne le dise.
            // L'ordre compte : ce constructeur ouvre une scène vide, donc il doit passer
            // **après** celui de la pension, qui enregistre la sienne au passage.
            BreedingSceneBuilder.Run();

            // Et le terrain de concours, pour la même raison : il est plus neuf encore que
            // la nurserie, et son tracé est le seul endroit du jeu où l'on joue vraiment.
            AgilitySceneBuilder.Run();

            // On rouvre la pension : le constructeur d'élevage laisse sa scène ouverte, et
            // appuyer sur Play juste après lancerait la partie **dans la nurserie**, sans
            // partie derrière. Le même piège a déjà coûté un démarrage inexpliqué au bain.
            EditorSceneManager.OpenScene(PensionSceneBuilder.ScenePath);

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
