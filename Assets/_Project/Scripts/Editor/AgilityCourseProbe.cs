using System.Linq;
using System.Text;
using PensionRoyale.Agility;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Le parcours est-il jouable ?
    ///
    /// Un tracé peut être joli et injouable. Ce qui décide, c'est l'espacement : deux
    /// obstacles trop rapprochés voient leurs fenêtres de tir se chevaucher, et une tape
    /// devient ambiguë — la joueuse vise le second et valide le premier. Trop éloignés, le
    /// rythme retombe et l'on attend.
    ///
    /// On mesure donc l'écart entre points idéaux, en mètres et en secondes à l'allure de
    /// course. Le verdict est chiffré, pas ressenti.
    /// </summary>
    public static class AgilityCourseProbe
    {
        /// <summary>Allure d'un chien en pleine forme, la plus exigeante.</summary>
        private const float FastSpeed = 4f;

        public static void Execute()
        {
            if (!EditorSceneManager.GetActiveScene().path.EndsWith("Agility.unity"))
            {
                EditorSceneManager.OpenScene(AgilitySceneBuilder.ScenePath);
            }

            var track = Object.FindFirstObjectByType<AgilityTrack>();
            var markers = Object.FindObjectsByType<AgilityObstacleMarker>(FindObjectsSortMode.None);

            if (track == null || markers.Length == 0)
            {
                Debug.LogError("[Parcours] Pas de tracé ou pas d'obstacle.");
                return;
            }

            var ordered = markers
                .Select(m => (marker: m, distance: track.DistanceOf(m.transform.position)))
                .OrderBy(e => e.distance)
                .ToArray();

            var report = new StringBuilder();
            report.AppendLine($"Tracé de {track.Length:0.0} m, {ordered.Length} obstacles, " +
                              $"soit {track.Length / FastSpeed:0.0} s de course à {FastSpeed} m/s.");
            report.AppendLine();

            // Deux fenêtres larges qui se touchent : en deçà, une tape peut valider le
            // mauvais obstacle. C'est le seuil qui rend un parcours ambigu.
            var minimum = AgilityRun.GoodWindow * 2f;

            report.AppendLine($"Écart minimum sans chevauchement : {minimum:0.0} m " +
                              $"({minimum / FastSpeed * 1000f:0} ms à pleine allure).");
            report.AppendLine();

            var previous = 0f;
            var tight = 0;
            var crossing = 0;

            for (var i = 0; i < ordered.Length; i++)
            {
                var obstacle = new AgilityObstacle(ordered[i].marker.Kind, ordered[i].distance);
                var ideal = obstacle.IdealDistance;
                var gap = i == 0 ? ideal : ideal - previous;
                var flag = i > 0 && gap < minimum ? "  CHEVAUCHEMENT" : string.Empty;

                if (!string.IsNullOrEmpty(flag))
                {
                    tight++;
                }

                // Et de quoi il dispose pour se dérober : entre le dernier moment où l'on
                // peut encore taper et l'obstacle lui-même. Sans cette marge, un refus est
                // constaté trop tard et le chien ne peut que traverser.
                var deadline = obstacle.Deadline(AgilityRun.GoodWindow);
                var swerve = obstacle.Distance - deadline;
                var swerveFlag = obstacle.Kind != AgilityObstacleKind.Slalom && swerve <= 0f
                    ? "  TRAVERSE"
                    : string.Empty;

                if (!string.IsNullOrEmpty(swerveFlag))
                {
                    crossing++;
                }

                report.AppendLine($"  {i + 1,2}. {obstacle.Kind,-8} à {obstacle.Distance,5:0.0} m, " +
                                  $"tape à {ideal,5:0.0} m, écart {gap,5:0.0} m " +
                                  $"({gap / FastSpeed * 1000f,4:0} ms), " +
                                  $"dérobade {swerve,4:0.0} m{flag}{swerveFlag}");

                previous = ideal;
            }

            report.AppendLine();
            report.AppendLine(tight == 0
                ? "Aucun chevauchement : chaque tape ne peut viser qu'un obstacle."
                : $"{tight} écart(s) trop serré(s) : la tape y devient ambiguë.");

            report.AppendLine(crossing == 0
                ? "Chaque obstacle laisse de quoi se dérober : un refus se contourne."
                : $"{crossing} obstacle(s) sans marge : le refus y arrive trop tard, " +
                  "le chien ne peut que traverser.");

            // Et la fin du tracé : il doit rester de quoi franchir la ligne après le
            // dernier obstacle, sinon le parcours se termine sur un saut en suspens.
            var tail = track.Length - ordered[ordered.Length - 1].distance;
            report.AppendLine($"Après le dernier obstacle : {tail:0.0} m " +
                              $"({tail / FastSpeed:0.0} s) avant la ligne.");

            Debug.Log(report.ToString());
        }
    }
}
