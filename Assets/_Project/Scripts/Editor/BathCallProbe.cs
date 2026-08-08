using System.Linq;
using System.Text;
using PensionRoyale.Interactions;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// La douche est-elle tapable depuis la vue de la salle de bain ?
    ///
    /// Un volume de désignation ne sert à rien s'il n'est pas dans le cadre, ou s'il est
    /// masqué par un meuble. Et la douche est dans l'angle du fond, derrière l'évier de
    /// toilettage : c'est exactement la position où l'on peut se tromper.
    ///
    /// On tire donc des rayons depuis le point de vue de la pièce, comme le fait le doigt,
    /// et on regarde ce qu'ils touchent en premier.
    /// </summary>
    public static class BathCallProbe
    {
        public static void Execute()
        {
            Physics.SyncTransforms();

            var spot = Object.FindFirstObjectByType<BathCallSpot>();
            var views = GameObject.Find("Points de vue");

            if (spot == null || views == null)
            {
                Debug.LogError("[Bain] Douche ou points de vue introuvables.");
                return;
            }

            var viewpoint = views.GetComponentsInChildren<Transform>()
                .FirstOrDefault(t => t.name == "Salle de bain");

            if (viewpoint == null)
            {
                Debug.LogError("[Bain] Pas de point de vue « Salle de bain ».");
                return;
            }

            var report = new StringBuilder();
            var trigger = spot.GetComponents<Collider>().FirstOrDefault(c => c.isTrigger);

            report.AppendLine($"« {spot.name} » en {spot.transform.position}, " +
                              $"vue depuis {viewpoint.position}.");
            report.AppendLine($"Volume d'appel : " +
                              $"{(trigger != null ? trigger.bounds.size.ToString("0.0") : "ABSENT")}");
            report.AppendLine();

            // Neuf visées réparties sur le volume : le centre, et huit points autour. Une
            // seule visée au centre dirait « ça marche » alors que la moitié du volume
            // serait masquée.
            var hits = 0;
            var total = 0;

            for (var x = -1; x <= 1; x++)
            {
                for (var y = -1; y <= 1; y++)
                {
                    if (trigger == null)
                    {
                        continue;
                    }

                    var target = trigger.bounds.center + new Vector3(
                        x * trigger.bounds.extents.x * 0.6f,
                        y * trigger.bounds.extents.y * 0.6f,
                        0f);

                    var direction = target - viewpoint.position;
                    total++;

                    if (!Physics.Raycast(viewpoint.position, direction, out var hit,
                            direction.magnitude + 0.5f))
                    {
                        report.AppendLine($"  visée ({x},{y}) : rien touché");
                        continue;
                    }

                    var reached = hit.collider.GetComponentInParent<BathCallSpot>() != null;

                    if (reached)
                    {
                        hits++;
                    }
                    else
                    {
                        report.AppendLine($"  visée ({x},{y}) : masquée par " +
                                          $"« {hit.collider.name} » à {hit.distance:0.0} m");
                    }
                }
            }

            report.AppendLine();
            report.AppendLine(hits == 0
                ? "AUCUNE VISÉE N'ATTEINT L'OBJET : l'appel est intapable."
                : $"{hits}/{total} visées atteignent l'objet d'appel.");

            // Et la durée du clip de saut, dont dépend la parabole du franchissement : si
            // les deux ne durent pas le même temps, le chien retombe pattes tendues ou
            // touche le sol avant d'avoir fini de sauter.
            var shell = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/Dog.prefab");
            var animator = shell != null ? shell.GetComponent<Animator>() : null;
            var clips = animator != null && animator.runtimeAnimatorController != null
                ? animator.runtimeAnimatorController.animationClips
                : new AnimationClip[0];

            report.AppendLine();

            var jump = clips.FirstOrDefault(c => c != null && c.name.Contains("Jump"));

            report.AppendLine(jump == null
                ? "PAS DE CLIP DE SAUT dans le contrôleur : le franchissement restera en course."
                : $"Clip de saut « {jump.name} », {jump.length:0.00} s. " +
                  $"À 3,6 m/s le chien couvre {jump.length * 3.6f:0.0} m en l'air.");

            Debug.Log(report.ToString());
        }
    }
}
