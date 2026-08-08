using System.Collections.Generic;
using System.Linq;
using System.Text;
using PensionRoyale.Interactions;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Le chien traverse-t-il encore les meubles ?
    ///
    /// La question ne se règle pas en mode Play : celui-ci coupe le pont d'outillage, et
    /// une sonde en coroutine n'y survit pas. On rejoue donc l'intégration de
    /// <see cref="DogAgent"/> à la main, à pas fixe, et on regarde où passe la
    /// trajectoire.
    ///
    /// Le verdict n'emprunte rien au code testé : l'évitement travaille au rayon, le
    /// contrôle travaille sur les boîtes englobantes des rendus. Un test qui réutilise la
    /// fonction qu'il vérifie ne vérifie rien.
    /// </summary>
    public static class NavigationProbe
    {
        private const float Dt = 1f / 60f;
        private const float WalkSpeed = 1.3f;
        private const float TurnSpeed = 240f;
        private const float Acceleration = 4f;
        private const float ArriveDistance = 0.45f;
        private const float ApproachDistance = 1f;
        private const float MaxSeconds = 12f;

        /// <summary>Demi-largeur du chien, pour juger d'un passage au ras.</summary>
        private const float DogHalfWidth = 0.3f;

        public static void Execute()
        {
            Physics.SyncTransforms();

            var report = new StringBuilder();
            var obstacles = CollectObstacles();

            report.AppendLine($"Obstacles retenus (hauteur ≥ {DogNavigation.MinObstacleHeight} m) : " +
                              $"{obstacles.Count}");

            var body = new GameObject("Sonde de navigation");

            try
            {
                // Trois trajets choisis pour que la ligne droite soit fautive : chacun
                // passe à travers quelque chose. Coordonnées relevées dans la chambre
                // d'accueil, ancrage à (-7,40 ; 2,10).
                // Quatre trajets dont la ligne droite est fautive, et dont le départ comme
                // l'arrivée sont en terrain libre. C'est ce dernier point qui manquait au
                // premier jet de cette sonde : viser un point posé dans la niche fait
                // échouer n'importe quel évitement, et ne prouve rien.
                var courses = new[]
                {
                    (nom: "Contourner la niche", from: new Vector3(-8f, 0f, 4.5f),
                        to: new Vector3(-9.7f, 0f, 2f), reachable: true),
                    (nom: "Contourner la lampe", from: new Vector3(-7f, 0f, 0.8f),
                        to: new Vector3(-5.2f, 0f, 0.8f), reachable: true),
                    (nom: "Contourner le pot de fleurs", from: new Vector3(-9.5f, 0f, 1.6f),
                        to: new Vector3(-9.5f, 0f, 0.2f), reachable: true),

                    // Celui-là ne doit surtout pas aboutir : il n'y a pas de porte entre
                    // deux chambres. Un chien qui « arrive » est un chien qui a traversé.
                    (nom: "Chambre voisine, sans porte", from: new Vector3(-7.4f, 0f, 2.1f),
                        to: new Vector3(-2.4f, 0f, 2.1f), reachable: false)
                };

                foreach (var course in courses)
                {
                    report.AppendLine();
                    report.AppendLine($"=== {course.nom} " +
                                      $"(attendu : {(course.reachable ? "arrive" : "n'arrive pas")}) ===");
                    report.AppendLine(Run(body.transform, course.from, course.to, obstacles,
                        steered: false));
                    report.AppendLine(Run(body.transform, course.from, course.to, obstacles,
                        steered: true));
                }
            }
            finally
            {
                Object.DestroyImmediate(body);
            }

            Debug.Log(report.ToString());
        }

        /// <summary>
        /// Rejoue un trajet et rend son verdict : arrivée, durée, et pire enfoncement dans
        /// un obstacle.
        /// </summary>
        private static string Run(Transform body, Vector3 from, Vector3 to,
            List<(Bounds bounds, string name)> obstacles, bool steered)
        {
            body.position = from;
            body.localScale = Vector3.one;

            var direction = to - from;
            direction.y = 0f;
            body.rotation = Quaternion.LookRotation(direction);

            var speed = 0f;
            var time = 0f;
            var worstPenetration = 0f;
            var worstName = "-";
            var worstTime = 0f;
            var arrived = false;

            while (time < MaxSeconds)
            {
                time += Dt;

                var toTarget = to - body.position;
                toTarget.y = 0f;
                var remaining = toTarget.magnitude;

                if (remaining <= ArriveDistance)
                {
                    arrived = true;
                    break;
                }

                var wanted = toTarget / remaining;
                var clearance = remaining;
                var straightToTarget = !steered;

                if (steered)
                {
                    if (remaining < ApproachDistance)
                    {
                        clearance = DogNavigation.ClearanceAhead(body, wanted, remaining);
                        straightToTarget = clearance >= remaining;
                    }

                    if (!straightToTarget)
                    {
                        wanted = DogNavigation.Steer(body, wanted, remaining, out clearance);
                    }
                }

                if (wanted.sqrMagnitude > 0.0001f)
                {
                    body.rotation = Quaternion.RotateTowards(body.rotation,
                        Quaternion.LookRotation(wanted), TurnSpeed * Dt);
                }

                var alignment = Mathf.Clamp01(Vector3.Dot(body.forward, wanted));
                speed = Mathf.MoveTowards(speed, WalkSpeed * Mathf.Max(0.35f, alignment),
                    Acceleration * Dt);

                var step = steered
                    ? DogNavigation.Advance(clearance, speed * Dt)
                    : speed * Dt;

                body.position = straightToTarget
                    ? Vector3.MoveTowards(body.position, to, step)
                    : body.position + body.forward * step;

                var culprit = worstName;
                var penetration = Penetration(body.position, obstacles, ref culprit);

                if (penetration > worstPenetration)
                {
                    worstPenetration = penetration;
                    worstName = culprit;
                    worstTime = time;
                }
            }

            var verdict = worstPenetration > 0.001f
                ? $"TRAVERSE — {worstPenetration:0.00} m dans « {worstName} » à {worstTime:0.0} s"
                : "propre";

            var issue = arrived ? $"arrivé en {time:0.0} s" : $"PAS ARRIVÉ en {MaxSeconds} s";

            return $"  {(steered ? "avec évitement " : "ligne droite   ")} : {issue}, {verdict}";
        }

        /// <summary>
        /// De combien le chien mord-il dans un obstacle, au pire ? Test sur les boîtes
        /// englobantes en plan, indépendant du sondage par rayons.
        /// </summary>
        private static float Penetration(Vector3 position,
            List<(Bounds bounds, string name)> obstacles, ref string culprit)
        {
            var worst = 0f;

            foreach (var obstacle in obstacles)
            {
                var bounds = obstacle.bounds;

                // Distance signée au bord de la boîte, en plan. Négative dedans.
                var dx = Mathf.Max(bounds.min.x - position.x, position.x - bounds.max.x);
                var dz = Mathf.Max(bounds.min.z - position.z, position.z - bounds.max.z);
                var outside = Mathf.Max(dx, dz);

                if (outside < 0f && -outside > worst)
                {
                    worst = -outside;
                    culprit = obstacle.name;
                }
            }

            return worst;
        }

        /// <summary>Tout ce qui, dans la scène, est assez haut pour barrer la route.</summary>
        private static List<(Bounds bounds, string name)> CollectObstacles()
        {
            var found = new List<(Bounds bounds, string name)>();

            foreach (var collider in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                // Le terrain est haut et couvre tout : compté comme obstacle, il déclarerait
                // le chien enfoncé où qu'il aille. Les grandes dalles de sol, de même.
                if (collider.isTrigger || collider is TerrainCollider)
                {
                    continue;
                }

                var bounds = collider.bounds;

                if (bounds.size.x * bounds.size.z > 100f)
                {
                    continue;
                }

                if (bounds.size.y < DogNavigation.MinObstacleHeight)
                {
                    continue;
                }

                // Ce qui est en l'air ne barre rien : appliques, suspensions, rideaux.
                if (bounds.min.y > 0.6f)
                {
                    continue;
                }

                found.Add((bounds, collider.name));
            }

            return found;
        }
    }
}
