using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Quels shaders la pension emploie-t-elle, et lesquels tiennent sur Android ?
    ///
    /// Écrite après une capture d'écran où **les murs et le sol laissaient voir le décor
    /// extérieur** pendant que le chien et les meubles s'affichaient parfaitement. Une
    /// surface qui ne se dessine pas ne laisse pas de trace : le journal de build ne dit
    /// rien, et Unity ne peut même pas la peindre en magenta, son shader d'erreur étant
    /// absent du build — le journal l'a signalé au passage.
    ///
    /// On liste donc ce que chaque groupe d'objets utilise, et on demande à Unity si le
    /// shader tient sur la cible.
    /// </summary>
    public static class ShaderInventoryProbe
    {
        public static void Execute()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Pension.unity");

            var report = new StringBuilder();
            var renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);

            // Par shader : combien d'objets, et lesquels.
            var byShader = new Dictionary<string, List<MeshRenderer>>();

            foreach (var renderer in renderers)
            {
                foreach (var material in renderer.sharedMaterials)
                {
                    var name = material == null
                        ? "(matériau manquant)"
                        : material.shader == null
                            ? "(shader manquant)"
                            : material.shader.name;

                    if (!byShader.TryGetValue(name, out var list))
                    {
                        byShader[name] = list = new List<MeshRenderer>();
                    }

                    list.Add(renderer);
                }
            }

            report.AppendLine($"{renderers.Length} rendus, {byShader.Count} shaders.");
            report.AppendLine();

            foreach (var pair in byShader.OrderByDescending(p => p.Value.Count))
            {
                var shader = Shader.Find(pair.Key);

                // `isSupported` répond pour la plateforme active de l'éditeur : lancer
                // cette sonde après être passé sur Android est donc tout l'intérêt.
                var verdict = shader == null
                    ? "INTROUVABLE"
                    : shader.isSupported
                        ? "supporté"
                        : "NON SUPPORTÉ";

                var exemples = pair.Value
                    .Select(r => r.transform.parent != null ? r.transform.parent.name : r.name)
                    .Distinct()
                    .Take(3);

                report.AppendLine($"  {pair.Value.Count,4}  {verdict,-13} {pair.Key}");
                report.AppendLine($"        ex. : {string.Join(", ", exemples)}");
            }

            report.AppendLine();
            report.AppendLine($"Plateforme active de l'éditeur : " +
                              $"{EditorUserBuildSettings.activeBuildTarget}");

            Debug.Log(report.ToString());
        }
    }
}
