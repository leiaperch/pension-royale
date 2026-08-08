using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Que traverse la caméra en changeant de pièce ?
    ///
    /// La vue ne saute pas d'un point de vue à l'autre : <c>CameraRig</c> pose une nouvelle
    /// vue de repos et son <c>LateUpdate</c> y amène la caméra par amortissement. Le trajet
    /// est donc un segment droit entre deux points de vue, et rien ne vérifie ce qu'il y a
    /// entre les deux.
    ///
    /// On tire ce segment et on regarde. Un mur traversé n'est pas une supposition : c'est
    /// un collider touché.
    /// </summary>
    public static class CameraTravelProbe
    {
        public static void Execute()
        {
            Physics.SyncTransforms();

            var holder = GameObject.Find("Points de vue");

            if (holder == null)
            {
                Debug.LogError("[Caméra] Pas de « Points de vue » dans la scène.");
                return;
            }

            var points = new List<Transform>();

            foreach (Transform child in holder.transform)
            {
                points.Add(child);
            }

            var report = new StringBuilder();
            report.AppendLine($"{points.Count} points de vue.");
            report.AppendLine();

            for (var i = 0; i < points.Count - 1; i++)
            {
                report.AppendLine(Segment(points[i], points[i + 1]));
            }

            // Et le trajet dont on se plaint : d'une chambre au jardin, qui n'est pas un
            // pas de côté mais la traversée de toute la pension.
            var garden = points.FirstOrDefault(p => p.name.ToLower().Contains("jardin"));

            if (garden != null)
            {
                report.AppendLine();
                report.AppendLine("-- vers le jardin, depuis chaque pièce --");

                foreach (var point in points.Where(p => p != garden))
                {
                    report.AppendLine(Segment(point, garden));
                }
            }

            Debug.Log(report.ToString());
        }

        private static string Segment(Transform from, Transform to)
        {
            var hits = Physics.RaycastAll(from.position, to.position - from.position,
                Vector3.Distance(from.position, to.position), ~0,
                QueryTriggerInteraction.Ignore);

            // Ce qui compte est le bâti : un chien ou une plante sur la trajectoire se
            // voit à peine, un mur qui passe au travers de l'écran est une déchirure.
            var walls = hits
                .Where(h => h.collider != null && h.collider.name.Contains("Wall"))
                .Select(h => h.collider.name)
                .Distinct()
                .ToArray();

            var verdict = walls.Length == 0
                ? "libre"
                : $"TRAVERSE {walls.Length} cloison(s) : {string.Join(", ", walls.Take(3))}";

            return $"  {from.name,-28} → {to.name,-28} " +
                   $"{Vector3.Distance(from.position, to.position),5:0.0} m  {verdict}";
        }
    }
}
