using System.Linq;
using System.Text;
using PensionRoyale.Interactions;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Le chien passe-t-il **au-dessus** de l'agrès, ou au travers ?
    ///
    /// Le franchissement quitte volontairement l'évitement : on veut que le chien aille sur
    /// l'obstacle, pas qu'il le contourne. Mais alors plus rien ne le protège, et la seule
    /// chose qui décide s'il passe dessus ou dedans est la **hauteur du saut** — un chiffre
    /// que j'ai posé à l'œil, agrès par agrès, sans jamais le comparer à la hauteur des
    /// agrès eux-mêmes.
    ///
    /// La sonde rejoue la parabole du franchissement et la confronte au sommet de l'objet.
    /// </summary>
    public static class CrossHeightProbe
    {
        public static void Execute()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Pension.unity");

            var report = new StringBuilder();
            var spots = Object.FindObjectsByType<GardenPlaySpot>(FindObjectsSortMode.None)
                .OrderBy(s => s.DisplayName)
                .ToArray();

            report.AppendLine($"{spots.Length} agrès.");
            report.AppendLine();
            report.AppendLine("  agrès                   sommet    saut   marge");

            foreach (var spot in spots)
            {
                var renderers = spot.GetComponentsInChildren<Renderer>();

                if (renderers.Length == 0)
                {
                    continue;
                }

                var bounds = renderers[0].bounds;

                foreach (var r in renderers)
                {
                    bounds.Encapsulate(r.bounds);
                }

                // Le sommet de l'objet au-dessus du sol, et le sommet de la parabole. La
                // parabole culmine au milieu du franchissement, c'est-à-dire pile sur
                // l'agrès : c'est bien là qu'il faut les comparer.
                var sommet = bounds.max.y - spot.transform.position.y;
                var marge = spot.CrossHeight - sommet;

                if (spot.Climbs)
                {
                    // Un agrès qui se monte n'a pas de marge de saut : il en a un profil.
                    // On le sort en entier, c'est lui qui dit si la montée est régulière
                    // ou si le chien se téléporte au sommet d'une tranche à l'autre.
                    var profil = new System.Text.StringBuilder();
                    var precedent = 0f;
                    var pire = 0f;

                    for (var i = 0; i < spot.ProfileSamples; i++)
                    {
                        var h = spot.ProfileAt(i);
                        profil.Append($"{h:0.00} ");

                        if (i > 0)
                        {
                            pire = Mathf.Max(pire, Mathf.Abs(h - precedent));
                        }

                        precedent = h;
                    }

                    report.AppendLine($"  {spot.DisplayName,-22}{sommet,8:0.00}      —       —  " +
                                      $"se monte, profil {profil}");
                    report.AppendLine($"      plus grande marche entre deux relevés : {pire:0.00} m");
                    continue;
                }

                var verdict = spot.CrossHeight <= 0.001f
                    ? "à plat, voulu"
                    : marge >= 0.15f
                        ? "passe dessus"
                        : marge >= 0f
                            ? "frôle"
                            : "TRAVERSE";

                // L'écart latéral compte autant que la hauteur pour ce qui se traverse à
                // plat : c'est lui, et lui seul, qui dégage le passage entre les piquets.
                var lateral = spot.WeaveCount > 0
                    ? $", zigzag {spot.Weave:0.00} m ×{spot.WeaveCount}"
                    : string.Empty;

                report.AppendLine($"  {spot.DisplayName,-22}{sommet,8:0.00}{spot.CrossHeight,8:0.00}" +
                                  $"{marge,8:0.00}  {verdict}{lateral}");

                // Et la part du saut que le clip fournit tout seul. Ce qui reste est ce que
                // le code ajoute sous les pattes du chien, et c'est cette part-là qui se
                // voit comme de la lévitation quand elle est grosse.
                if (spot.CrossHeight > 0.001f)
                {
                    for (var scale = 0.75f; scale <= 1.16f; scale += 0.40f)
                    {
                        var clip = 1.303f * scale;
                        var ajout = Mathf.Max(0f, spot.CrossHeight - clip);

                        report.AppendLine($"      échelle {scale:0.00} : clip {clip:0.00} m, " +
                                          $"code {ajout:0.00} m " +
                                          $"({(ajout <= 0.001f ? "saut entièrement animé" : $"{ajout / spot.CrossHeight * 100f:0} % ajouté")})");
                    }
                }
            }

            report.AppendLine();
            report.AppendLine("« à plat » est légitime pour ce qui se traverse — un cerceau, " +
                              "une pataugeoire, une rangée de piquets — mais alors c'est " +
                              "l'écart latéral qui doit dégager le passage, pas la hauteur.");

            Debug.Log(report.ToString());
        }
    }
}
