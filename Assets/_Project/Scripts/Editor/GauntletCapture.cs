using System;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Prend toujours les mêmes vues de la pension, au même endroit et dans le même ordre.
    ///
    /// C'est la moitié mesurable de la boucle de comparaison : sans cadrages fixes, deux
    /// itérations ne sont pas comparables et on corrige au jugé. Une passe écrit un
    /// dossier horodaté, ce qui permet de poser deux passes côte à côte et de voir ce qui
    /// a bougé.
    ///
    /// Les vues couvrent les six endroits où la joueuse passe son temps. Une vue qui
    /// n'existe pas dans la scène produit quand même son image, noire : mieux vaut un
    /// trou visible qu'une image manquante qu'on oublie de regarder.
    /// </summary>
    public static class GauntletCapture
    {
        private const int Width = 1600;
        private const int Height = 900;

        private struct View
        {
            public string Name;
            public Vector3 Position;
            public Vector3 Target;
            public float FieldOfView;
        }

        /// <summary>
        /// Les cadrages de référence. Ils sont écrits en dur **volontairement** : dès
        /// qu'ils suivraient la caméra de jeu ou la sélection, deux passes ne cadreraient
        /// plus la même chose et la comparaison ne vaudrait plus rien.
        /// </summary>
        private static readonly View[] Views =
        {
            new View { Name = "01_ensemble",   Position = new Vector3(0f, 19f, -16f),
                       Target = new Vector3(0f, 0f, -5f),      FieldOfView = 45f },

            // Centre de la première chambre, pas milieu du bâtiment : à x = -5 le cadrage
            // tombait pile sur une cloison et montrait deux demi-chambres.
            new View { Name = "02_box",        Position = new Vector3(-7.5f, 4.6f, -4.6f),
                       Target = new Vector3(-7.5f, 0.4f, 2.2f), FieldOfView = 42f },

            new View { Name = "03_accueil",    Position = new Vector3(-12.1f, 4.3f, -6.8f),
                       Target = new Vector3(-12.5f, 0.9f, 2.2f), FieldOfView = 38f },

            new View { Name = "04_chenil",     Position = new Vector3(0f, 12f, -1f),
                       Target = new Vector3(0f, 0f, 8f),       FieldOfView = 45f },

            new View { Name = "05_salle_bain", Position = new Vector3(12.5f, 4.3f, -3.5f),
                       Target = new Vector3(12.5f, 0.6f, 2.5f), FieldOfView = 40f },

            new View { Name = "06_jardin",     Position = new Vector3(0f, 11f, -18f),
                       Target = new Vector3(0f, 0f, -8f),      FieldOfView = 45f }
        };

        public static string Root =>
            Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Gauntlet");

        [MenuItem("Pension Royale/Gauntlet - prendre les vues")]
        public static string Run()
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture);
            var folder = Path.Combine(Root, stamp);
            Directory.CreateDirectory(folder);

            foreach (var view in Views)
            {
                Capture(view, Path.Combine(folder, view.Name + ".png"));
            }

            Debug.Log($"[Gauntlet] {Views.Length} vues écrites dans {folder}");
            return folder;
        }

        private static void Capture(View view, string path)
        {
            var holder = new GameObject("GauntletCam");

            try
            {
                var camera = holder.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.42f, 0.73f, 0.87f);
                camera.fieldOfView = view.FieldOfView;
                camera.transform.position = view.Position;
                camera.transform.LookAt(view.Target);

                var render = new RenderTexture(Width, Height, 24);
                camera.targetTexture = render;
                camera.Render();

                RenderTexture.active = render;
                var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
                image.Apply();

                camera.targetTexture = null;
                RenderTexture.active = null;

                File.WriteAllBytes(path, image.EncodeToPNG());

                UnityEngine.Object.DestroyImmediate(image);
                UnityEngine.Object.DestroyImmediate(render);
            }
            finally
            {
                // Même si le rendu échoue, la caméra jetable ne doit pas rester dans la
                // scène : elle deviendrait la caméra principale au prochain démarrage.
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        /// <summary>
        /// Capture l'écran de jeu complet, interface comprise.
        ///
        /// Nécessite le mode Play : l'interface est en surimpression écran, et une caméra
        /// qui rend dans une texture ne la voit pas. C'est pourtant là que se joue la
        /// ressemblance avec la référence, donc cette vue-là ne peut pas être sautée.
        /// </summary>
        [MenuItem("Pension Royale/Gauntlet - capturer l'interface")]
        public static void CaptureInterface()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[Gauntlet] Lance le mode Play d'abord : l'interface " +
                                 "en surimpression n'apparaît pas hors exécution.");
                return;
            }

            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture);
            var folder = Path.Combine(Root, stamp);
            Directory.CreateDirectory(folder);

            var path = Path.Combine(folder, "07_interface.png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"[Gauntlet] Interface capturée : {path}");
        }
    }
}
