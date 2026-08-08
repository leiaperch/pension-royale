using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Jusqu'où va la scène, et jusqu'où la caméra doit voir.
    ///
    /// Le plan lointain n'est pas un réglage anodin : c'est lui qui fixe la précision du
    /// tampon de profondeur, et cette précision se répartit de façon très inégale — presque
    /// tout près du plan proche, presque rien au loin. Un plan lointain dix fois trop grand
    /// coûte donc dix fois la précision là où l'on regarde.
    ///
    /// Sur un PC, un tampon de 24 bits pardonne. Sur un téléphone, où il tombe souvent à
    /// 16, les surfaces voisines se mettent à se disputer le pixel d'une image à l'autre :
    /// les murs grouillent.
    ///
    /// On mesure donc l'emprise réelle, plutôt que de choisir un chiffre rond.
    /// </summary>
    public static class SceneExtentProbe
    {
        private static readonly string[] Scenes =
        {
            "Assets/_Project/Scenes/Pension.unity",
            "Assets/_Project/Scenes/Agility.unity",
            "Assets/_Project/Scenes/MainMenu.unity"
        };

        public static void Execute()
        {
            var report = new StringBuilder();

            foreach (var path in Scenes)
            {
                var scene = EditorSceneManager.OpenScene(path);
                var renderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
                var cameras = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);

                if (renderers.Length == 0 || cameras.Length == 0)
                {
                    report.AppendLine($"{scene.name} : rien à mesurer.");
                    continue;
                }

                var bounds = renderers[0].bounds;

                foreach (var renderer in renderers)
                {
                    bounds.Encapsulate(renderer.bounds);
                }

                var camera = cameras[0];

                // La distance qui compte : du point de vue au coin le plus éloigné de la
                // scène. C'est le minimum que le plan lointain doit couvrir.
                var corners = new[]
                {
                    new Vector3(bounds.min.x, bounds.min.y, bounds.min.z),
                    new Vector3(bounds.max.x, bounds.min.y, bounds.min.z),
                    new Vector3(bounds.min.x, bounds.min.y, bounds.max.z),
                    new Vector3(bounds.max.x, bounds.min.y, bounds.max.z),
                    new Vector3(bounds.min.x, bounds.max.y, bounds.min.z),
                    new Vector3(bounds.max.x, bounds.max.y, bounds.min.z),
                    new Vector3(bounds.min.x, bounds.max.y, bounds.max.z),
                    new Vector3(bounds.max.x, bounds.max.y, bounds.max.z)
                };

                var farthest = corners.Max(c => Vector3.Distance(camera.transform.position, c));
                var ratio = camera.farClipPlane / Mathf.Max(0.001f, camera.nearClipPlane);

                report.AppendLine($"=== {scene.name} ===");
                report.AppendLine($"  emprise : {bounds.size.x:0} × {bounds.size.y:0} × " +
                                  $"{bounds.size.z:0} m");
                report.AppendLine($"  coin le plus loin de la caméra : {farthest:0} m");
                report.AppendLine($"  caméra : proche {camera.nearClipPlane}, " +
                                  $"lointain {camera.farClipPlane}, rapport {ratio:0}");
                report.AppendLine($"  suffirait : lointain {farthest * 1.25f:0} m " +
                                  $"(rapport {farthest * 1.25f / camera.nearClipPlane:0})");
                report.AppendLine();
            }

            Debug.Log(report.ToString());
        }
    }
}
