using System.Linq;
using System.Text;
using PensionRoyale.Interactions;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Les agrès du jardin sont-ils désignables, et atteignables ?
    ///
    /// Deux questions distinctes, et rater l'une des deux donne le même symptôme vu du
    /// canapé : « je tape et il ne se passe rien ». Ou bien le doigt ne touche pas
    /// l'agrès, ou bien les chiens n'ont pas de chemin jusqu'à lui.
    ///
    /// La seconde est la plus sournoise depuis que les chiens évitent les obstacles : un
    /// agrès posé contre la clôture ou derrière la niche est parfaitement visible, et
    /// pourtant inatteignable.
    /// </summary>
    public static class GardenPlayProbe
    {
        /// <summary>Portée du museau, à l'échelle 1. Voir DogView.MuzzleReach.</summary>
        private const float MuzzleReach = 0.76f;

        public static void Execute()
        {
            Physics.SyncTransforms();

            var spots = Object.FindObjectsByType<GardenPlaySpot>(FindObjectsSortMode.None)
                .OrderBy(s => s.transform.position.x)
                .ToArray();

            if (spots.Length == 0)
            {
                Debug.LogError("[Jardin] Aucun agrès marqué. Reconstruire la pension.");
                return;
            }

            var anchor = GameObject.Find("Ancrage jardin");

            if (anchor == null)
            {
                Debug.LogError("[Jardin] Pas d'« Ancrage jardin ».");
                return;
            }

            var report = new StringBuilder();
            report.AppendLine($"{spots.Length} agrès marqués. Départ : l'ancrage du jardin, " +
                              $"et les quatre places où les chiens se posent.");
            report.AppendLine();

            // Les mêmes places que celles où PensionRunner pose les chiens sortis.
            var lanes = new[] { 0f, -7.5f, 7.5f, -3.5f, 3.5f };
            var body = new GameObject("Sonde jardin");
            body.transform.localScale = Vector3.one;

            try
            {
                foreach (var spot in spots)
                {
                    // Le volume de désignation, et pas le premier collider venu : les
                    // prefabs Synty portent déjà leur MeshCollider, qui colle au maillage
                    // et qu'on ne vise pas au doigt. C'est le déclencheur large qu'on
                    // ajoute par-dessus qui compte.
                    var collider = spot.GetComponents<Collider>()
                        .FirstOrDefault(c => c.isTrigger);

                    var pickable = collider != null;

                    var reachable = 0;

                    foreach (var lane in lanes)
                    {
                        var from = anchor.transform.position + new Vector3(lane, 0f, 0f);
                        body.transform.position = from;

                        // Jusqu'au point d'arrêt, et non jusqu'au centre de l'agrès. Un
                        // chien s'arrête à la portée de son museau : viser le centre
                        // revient à demander s'il peut traverser l'objet, ce qu'on lui
                        // interdit précisément. La première version de cette sonde
                        // déclarait ainsi quatre agrès inatteignables alors qu'ils ne
                        // l'étaient pas.
                        var away = from - spot.transform.position;
                        away.y = 0f;

                        var stop = MuzzleReach + spot.ExtraStandoff;
                        var target = spot.transform.position + away.normalized * stop;

                        if (DogNavigation.PathIsClear(body.transform, from, target))
                        {
                            reachable++;
                        }
                    }

                    // Et la sortie : le chien ressort à l'opposé, à la même distance. Un
                    // agrès collé à la clôture serait abordable et pourtant infranchissable,
                    // ce qui donnerait un chien qui saute dans une barrière.
                    var exits = 0;

                    foreach (var lane in lanes)
                    {
                        var from = anchor.transform.position + new Vector3(lane, 0f, 0f);
                        var away = from - spot.transform.position;
                        away.y = 0f;

                        var stop = MuzzleReach + spot.ExtraStandoff;
                        var entry = spot.transform.position + away.normalized * stop;
                        var exit = spot.transform.position - away.normalized * stop;

                        body.transform.position = exit;

                        // Depuis la sortie vers l'entrée en passant au ras de l'agrès :
                        // c'est le demi-trajet d'après, celui qui ramène le chien.
                        if (DogNavigation.PathIsClear(body.transform, exit,
                                exit + (entry - exit).normalized * 0.6f))
                        {
                            exits++;
                        }
                    }

                    var volume = collider != null
                        ? $"{collider.bounds.size.x:0.0}×{collider.bounds.size.z:0.0} m"
                        : "SANS VOLUME";

                    var verdict = !pickable
                        ? "PAS DÉSIGNABLE (volume absent ou solide)"
                        : reachable == 0
                            ? "AUCUNE PLACE N'Y MÈNE"
                            : $"{reachable}/{lanes.Length} places y mènent en ligne droite";

                    var landing = exits == 0
                        ? "  SORTIE BOUCHÉE"
                        : $", {exits}/{lanes.Length} sorties dégagées";

                    // L'axe de franchissement, ramené à l'emprise de l'objet : c'est le
                    // seul chiffre qui dise si l'agrès se franchit dans le bon sens. Un
                    // trajet plus court que l'objet lui-même signifie qu'on le prend en
                    // travers, ce qui est juste pour une haie et faux pour un tunnel.
                    spot.GetCrossing(anchor.transform.position, out var crossFrom, out var crossTo);
                    var span = Vector3.Distance(crossFrom, crossTo);

                    var weave = spot.WeaveCount > 0
                        ? $", slalom {spot.WeaveCount}×{spot.Weave:0.00} m"
                        : string.Empty;

                    report.AppendLine($"  {spot.DisplayName,-22} volume {volume,-12} " +
                                      $"saut {spot.CrossHeight:0.00} m, trajet {span:0.0} m" +
                                      $"{weave}");
                    report.AppendLine($"      {verdict}{landing}");
                }
            }
            finally
            {
                Object.DestroyImmediate(body);
            }

            report.AppendLine();
            report.AppendLine("« En ligne droite » est un plancher, pas un plafond : les chiens " +
                              "contournent, donc une place qui n'y mène pas tout droit peut " +
                              "quand même arriver. Zéro sur cinq, en revanche, est un agrès " +
                              "à déplacer.");

            Debug.Log(report.ToString());
        }
    }
}
