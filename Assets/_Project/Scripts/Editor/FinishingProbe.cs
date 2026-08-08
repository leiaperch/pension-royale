using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Les trois derniers reproches, mesurés plutôt que cherchés à l'œil.
    ///
    /// Les chiens du menu qu'on ne voit pas, la baignoire en double, et les textes
    /// manquants. Trois symptômes sans rapport, mais qui se constatent tous dans les
    /// scènes enregistrées — donc sans lancer le jeu, et sans un cycle de build.
    /// </summary>
    public static class FinishingProbe
    {
        public static void Execute()
        {
            var report = new StringBuilder();

            Menu(report);
            Bathroom(report);
            Texts(report);

            Debug.Log(report.ToString());
        }

        /// <summary>Les chiens du menu sont-ils dans le champ de la caméra ?</summary>
        private static void Menu(StringBuilder report)
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/MainMenu.unity");

            var camera = Object.FindFirstObjectByType<Camera>();
            report.AppendLine("=== Les chiens du menu ===");

            if (camera == null)
            {
                report.AppendLine("  pas de caméra");
                return;
            }

            // Le cadrage réel du jeu, pas celui de la fenêtre de l'éditeur.
            camera.aspect = 2340f / 1080f;
            var planes = GeometryUtility.CalculateFrustumPlanes(camera);

            var dogs = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)
                .Select(r => r.transform.root)
                .Distinct()
                .ToArray();

            report.AppendLine($"  caméra en {camera.transform.position}, " +
                              $"champ {camera.fieldOfView}°");
            report.AppendLine($"  {dogs.Length} silhouette(s) trouvée(s)");

            foreach (var dog in dogs)
            {
                var renderers = dog.GetComponentsInChildren<Renderer>()
                    .Where(r => r.enabled)
                    .ToArray();

                if (renderers.Length == 0)
                {
                    report.AppendLine($"  {dog.name} : AUCUN RENDU ALLUMÉ");
                    continue;
                }

                var bounds = renderers[0].bounds;

                foreach (var r in renderers)
                {
                    bounds.Encapsulate(r.bounds);
                }

                var visible = GeometryUtility.TestPlanesAABB(planes, bounds);
                var distance = Vector3.Distance(camera.transform.position, bounds.center);

                // La taille à l'écran décide de tout : un chien dans le champ mais haut de
                // dix pixels ne se voit pas davantage qu'un chien hors champ.
                var height = bounds.size.y;
                var pixels = height / (2f * distance * Mathf.Tan(
                    camera.fieldOfView * 0.5f * Mathf.Deg2Rad)) * 1080f;

                report.AppendLine($"  {dog.name,-22} {(visible ? "dans le champ" : "HORS CHAMP")}, " +
                                  $"à {distance:0} m, {pixels:0} px de haut, " +
                                  $"{renderers.Length} rendu(s)");
            }

            report.AppendLine();
        }

        /// <summary>Combien de baignoires, et lesquelles ?</summary>
        private static void Bathroom(StringBuilder report)
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Pension.unity");

            report.AppendLine("=== La salle de bain ===");

            var room = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .FirstOrDefault(t => t.name == "Salle de bain");

            if (room == null)
            {
                report.AppendLine("  introuvable");
                report.AppendLine();
                return;
            }

            // En profondeur, et pas seulement les enfants directs : la première version de
            // cette sonde n'a rien trouvé parce que les meubles sont rangés sous des
            // sous-objets. Une sonde qui ne trouve rien doit d'abord se soupçonner
            // elle-même.
            foreach (var child in room.GetComponentsInChildren<Transform>())
            {
                var lower = child.name.ToLower();

                if (lower.Contains("bath") || lower.Contains("tub") || lower.Contains("shower") ||
                    lower.Contains("sink") || lower.Contains("basin") || lower.Contains("wash"))
                {
                    report.AppendLine($"  {child.name}  en {child.position}");
                }
            }

            report.AppendLine("  -- tout le mobilier de la pièce --");

            foreach (Transform child in room)
            {
                report.AppendLine($"    {child.name}");
            }

            report.AppendLine();
        }

        /// <summary>Les textes sans police, ou vides, dans toutes les scènes.</summary>
        private static void Texts(StringBuilder report)
        {
            report.AppendLine("=== Les textes ===");

            foreach (var path in new[]
                     {
                         "Assets/_Project/Scenes/MainMenu.unity",
                         "Assets/_Project/Scenes/Pension.unity",
                         "Assets/_Project/Scenes/Bain.unity",
                         "Assets/_Project/Scenes/Elevage.unity",
                         "Assets/_Project/Scenes/Agility.unity"
                     })
            {
                var scene = EditorSceneManager.OpenScene(path);
                var texts = Object.FindObjectsByType<Text>(FindObjectsSortMode.None);

                var sansPolice = texts.Where(t => t.font == null).ToArray();
                var polices = texts.Where(t => t.font != null)
                    .Select(t => t.font.name)
                    .Distinct()
                    .ToArray();

                report.AppendLine($"  {scene.name,-10} {texts.Length,3} texte(s), " +
                                  $"{sansPolice.Length} SANS POLICE, " +
                                  $"police(s) : {(polices.Length > 0 ? string.Join(", ", polices) : "aucune")}");

                foreach (var t in sansPolice.Take(6))
                {
                    report.AppendLine($"      « {t.text} » dans {t.transform.parent?.name}");
                }
            }
        }
    }
}
