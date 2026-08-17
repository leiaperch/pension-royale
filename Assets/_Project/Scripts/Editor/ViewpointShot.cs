using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Rend les points de vue du jeu dans des PNG, sans build et sans mode Play.
    ///
    /// « Le décor manque de détails » est le seul reproche de cette session qu'aucune
    /// mesure ne tranche : la densité au mètre carré dit où c'est vide, elle ne dit pas si
    /// l'image est jolie. Il faut donc regarder — mais regarder coûte cher quand ça passe
    /// par un build, une installation et un téléphone.
    ///
    /// La caméra du jeu, posée sur les points de vue du jeu, avec ses vrais réglages :
    /// c'est le cadre exact que verra le joueur.
    /// </summary>
    public static class ViewpointShot
    {
        private const string OutputDir = "Captures";

        public static void Execute()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Pension.unity");
            Directory.CreateDirectory(OutputDir);

            var camera = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)
                .FirstOrDefault(c => c.CompareTag("MainCamera"));

            if (camera == null)
            {
                Debug.LogError("[Capture] Pas de caméra principale dans la scène.");
                return;
            }

            var wanted = new[] { "Jardin", "Jardin ouest", "Jardin est", "Chambre 1",
                                 "Chambre 2", "Accueil", "Chenil 1", "Chenil 2" };

            var viewpoints = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Where(t => wanted.Contains(t.name) && t.parent != null && t.parent.name == "Vues")
                .ToArray();

            if (viewpoints.Length == 0)
            {
                // Le nom du parent a pu changer : on retombe sur les noms seuls plutôt que
                // de ne rien capturer du tout.
                viewpoints = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                    .Where(t => wanted.Contains(t.name))
                    .ToArray();
            }

            var texture = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 1
            };

            var readback = new Texture2D(1280, 720, TextureFormat.RGB24, false);

            try
            {
                foreach (var viewpoint in viewpoints)
                {
                    camera.transform.SetPositionAndRotation(viewpoint.position, viewpoint.rotation);
                    camera.targetTexture = texture;
                    camera.Render();

                    var previous = RenderTexture.active;
                    RenderTexture.active = texture;
                    readback.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    readback.Apply();
                    RenderTexture.active = previous;

                    var path = Path.Combine(OutputDir,
                        viewpoint.name.Replace(' ', '_') + ".png");

                    File.WriteAllBytes(path, readback.EncodeToPNG());
                    Debug.Log($"[Capture] {path}");
                }
            }
            finally
            {
                camera.targetTexture = null;
                Object.DestroyImmediate(readback);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }
    }
}
