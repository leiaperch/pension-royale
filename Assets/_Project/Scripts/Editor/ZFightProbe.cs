using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Deux surfaces au même endroit, c'est un mur qui scintille.
    ///
    /// Quand deux faces sont exactement coplanaires, le GPU n'a aucun moyen de décider
    /// laquelle est devant : il en choisit une par pixel, et elle change d'une image à
    /// l'autre. Ça donne un grouillement caractéristique — et **c'est bien pire sur
    /// téléphone**, dont le tampon de profondeur est souvent moitié moins précis que celui
    /// d'un PC. D'où un décor impeccable dans l'éditeur et « full glitch » sur l'appareil.
    ///
    /// La sonde ne cherche donc pas des objets « à peu près au même endroit » mais des
    /// **rendus superposés** : même maillage, même position au centimètre.
    /// </summary>
    public static class ZFightProbe
    {
        /// <summary>
        /// En deçà, deux pivots sont le même point. Un centimètre : les pivots Synty
        /// tombent sur une grille de 2,50 m, deux panneaux voisins sont donc soit
        /// confondus, soit à des mètres l'un de l'autre.
        /// </summary>
        private const float SamePoint = 0.01f;

        public static void Execute()
        {
            var scene = EditorSceneManager.OpenScene(
                "Assets/_Project/Scenes/Pension.unity");

            var report = new StringBuilder();
            var renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);

            report.AppendLine($"{renderers.Length} rendus dans « {scene.name} ».");
            report.AppendLine();

            // Regroupés par maillage **et** position : deux objets identiques au même
            // point sont forcément superposés.
            var groups = new Dictionary<string, List<MeshRenderer>>();

            foreach (var renderer in renderers)
            {
                var filter = renderer.GetComponent<MeshFilter>();

                if (filter == null || filter.sharedMesh == null)
                {
                    continue;
                }

                var p = renderer.transform.position;
                var key = $"{filter.sharedMesh.name}|" +
                          $"{Mathf.Round(p.x / SamePoint)}|" +
                          $"{Mathf.Round(p.y / SamePoint)}|" +
                          $"{Mathf.Round(p.z / SamePoint)}";

                if (!groups.TryGetValue(key, out var list))
                {
                    groups[key] = list = new List<MeshRenderer>();
                }

                list.Add(renderer);
            }

            var doubles = groups.Where(g => g.Value.Count > 1)
                .OrderByDescending(g => g.Value.Count)
                .ToList();

            if (doubles.Count == 0)
            {
                report.AppendLine("Aucun rendu superposé.");
            }
            else
            {
                var total = doubles.Sum(d => d.Value.Count - 1);

                report.AppendLine($"{doubles.Count} endroit(s) portent des rendus " +
                                  $"superposés, soit {total} de trop :");
                report.AppendLine();

                foreach (var d in doubles.Take(20))
                {
                    var first = d.Value[0];
                    var mesh = first.GetComponent<MeshFilter>().sharedMesh.name;
                    var rotations = d.Value
                        .Select(r => Mathf.Round(r.transform.eulerAngles.y))
                        .Distinct()
                        .ToArray();

                    report.AppendLine($"  ×{d.Value.Count}  {mesh}");
                    report.AppendLine($"        en {first.transform.position}, " +
                                      $"cap(s) {string.Join(" / ", rotations)}°");
                    report.AppendLine($"        parents : " +
                                      $"{string.Join(", ", d.Value.Select(r => r.transform.parent != null ? r.transform.parent.name : "-").Distinct())}");
                }

                if (doubles.Count > 20)
                {
                    report.AppendLine($"  … et {doubles.Count - 20} autres.");
                }
            }

            Debug.Log(report.ToString());
        }
    }
}
