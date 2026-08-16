using System.Linq;
using System.Text;
using PensionRoyale.Interactions;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Que peut heurter un chien dans le jardin, et que traverse-t-il sans le savoir ?
    ///
    /// L'évitement lit la collision de la scène : il lance des rayons et contourne ce
    /// qu'ils rencontrent. Un objet **sans collider** ne rencontre rien. Il est alors
    /// parfaitement visible, parfaitement solide à l'œil, et parfaitement traversable —
    /// et aucune mesure de trajectoire ne le signalera, puisque la sonde de trajectoire
    /// travaille elle aussi sur les colliders.
    ///
    /// C'est l'angle mort de tout ce qui a été mesuré jusqu'ici sur l'évitement.
    /// </summary>
    public static class GardenColliderProbe
    {
        public static void Execute()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Pension.unity");

            var garden = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Where(t => t.name == "Jardin")
                .OrderByDescending(t => t.childCount)
                .FirstOrDefault();

            if (garden == null)
            {
                Debug.LogError("[Jardin] introuvable.");
                return;
            }

            var report = new StringBuilder();
            report.AppendLine($"Jardin : {garden.childCount} objets.");
            report.AppendLine();

            var traversables = 0;
            var invisibles = 0;

            foreach (Transform child in garden)
            {
                var renderers = child.GetComponentsInChildren<Renderer>();

                if (renderers.Length == 0)
                {
                    continue;
                }

                var bounds = renderers[0].bounds;

                foreach (var r in renderers)
                {
                    bounds.Encapsulate(r.bounds);
                }

                // Ce que l'évitement considère comme un obstacle : assez haut pour ne pas
                // se marcher dessus. En dessous, l'absence de collider est sans importance.
                var compte = bounds.size.y >= DogNavigation.MinObstacleHeight;

                if (!compte)
                {
                    continue;
                }

                var colliders = child.GetComponentsInChildren<Collider>()
                    .Where(c => !c.isTrigger)
                    .ToArray();

                if (colliders.Length == 0)
                {
                    traversables++;
                    report.AppendLine($"  TRAVERSABLE  {child.name,-38} " +
                                      $"haut de {bounds.size.y:0.00} m, en {child.position}");
                    continue;
                }

                // Et un collider trop bas ne vaut guère mieux : l'évitement l'ignore, parce
                // qu'il croit qu'on peut marcher dessus.
                var solide = colliders.Max(c => c.bounds.size.y);

                if (solide < DogNavigation.MinObstacleHeight)
                {
                    invisibles++;
                    report.AppendLine($"  TROP BAS     {child.name,-38} " +
                                      $"objet {bounds.size.y:0.00} m, collider {solide:0.00} m");
                }
            }

            report.AppendLine();
            report.AppendLine($"{traversables} objet(s) sans collider, " +
                              $"{invisibles} avec un collider trop bas pour compter.");
            report.AppendLine($"Seuil d'obstacle : {DogNavigation.MinObstacleHeight} m.");

            Debug.Log(report.ToString());
        }
    }
}
