using System.Collections.Generic;
using System.Linq;
using System.Text;
using PensionRoyale.Interactions;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Qu'est-ce que l'évitement considère comme un obstacle dans le jardin, et combien ?
    ///
    /// La promenade au jardin rejette désormais 87 tirages sur 40 trajets et s'enfonce de
    /// 28 cm dans un carton : le chien « va n'importe où » parce qu'il ne trouve presque
    /// plus de destination libre. Reste à savoir ce qui encombre — les gros props, le
    /// décor ajouté à la main, ou le semis de touffes d'herbe, dont certaines pourraient
    /// dépasser le seuil des 45 cm et compter comme des murs.
    ///
    /// La question n'est pas « y a-t-il trop d'objets » mais « lesquels bloquent », et
    /// seule la seconde a une réponse actionnable.
    /// </summary>
    public static class GardenObstacleCensus
    {
        public static void Execute()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Pension.unity");
            Physics.SyncTransforms();

            var garden = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Where(t => t.name == "Jardin")
                .OrderByDescending(t => t.childCount)
                .FirstOrDefault();

            if (garden == null)
            {
                Debug.LogError("[Recensement] Jardin introuvable.");
                return;
            }

            var blocking = new Dictionary<string, (int count, float tallest, float widest)>();
            var free = 0;

            foreach (Transform child in garden)
            {
                var colliders = child.GetComponentsInChildren<Collider>()
                    .Where(c => !c.isTrigger)
                    .ToArray();

                if (colliders.Length == 0)
                {
                    free++;
                    continue;
                }

                var height = colliders.Max(c => c.bounds.size.y);

                if (height < DogNavigation.MinObstacleHeight)
                {
                    free++;
                    continue;
                }

                var width = colliders.Max(c => Mathf.Max(c.bounds.size.x, c.bounds.size.z));
                var key = child.name;

                if (blocking.TryGetValue(key, out var entry))
                {
                    blocking[key] = (entry.count + 1, Mathf.Max(entry.tallest, height),
                        Mathf.Max(entry.widest, width));
                }
                else
                {
                    blocking[key] = (1, height, width);
                }
            }

            var report = new StringBuilder();
            var total = blocking.Values.Sum(v => v.count);

            report.AppendLine($"Jardin : {garden.childCount} objets, dont {total} qui bloquent " +
                              $"le passage et {free} qu'on peut traverser.");
            report.AppendLine($"Seuil : {DogNavigation.MinObstacleHeight} m.");
            report.AppendLine();
            report.AppendLine("  nombre  haut   large   objet");

            foreach (var entry in blocking.OrderByDescending(e => e.Value.count))
            {
                report.AppendLine($"  {entry.Value.count,6}{entry.Value.tallest,7:0.00}" +
                                  $"{entry.Value.widest,8:0.00}   {entry.Key}");
            }

            // Et la surface réellement occupée : c'est elle qui dit si le jardin est encore
            // praticable, pas le nombre d'objets. Vingt buissons dans un coin ne gênent
            // personne ; vingt objets répartis sur toute la pelouse la rendent inutilisable.
            var area = blocking.Values.Sum(v => v.count * Mathf.PI * (v.widest * 0.5f) * (v.widest * 0.5f));

            report.AppendLine();
            report.AppendLine($"Emprise bloquante cumulée : {area:0} m², sur un jardin " +
                              $"d'environ 28 × 9 m = 252 m² de pelouse utile.");

            Debug.Log(report.ToString());
        }
    }
}
