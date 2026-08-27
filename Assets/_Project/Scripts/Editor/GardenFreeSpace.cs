using System.Text;
using PensionRoyale.Interactions;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Où reste-t-il de la place pour promener un chien dans le jardin ?
    ///
    /// La promenade tire une destination au hasard dans un disque de 4,5 m autour d'un
    /// ancrage posé une fois pour toutes. Le jardin s'étant garni — semis, décor placé à
    /// la main, agrès redisposés — ce disque contient maintenant la pataugeoire, la rampe
    /// et un banc : 87 tirages sur 40 trajets sont rejetés faute de destination libre, et
    /// le chien passe son temps à chercher au lieu de marcher. C'est ça, « il va n'importe
    /// où ».
    ///
    /// La sonde ne compte pas les objets : elle balaie le sol et cherche le plus grand
    /// disque **réellement libre**, corps du chien compris. C'est là qu'il faut poser
    /// l'ancrage, et c'est son rayon qui doit devenir celui de la promenade.
    /// </summary>
    public static class GardenFreeSpace
    {
        /// <summary>Pas du balayage. 25 cm : le chien fait 84 cm de large.</summary>
        private const float Step = 0.25f;

        /// <summary>Demi-largeur du chien, la même que celle de l'évitement.</summary>
        private const float DogRadius = 0.42f;

        public static void Execute()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Pension.unity");
            Physics.SyncTransforms();

            // L'emprise de la pelouse, entre les clôtures et devant la maison.
            const float minX = -13.5f;
            const float maxX = 13.5f;
            const float minZ = -12.3f;
            const float maxZ = -3.6f;

            var columns = Mathf.RoundToInt((maxX - minX) / Step) + 1;
            var rows = Mathf.RoundToInt((maxZ - minZ) / Step) + 1;
            var free = new bool[columns, rows];
            var freeCount = 0;

            for (var i = 0; i < columns; i++)
            {
                for (var j = 0; j < rows; j++)
                {
                    var point = new Vector3(minX + i * Step, 0f, minZ + j * Step);

                    // À mi-hauteur du chien, et du rayon de son corps : un point est libre
                    // si le chien y tient, pas si son pivot y tient.
                    var blocked = false;

                    foreach (var hit in Physics.OverlapSphere(
                                 point + Vector3.up * 0.5f, DogRadius))
                    {
                        if (hit.isTrigger || hit.bounds.size.y < DogNavigation.MinObstacleHeight)
                        {
                            continue;
                        }

                        blocked = true;
                        break;
                    }

                    free[i, j] = !blocked;

                    if (!blocked)
                    {
                        freeCount++;
                    }
                }
            }

            // Le plus grand disque libre : pour chaque case libre, la distance à la case
            // occupée la plus proche. C'est cette distance qui dit combien de place a
            // vraiment un chien, là où un comptage d'objets ne dit rien.
            var bestRadius = 0f;
            var bestPoint = Vector3.zero;

            for (var i = 0; i < columns; i++)
            {
                for (var j = 0; j < rows; j++)
                {
                    if (!free[i, j])
                    {
                        continue;
                    }

                    var nearest = float.MaxValue;

                    for (var a = 0; a < columns; a++)
                    {
                        for (var b = 0; b < rows; b++)
                        {
                            if (free[a, b])
                            {
                                continue;
                            }

                            var d = Mathf.Sqrt((a - i) * (a - i) + (b - j) * (b - j)) * Step;

                            if (d < nearest)
                            {
                                nearest = d;
                            }
                        }
                    }

                    // Les bords du balayage comptent comme des murs : un disque qui déborde
                    // du jardin n'est pas un disque libre.
                    nearest = Mathf.Min(nearest,
                        Mathf.Min(i, columns - 1 - i) * Step,
                        Mathf.Min(j, rows - 1 - j) * Step);

                    if (nearest > bestRadius)
                    {
                        bestRadius = nearest;
                        bestPoint = new Vector3(minX + i * Step, 0f, minZ + j * Step);
                    }
                }
            }

            var report = new StringBuilder();
            var cells = columns * rows;

            report.AppendLine($"Pelouse balayée : {columns}×{rows} = {cells} points, " +
                              $"pas de {Step} m, corps du chien de {DogRadius * 2f:0.00} m.");
            report.AppendLine($"  libres : {freeCount} ({freeCount * 100f / cells:0} %), " +
                              $"soit {freeCount * Step * Step:0} m² praticables.");
            report.AppendLine();
            report.AppendLine($"Plus grand disque libre : rayon {bestRadius:0.00} m " +
                              $"centré en ({bestPoint.x:0.00}, {bestPoint.z:0.00}).");

            var anchor = GameObject.Find("Ancrage jardin");

            if (anchor != null)
            {
                var here = anchor.transform.position;
                var span = Radius(free, columns, rows, minX, minZ, here);

                report.AppendLine($"Ancrage actuel en ({here.x:0.00}, {here.z:0.00}) : " +
                                  $"rayon libre {span:0.00} m, contre 4,50 m demandés par " +
                                  $"la promenade.");
            }

            // Et le dégagement à quelques places candidates, pour replacer un agrès sans
            // le poser à l'estime. Le lanceur de balles est aujourd'hui inatteignable :
            // la table de jardin a été déplacée à soixante-sept centimètres de lui.
            report.AppendLine();
            report.AppendLine("Dégagement aux places candidates :");

            var candidates = new[]
            {
                new Vector3(-11.8f, 0f, -5.6f),   // le lanceur, aujourd'hui
                new Vector3(-12.6f, 0f, -8.2f),
                new Vector3(-9.5f, 0f, -5.2f),
                new Vector3(11.8f, 0f, -4.6f),
                new Vector3(12.6f, 0f, -10.4f),
                new Vector3(-4.2f, 0f, -6.0f),
                new Vector3(4.6f, 0f, -8.6f),
                new Vector3(8.4f, 0f, -11.4f)
            };

            foreach (var candidate in candidates)
            {
                report.AppendLine($"  ({candidate.x,6:0.0} ; {candidate.z,6:0.0})  " +
                                  $"rayon libre {Radius(free, columns, rows, minX, minZ, candidate):0.00} m");
            }

            Debug.Log(report.ToString());
        }

        /// <summary>Rayon libre autour d'un point donné, mesuré sur la même grille.</summary>
        private static float Radius(bool[,] free, int columns, int rows,
            float minX, float minZ, Vector3 point)
        {
            var i = Mathf.Clamp(Mathf.RoundToInt((point.x - minX) / Step), 0, columns - 1);
            var j = Mathf.Clamp(Mathf.RoundToInt((point.z - minZ) / Step), 0, rows - 1);

            if (!free[i, j])
            {
                return 0f;
            }

            var nearest = float.MaxValue;

            for (var a = 0; a < columns; a++)
            {
                for (var b = 0; b < rows; b++)
                {
                    if (!free[a, b])
                    {
                        nearest = Mathf.Min(nearest,
                            Mathf.Sqrt((a - i) * (a - i) + (b - j) * (b - j)) * Step);
                    }
                }
            }

            return Mathf.Min(nearest, Mathf.Min(i, columns - 1 - i) * Step,
                Mathf.Min(j, rows - 1 - j) * Step);
        }
    }
}
