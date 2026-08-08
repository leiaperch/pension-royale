using System.Text;
using PensionRoyale.Menu;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Ce que chaque point de vue du jardin cadre vraiment.
    ///
    /// On tire une grille de rayons dans le tronc de vue et on regarde s'ils touchent
    /// quelque chose. Un rayon qui ne touche rien est un morceau de vide à l'écran, et
    /// c'est exactement ce qu'on cherche : depuis que le jardin se parcourt en trois
    /// vues, les vues de bout regardent vers l'extérieur de la clôture.
    /// </summary>
    public static class GardenFraming
    {
        public static string Execute()
        {
            var tour = Object.FindFirstObjectByType<RoomTour>(FindObjectsInactive.Include);
            var rig = Object.FindFirstObjectByType<CameraRig>(FindObjectsInactive.Include);

            if (tour == null || rig == null)
            {
                return "RoomTour ou CameraRig absent";
            }

            Physics.SyncTransforms();

            var camera = rig.GetComponent<Camera>();
            var report = new StringBuilder();
            var start = tour.Index;

            for (var i = 0; i < tour.Count; i++)
            {
                tour.Show(i);
                var viewpoint = tour.Current;

                if (!viewpoint.name.StartsWith("Jardin"))
                {
                    continue;
                }

                rig.transform.SetPositionAndRotation(viewpoint.position, viewpoint.rotation);
                report.Append($"\n{viewpoint.name,-14} ");
                report.Append(Sweep(camera));
            }

            tour.Show(start);
            return report.ToString();
        }

        /// <summary>
        /// Grille de 9 × 9 rayons dans le cadre, en 16/9. On compte les trous, et on note
        /// où ils sont : du vide en haut est un ciel qui déborde, du vide sur un bord est
        /// un décor qui s'arrête trop tôt.
        /// </summary>
        private static string Sweep(Camera camera)
        {
            var holes = 0;
            var total = 0;
            var haut = 0;
            var gauche = 0;
            var droite = 0;

            for (var x = 0; x < 9; x++)
            {
                for (var y = 0; y < 9; y++)
                {
                    var u = (x + 0.5f) / 9f;
                    var v = (y + 0.5f) / 9f;
                    total++;

                    var ray = camera.ViewportPointToRay(new Vector3(u, v, 0f));

                    if (Physics.Raycast(ray, 60f))
                    {
                        continue;
                    }

                    holes++;

                    if (v > 0.66f) haut++;
                    if (u < 0.2f) gauche++;
                    if (u > 0.8f) droite++;
                }
            }

            return $"trous {holes}/{total}  (haut {haut}, gauche {gauche}, droite {droite})";
        }
    }
}
