using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Sonde de reconnaissance : qu'est-ce qui, dans une chambre et dans le jardin,
    /// porte de quoi arrêter un chien ?
    ///
    /// Le déplacement est en ligne droite, et on veut lui donner un évitement. Avant
    /// d'écrire quoi que ce soit, il faut savoir ce que le monde offre : quels objets ont
    /// un collider, sur quelle couche, et lesquels n'en ont pas alors qu'ils occupent de
    /// la place.
    /// </summary>
    public static class ObstacleProbe
    {
        public static void Execute()
        {
            var report = new StringBuilder();
            var roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            var building = roots.FirstOrDefault(r => r.name == "Bâtiment");

            if (building == null)
            {
                Debug.LogError("[Sonde] Pas de « Bâtiment » dans la scène active.");
                return;
            }

            report.AppendLine("=== Racines de la scène ===");
            foreach (var root in roots)
            {
                report.AppendLine($"  {root.name}");
            }

            // Une chambre au hasard, et le jardin.
            var rooms = new List<Transform>();
            foreach (Transform child in building.transform)
            {
                if (child.name.StartsWith("Chambre") || child.name.Contains("Jardin") ||
                    child.name.Contains("Enclos") || child.name.Contains("Chenil"))
                {
                    rooms.Add(child);
                }
            }

            report.AppendLine();
            report.AppendLine("=== Enfants directs de Bâtiment ===");
            foreach (Transform child in building.transform)
            {
                report.AppendLine($"  {child.name}  pos={Fmt(child.position)}");
            }

            var targets = rooms.Take(2).ToList();

            foreach (var room in targets)
            {
                report.AppendLine();
                report.AppendLine($"=== {room.name} : contenu ===");

                foreach (Transform child in room)
                {
                    var col = child.GetComponentInChildren<Collider>();
                    var ren = child.GetComponentInChildren<Renderer>();
                    var size = ren != null ? Fmt(ren.bounds.size) : "-";
                    var colInfo = col == null
                        ? "SANS COLLIDER"
                        : $"{col.GetType().Name} trigger={col.isTrigger} couche={LayerMask.LayerToName(col.gameObject.layer)} " +
                          $"taille={Fmt(col.bounds.size)}";

                    report.AppendLine($"  {child.name}");
                    report.AppendLine($"      rendu={size}  pos={Fmt(child.position)}");
                    report.AppendLine($"      {colInfo}");
                }
            }

            // Les murs : où vivent-ils, et arrêtent-ils un rayon ?
            report.AppendLine();
            report.AppendLine("=== Colliders du bâtiment, par nom de parent immédiat ===");

            var byOwner = new Dictionary<string, int>();
            var sansCollider = new Dictionary<string, int>();

            foreach (var ren in building.GetComponentsInChildren<Renderer>())
            {
                var key = ren.transform.parent != null ? ren.transform.parent.name : "(racine)";

                if (ren.GetComponent<Collider>() != null ||
                    ren.GetComponentInParent<Collider>() != null)
                {
                    byOwner.TryGetValue(key, out var n);
                    byOwner[key] = n + 1;
                }
                else
                {
                    sansCollider.TryGetValue(key, out var n);
                    sansCollider[key] = n + 1;
                }
            }

            report.AppendLine("-- avec collider --");
            foreach (var pair in byOwner.OrderByDescending(p => p.Value).Take(25))
            {
                report.AppendLine($"  {pair.Value,4}  {pair.Key}");
            }

            report.AppendLine("-- sans collider --");
            foreach (var pair in sansCollider.OrderByDescending(p => p.Value).Take(25))
            {
                report.AppendLine($"  {pair.Value,4}  {pair.Key}");
            }

            report.AppendLine();
            report.AppendLine($"Total rendus : {building.GetComponentsInChildren<Renderer>().Length}, " +
                              $"total colliders : {building.GetComponentsInChildren<Collider>().Length}");

            Debug.Log(report.ToString());
        }

        private static string Fmt(Vector3 v) =>
            $"({v.x:0.00}, {v.y:0.00}, {v.z:0.00})";
    }
}
