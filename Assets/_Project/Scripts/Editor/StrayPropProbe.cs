using System.Linq;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Y a-t-il de l'herbe qui pousse dans les chambres ?
    ///
    /// La capture de la chambre 1 en montre trois ou quatre touffes sur le parquet. Ça
    /// peut venir du semis du jardin, d'un reste d'une version précédente, ou d'un objet
    /// que je prends pour de l'herbe et qui n'en est pas. On ne tranche pas ça à l'œil sur
    /// une image en 1280 de large : on demande à la scène.
    /// </summary>
    public static class StrayPropProbe
    {
        public static void Execute()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Pension.unity");

            var report = new StringBuilder();

            // Le bâtiment occupe z > -3,5 (le couloir commence à -3). Tout ce qui est
            // végétal et se trouve là-dedans est au mauvais endroit.
            var outdoors = new[] { "Grass_Patch", "Grass_Edge", "FlowerPatch", "Env_Plant_", "Env_Bush" };

            var strays = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Where(t => outdoors.Any(token => t.name.Contains(token)))
                // Le seuil descend à -4,5 : le couloir commence à -3, et une touffe posée
                // à -3,2 dépasse dedans par son seul rayon. Le premier filtre, calé pile
                // sur le bord du couloir, laissait donc passer exactement les coupables.
                .Where(t => t.position.z > -4.5f && Mathf.Abs(t.position.x) < 22f)
                .OrderBy(t => t.position.x)
                .ToArray();

            report.AppendLine($"{strays.Length} objet(s) de jardin dans l'emprise du bâtiment.");

            foreach (var stray in strays.Take(40))
            {
                var chain = stray.parent != null
                    ? (stray.parent.parent != null ? stray.parent.parent.name + " / " : "") +
                      stray.parent.name
                    : "(racine)";

                report.AppendLine($"  {stray.name,-30} en {stray.position}  sous  {chain}");
            }

            // Et l'inventaire complet de la chambre que la capture montre : la question
            // « qu'est-ce que c'est, ces brins verts sur le parquet » ne se règle pas en
            // regardant plus fort une image de 1280 pixels de large.
            var viewpoint = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .FirstOrDefault(t => t.name == "Chambre 1");

            if (viewpoint != null)
            {
                report.AppendLine();
                report.AppendLine($"=== Ce que cadre « Chambre 1 » (caméra en {viewpoint.position}) ===");

                var contents = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                    .Where(r => Mathf.Abs(r.bounds.center.x - viewpoint.position.x) < 2.6f)
                    .Where(r => r.bounds.center.z > 0f && r.bounds.center.z < 5f)
                    .Where(r => r.bounds.center.y < 1.2f)
                    .OrderBy(r => r.bounds.center.z)
                    .ToArray();

                foreach (var item in contents)
                {
                    report.AppendLine($"  {item.name,-32} y={item.bounds.center.y:0.00}  " +
                                      $"sous {(item.transform.parent != null ? item.transform.parent.name : "(racine)")}");
                }
            }

            Debug.Log(report.ToString());
        }
    }
}
