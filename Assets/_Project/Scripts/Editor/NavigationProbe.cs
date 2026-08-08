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
        private const float RunSpeed = 3.2f;
        private const float TurnSpeed = 240f;
        private const float Acceleration = 4f;
        private const float ArriveDistance = 0.45f;

        /// <summary>Portée du museau, mesurée sur le clip du repas. Voir MuzzleProbe.</summary>
        private const float MuzzleReach = 0.76f;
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
                    report.AppendLine("  ligne droite   : " +
                        Run(body.transform, course.from, course.to, obstacles, steered: false));
                    report.AppendLine("  avec évitement : " +
                        Run(body.transform, course.from, course.to, obstacles, steered: true));
                }

                // Le trajet dont l'utilisatrice se plaint : le chien appelé à sa gamelle.
                // L'ancrage est au milieu de la chambre, la gamelle bleue contre le mur.
                // On l'essaie sous quatre caps de départ, parce que c'est au démarrage que
                // se joue le « il n'y va pas direct ».
                report.AppendLine();
                report.AppendLine("=== Ancrage → gamelle, selon le cap de départ ===");

                var anchor = new Vector3(-7.4f, 0f, 2.1f);
                var bowl = new Vector3(-9f, 0f, 1.9f);

                foreach (var facing in new[] { 0f, 90f, 180f, -90f })
                {
                    report.AppendLine($"  départ à {facing,4:0}° : " +
                        Run(body.transform, anchor, bowl, obstacles, steered: true,
                            facing: facing, stop: MuzzleReach));
                }

                // Et là où le museau se pose vraiment, quel que soit le côté d'où il vient.
                report.AppendLine();
                report.AppendLine("=== Le museau tombe-t-il sur la gamelle ? ===");

                foreach (var from in new[]
                         {
                             (nom: "du sud", point: new Vector3(-9f, 0f, 0.6f)),
                             (nom: "du nord", point: new Vector3(-9f, 0f, 3.2f)),
                             (nom: "de l'est", point: new Vector3(-7.6f, 0f, 1.9f)),
                             (nom: "en biais", point: new Vector3(-7.9f, 0f, 3.1f))
                         })
                {
                    Run(body.transform, from.point, bowl, obstacles, steered: true,
                        facing: 180f, stop: MuzzleReach);

                    var muzzle = body.transform.position + body.transform.forward * MuzzleReach;
                    var offset = new Vector3(muzzle.x - bowl.x, 0f, muzzle.z - bowl.z);

                    report.AppendLine($"  arrivé {from.nom,-10} : museau à " +
                                      $"{offset.magnitude * 100f:0} cm de la gamelle");
                }

                report.AppendLine();
                report.AppendLine(Wander(body.transform, "Chambre d'accueil",
                    new Vector3(-7.4f, 0f, 2.1f), 2f, WalkSpeed, obstacles));

                // Le jardin est le cas dur : le seul endroit où le chien galope, à 3,2 m/s
                // au lieu de 1,3, et le seul qui porte un parcours d'agility semé de
                // poteaux. Le rayon de braquage y triple.
                var gardenAnchor = GameObject.Find("Ancrage jardin");

                if (gardenAnchor != null)
                {
                    report.AppendLine();
                    report.AppendLine(Wander(body.transform, "Jardin",
                        gardenAnchor.transform.position, 4.5f, RunSpeed, obstacles));
                }
                else
                {
                    report.AppendLine();
                    report.AppendLine("Pas d'« Ancrage jardin » : promenade extérieure non contrôlée.");
                }
            }
            finally
            {
                Object.DestroyImmediate(body);
            }

            Debug.Log(report.ToString());
        }

        /// <summary>
        /// Une promenade entière, telle que <see cref="DogWander"/> la mène : des points
        /// tirés dans le territoire, écartés quand ils ne sont pas atteignables, et
        /// parcourus l'un après l'autre.
        ///
        /// C'est le contrôle qui compte vraiment. Un trajet choisi à la main prouve qu'un
        /// meuble se contourne ; celui-ci prouve qu'une soirée entière dans une chambre
        /// meublée se passe sans traverser quoi que ce soit.
        /// </summary>
        private static string Wander(Transform body, string place, Vector3 home, float radius,
            float speed, List<(Bounds bounds, string name)> obstacles)
        {
            // Tirage reproductible : un contrôle qui change de verdict d'une fois sur
            // l'autre ne sert qu'à discuter.
            Random.InitState(20260808);

            const int Trips = 40;

            var position = home;
            var abandoned = 0;
            var redrawn = 0;
            var worst = 0f;
            var culprit = "-";

            for (var trip = 0; trip < Trips; trip++)
            {
                body.position = position;

                var destination = home;

                for (var attempt = 0; attempt < 4; attempt++)
                {
                    var direction = Random.insideUnitCircle.normalized;
                    var distance = Mathf.Sqrt(Random.value) * radius;
                    destination = home + new Vector3(direction.x, 0f, direction.y) * distance;

                    if (DogNavigation.PathIsClear(body, position, destination))
                    {
                        break;
                    }

                    redrawn++;
                }

                var trial = Run(body, position, destination, obstacles, steered: true, speed);

                if (!trial.Arrived)
                {
                    abandoned++;
                }

                if (trial.Penetration > worst)
                {
                    worst = trial.Penetration;
                    culprit = trial.Culprit;
                }

                position = body.position;
            }

            var verdict = worst > 0.001f
                ? $"PIRE ENFONCEMENT {worst:0.00} m dans « {culprit} »"
                : "aucune traversée";

            return $"=== Promenade {place}, {Trips} trajets, rayon {radius} m, " +
                   $"{speed} m/s ===\r\n" +
                   $"  {verdict}, {abandoned} abandon(s) sur temps mort, " +
                   $"{redrawn} tirage(s) rejeté(s)";
        }

        /// <summary>Ce qu'un trajet rejoué apprend.</summary>
        private readonly struct Trial
        {
            public Trial(bool arrived, float seconds, float penetration, string culprit,
                float detour)
            {
                Arrived = arrived;
                Seconds = seconds;
                Penetration = penetration;
                Culprit = culprit;
                Detour = detour;
            }

            public bool Arrived { get; }
            public float Seconds { get; }
            public float Penetration { get; }
            public string Culprit { get; }

            /// <summary>Chemin parcouru rapporté à la distance à vol d'oiseau. 1 = tout droit.</summary>
            public float Detour { get; }

            public override string ToString()
            {
                var verdict = Penetration > 0.001f
                    ? $"TRAVERSE — {Penetration:0.00} m dans « {Culprit} »"
                    : "propre";

                return Arrived
                    ? $"arrivé en {Seconds:0.0} s, chemin ×{Detour:0.00}, {verdict}"
                    : $"PAS ARRIVÉ en {Seconds:0.0} s, {verdict}";
            }
        }

        /// <summary>
        /// Rejoue un trajet et rend son verdict : arrivée, durée, et pire enfoncement dans
        /// un obstacle.
        /// </summary>
        private static Trial Run(Transform body, Vector3 from, Vector3 to,
            List<(Bounds bounds, string name)> obstacles, bool steered, float cruise = WalkSpeed,
            float facing = 0f, float stop = ArriveDistance)
        {
            body.position = from;
            body.localScale = Vector3.one;

            var direction = to - from;
            direction.y = 0f;

            // Le cap de départ compte, et c'est un piège dans lequel cette sonde est
            // tombée : partir déjà face à sa cible cache tout ce qui se passe au démarrage.
            // Un chien appelé à sa gamelle a une chance sur deux d'être de dos.
            body.rotation = Quaternion.LookRotation(
                Quaternion.Euler(0f, facing, 0f) * direction);

            var speed = 0f;
            var time = 0f;
            var worstPenetration = 0f;
            var worstName = "-";
            var worstTime = 0f;
            var arrived = false;

            // Le chemin réellement parcouru, à comparer à la distance à vol d'oiseau.
            // C'est ce rapport qui dit si le chien va « direct » à sa gamelle.
            var walked = 0f;
            var direct = Vector3.Distance(from, to);

            while (time < MaxSeconds)
            {
                time += Dt;

                var toTarget = to - body.position;
                toTarget.y = 0f;
                var remaining = toTarget.magnitude;

                if (remaining <= stop)
                {
                    arrived = true;
                    break;
                }

                var wanted = toTarget / remaining;
                var clearance = remaining;
                var straightToTarget = true;

                if (steered)
                {
                    wanted = DogNavigation.Steer(body, wanted, remaining, out clearance,
                        out var deviated);
                    straightToTarget = !deviated;
                }

                if (wanted.sqrMagnitude > 0.0001f)
                {
                    body.rotation = Quaternion.RotateTowards(body.rotation,
                        Quaternion.LookRotation(wanted), TurnSpeed * Dt);
                }

                var alignment = Mathf.Clamp01(Vector3.Dot(body.forward, wanted));
                speed = Mathf.MoveTowards(speed, cruise * Mathf.Max(0.35f, alignment),
                    Acceleration * Dt);

                var step = steered
                    ? DogNavigation.Advance(clearance, speed * Dt)
                    : speed * Dt;

                var before = body.position;

                body.position = straightToTarget
                    ? Vector3.MoveTowards(body.position, to, step)
                    : body.position + body.forward * step;

                walked += Vector3.Distance(before, body.position);

                var culprit = worstName;
                var penetration = Penetration(body.position, obstacles, ref culprit);

                if (penetration > worstPenetration)
                {
                    worstPenetration = penetration;
                    worstName = culprit;
                    worstTime = time;
                }
            }

            // Rapporté à ce qu'il y avait à parcourir, et non à la distance entre les deux
            // points : le trajet s'arrête à 45 cm de la cible, ce qui suffit à faire
            // passer une ligne droite pour un raccourci.
            var owed = Mathf.Max(0.01f, direct - stop);

            return new Trial(arrived, time, worstPenetration, worstName, walked / owed);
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
