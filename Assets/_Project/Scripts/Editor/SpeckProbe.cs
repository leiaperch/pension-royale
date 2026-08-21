using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// D'où viennent les points blancs semés sur le sol ?
    ///
    /// Ils sont sur la pelouse **et** sur le carrelage de l'accueil, ce qui élimine déjà
    /// le décor : c'est le rendu. Restent trop d'hypothèses pour les départager à l'œil —
    /// jointures des dalles, ombres, précision de profondeur, effets de l'URP.
    ///
    /// Alors on compte. La sonde rend le même cadre plusieurs fois, en changeant **une**
    /// chose à la fois, et compte les pixels isolés très clairs. Celle qui les fait
    /// disparaître est la coupable, et aucune autre lecture n'est nécessaire.
    ///
    /// Le test décisif est le fond magenta : si les points deviennent magenta, ce sont des
    /// trous par lesquels on voit la couleur d'effacement de la caméra, c'est-à-dire des
    /// jointures ouvertes. S'ils restent blancs, c'est de l'éclairage.
    /// </summary>
    public static class SpeckProbe
    {
        private const string OutputDir = "Captures";
        private const int Width = 1280;
        private const int Height = 720;

        [MenuItem("Pension Royale/Compter les points blancs")]
        public static void Execute()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Pension.unity");
            Directory.CreateDirectory(OutputDir);

            var camera = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)
                .FirstOrDefault(c => c.CompareTag("MainCamera"));

            var viewpoint = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .FirstOrDefault(t => t.name == "Jardin ouest");

            if (camera == null || viewpoint == null)
            {
                Debug.LogError("[Points] Caméra ou point de vue introuvable.");
                return;
            }

            camera.transform.SetPositionAndRotation(viewpoint.position, viewpoint.rotation);

            var sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None)
                .FirstOrDefault(l => l.type == LightType.Directional);

            var terrain = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .FirstOrDefault(t => t.name == "Terrain");

            var report = new StringBuilder();
            report.AppendLine("Pixels clairs isolés dans le cadre « Jardin ouest ».");
            report.AppendLine();

            var baseline = Shoot(camera, "points_temoin");
            report.AppendLine($"  témoin                        {baseline}");

            // Le fond magenta : les points le deviennent-ils ?
            var previousColor = camera.backgroundColor;
            camera.backgroundColor = new Color(1f, 0f, 1f);
            var magenta = Shoot(camera, "points_fond_magenta", magentaInstead: true);
            report.AppendLine($"  fond magenta, points magenta  {magenta}   " +
                              "(> 0 : ce sont des trous, on voit le fond au travers)");
            camera.backgroundColor = previousColor;

            // Les ombres.
            if (sun != null)
            {
                var shadows = sun.shadows;
                sun.shadows = LightShadows.None;
                report.AppendLine($"  sans ombres                   {Shoot(camera, "points_sans_ombres")}");
                sun.shadows = shadows;
            }

            // Le terrain, qui est un Plane de 120 m sous toute la scène.
            if (terrain != null)
            {
                var renderer = terrain.GetComponent<Renderer>();

                if (renderer != null)
                {
                    renderer.enabled = false;
                    report.AppendLine($"  sans le terrain               {Shoot(camera, "points_sans_terrain")}");
                    renderer.enabled = true;
                }
            }

            // Les LODGroup. L'URP fait ses transitions de niveau de détail en **tramant**
            // l'image : pendant le fondu, un pixel sur deux est simplement percé. Un
            // LODGroup coincé à mi-transition donne donc exactement ça — une semis de
            // trous par lesquels on voit le fond, sur la géométrie et nulle part ailleurs.
            var lods = Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None);

            if (lods.Length > 0)
            {
                foreach (var lod in lods)
                {
                    lod.enabled = false;
                }

                report.AppendLine($"  sans les {lods.Length,4} LODGroup       " +
                                  $"{Shoot(camera, "points_sans_lod")}");

                foreach (var lod in lods)
                {
                    lod.enabled = true;
                }
            }
            else
            {
                report.AppendLine("  aucun LODGroup dans la scène");
            }

            // Et le double de résolution : un artefact de rendu reste gros comme un pixel,
            // une vraie géométrie double de taille avec l'image.
            report.AppendLine($"  en 2560×1440                  {Shoot(camera, "points_haute_def", scale: 2)}");

            Debug.Log(report.ToString());
        }

        /// <summary>
        /// Rend le cadre et compte les pixels isolés très clairs — clairs et entourés de
        /// nettement plus sombre. Un pixel clair au milieu d'une zone claire n'est pas un
        /// point parasite, c'est du décor.
        /// </summary>
        private static string Shoot(Camera camera, string name, bool magentaInstead = false,
            int scale = 1)
        {
            var width = Width * scale;
            var height = Height * scale;

            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var readback = new Texture2D(width, height, TextureFormat.RGB24, false);

            try
            {
                camera.targetTexture = texture;
                camera.Render();

                var previous = RenderTexture.active;
                RenderTexture.active = texture;
                readback.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                readback.Apply();
                RenderTexture.active = previous;

                File.WriteAllBytes(Path.Combine(OutputDir, name + ".png"), readback.EncodeToPNG());

                var pixels = readback.GetPixels();
                var count = 0;
                var samples = new List<string>();

                for (var y = 1; y < height - 1; y++)
                {
                    for (var x = 1; x < width - 1; x++)
                    {
                        var here = pixels[y * width + x];

                        // Le seuil est **relatif** au voisinage, et non absolu. À 0,88 de
                        // luminance en dur, la sonde renvoyait zéro sur une image où les
                        // points se voient à l'œil : ils sont clairs par rapport au sol,
                        // pas clairs dans l'absolu.
                        var suspect = magentaInstead
                            ? here.r > 0.7f && here.b > 0.7f && here.g < 0.35f
                            : Luminance(here) > 0.55f;

                        if (!suspect)
                        {
                            continue;
                        }

                        // Isolé : les quatre voisins sont nettement plus sombres. Sans ça
                        // on compterait aussi le ciel et les surfaces blanches.
                        var neighbours = new[]
                        {
                            pixels[y * width + x - 1], pixels[y * width + x + 1],
                            pixels[(y - 1) * width + x], pixels[(y + 1) * width + x]
                        };

                        if (neighbours.Any(n => Luminance(n) > Luminance(here) - 0.10f))
                        {
                            continue;
                        }

                        count++;

                        if (samples.Count < 6)
                        {
                            // La couleur exacte du point, et celle du sol juste à côté.
                            // « Blanc » est une impression ; savoir si le point vaut la
                            // couleur d'effacement de la caméra, du blanc pur, ou un vert
                            // simplement plus clair, désigne trois causes différentes.
                            var near = pixels[y * width + x - 2];

                            samples.Add($"({x},{y}) {here.r:0.00}/{here.g:0.00}/{here.b:0.00}" +
                                        $" sur {near.r:0.00}/{near.g:0.00}/{near.b:0.00}");
                        }
                    }
                }

                return $"{count,6}   {(samples.Count > 0 ? string.Join(" ", samples) : "")}";
            }
            finally
            {
                camera.targetTexture = null;
                Object.DestroyImmediate(readback);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        private static float Luminance(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
    }
}
