using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Construit l'APK (ticket J1-21).
    ///
    /// Le jeu est pensé mobile de bout en bout — orientation verrouillée en paysage,
    /// boutons dimensionnés au pouce, fenêtres de tir calées sur la latence d'un écran
    /// tactile — et **il n'a jamais tourné sur un téléphone**. C'est le plus gros risque du
    /// projet, et le seul qu'aucune sonde ne réduira.
    ///
    /// Comme le lanceur de tests, ce constructeur **rend la main avant de travailler** :
    /// un build Android dure plusieurs minutes, bien au-delà du temps que le pilotage à
    /// distance accorde à une commande. Appelé directement, les deux s'attendent, la
    /// commande expire et le pont tombe. On diffère donc d'une image, et le rapport se lit
    /// dans un fichier quand il est prêt.
    ///
    /// L'APK est signé avec la clé de débogage de Unity. C'est volontaire : il s'installe
    /// sur un téléphone, ce qui est tout ce que ce ticket demande. Une clé de publication
    /// suppose un mot de passe, donc une décision qui appartient à l'utilisatrice et à
    /// personne d'autre — et la publication sur un store est hors périmètre du GDD.
    /// </summary>
    public static class AndroidBuilder
    {
        public static string ReportPath =>
            Path.Combine(Application.temporaryCachePath, "build_android.txt");

        /// <summary>Où l'APK atterrit. Hors du dossier Assets, qui n'a pas à l'importer.</summary>
        public static string ApkPath =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Build",
                "PensionRoyale.apk"));

        [MenuItem("Pension Royale/Construire l'APK")]
        public static string Run()
        {
            File.WriteAllText(ReportPath, "en cours");
            EditorApplication.delayCall += Launch;
            return ReportPath;
        }

        /// <summary>
        /// L'entrée en ligne de commande, qui construit **tout de suite** au lieu de
        /// différer.
        ///
        /// C'est l'inverse de <see cref="Run"/>, et les deux se justifient. Depuis
        /// l'éditeur ouvert, il faut rendre la main sous peine de faire tomber le pont ;
        /// en mode batch, différer d'une image ne mène nulle part — `-quit` ferme Unity
        /// avant que le rappel ne se déclenche, et le build n'a jamais lieu.
        ///
        /// À lancer **éditeur fermé** : Unity verrouille le dossier du projet, et deux
        /// instances ne peuvent pas l'ouvrir ensemble.
        /// </summary>
        public static void BuildNow() => Launch();

        private static void Launch()
        {
            var report = new StringBuilder();
            var started = DateTime.UtcNow;

            try
            {
                Configure(report);

                var scenes = EditorBuildSettings.scenes
                    .Where(s => s.enabled)
                    .Select(s => s.path)
                    .ToArray();

                if (scenes.Length == 0)
                {
                    Finish(report, "AUCUNE SCÈNE déclarée au build. " +
                                   "Lancer « Pension Royale > Tout reconstruire » d'abord.");
                    return;
                }

                report.AppendLine($"{scenes.Length} scènes, la première démarre le jeu :");

                foreach (var scene in scenes)
                {
                    report.AppendLine($"  {Path.GetFileNameWithoutExtension(scene)}");
                }

                Directory.CreateDirectory(Path.GetDirectoryName(ApkPath) ?? ".");

                // Le passage à Android se fait ici et pas à la main : sans lui, le build
                // sort un exécutable Windows sans rien dire de particulier.
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                {
                    report.AppendLine();
                    report.AppendLine("Passage de la plateforme active à Android " +
                                      "(la première fois, tout le projet se réimporte).");

                    EditorUserBuildSettings.SwitchActiveBuildTarget(
                        BuildTargetGroup.Android, BuildTarget.Android);
                }

                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = ApkPath,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                };

                var result = BuildPipeline.BuildPlayer(options);
                Summarise(report, result.summary, started);
            }
            catch (Exception error)
            {
                report.AppendLine();
                report.AppendLine($"EXCEPTION : {error.Message}");
                Finish(report, null);
                return;
            }

            Finish(report, null);
        }

        /// <summary>
        /// Les réglages qui ne se devinent pas, chacun avec sa raison.
        /// </summary>
        private static void Configure(StringBuilder report)
        {
            PlayerSettings.companyName = "Leia";
            PlayerSettings.productName = "Pension Royale";
            PlayerSettings.SetApplicationIdentifier(
                NamedBuildTarget.Android, "com.leia.pensionroyale");

            // Paysage verrouillé, décision du GDD §7.3 : on regarde **dans** une chambre en
            // 3D, le portrait l'écraserait.
            // L'icône, rendue avec les assets du jeu par IconShot. Posée ici et non à la
            // main dans les réglages : une icône qui ne vit que dans ProjectSettings se
            // perd au premier conflit de fusion, et personne ne s'en aperçoit avant de
            // regarder son téléphone.
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Icone.png");

            if (icon != null)
            {
                var slots = PlayerSettings.GetIconSizes(NamedBuildTarget.Android,
                    IconKind.Application).Length;

                var icons = new Texture2D[slots];

                for (var i = 0; i < slots; i++)
                {
                    icons[i] = icon;
                }

                PlayerSettings.SetIcons(NamedBuildTarget.Android, icons, IconKind.Application);
                Debug.Log($"[Android] Icône posée sur {slots} tailles.");
            }
            else
            {
                Debug.LogWarning("[Android] Icône absente : lancer IconShot d'abord.");
            }

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // IL2CPP et ARM64 : le Play Store refuse depuis longtemps le 32 bits seul, et
            // Mono n'y est de toute façon pas une option. À poser maintenant plutôt que de
            // le découvrir au moment de publier.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            // API 24, soit Android 7. En dessous, on traîne des téléphones que URP ne sert
            // pas correctement ; au-dessus, on écarte des appareils encore en usage.
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;

            // OpenGL ES 3 seul, et surtout pas Vulkan.
            //
            // Unity 6 choisit Vulkan par défaut sur Android. Sur l'appareil de test, toute
            // la passe 3D se disloquait en blocs — décor, bâtiments, chiens, dans **toutes**
            // les scènes, menu compris — pendant que l'interface, dessinée en surimpression,
            // restait parfaitement nette. Un défaut qui frappe la géométrie et épargne l'UI
            // ne vient pas d'un matériau ni d'une pièce : il vient de la couche de rendu.
            //
            // GLES3 est plus lent que Vulkan sur le papier. Pour un jeu de gestion qui
            // affiche une pièce de cinq mètres en basse densité de polygones, c'est un prix
            // qu'on ne verra jamais. Et un jeu qui s'affiche vaut mieux qu'un jeu rapide.
            //
            // À rouvrir le jour où l'on voudra Vulkan : ce sera un essai à faire appareil
            // en main, pas un réglage à deviner.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,
                new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });

            // Le tampon de profondeur au maximum de ce que l'appareil offre.
            //
            // Sans lui, Android peut retomber sur 16 bits, et c'est précisément là que les
            // murs se mettent à grouiller : deux surfaces proches n'y sont plus
            // départageables. Le plan lointain des scènes a été resserré pour la même
            // raison — les deux réglages jouent sur la même précision, et il fallait les
            // deux.
            PlayerSettings.Android.disableDepthAndStencilBuffers = false;
            PlayerSettings.use32BitDisplayBuffer = true;

            // Un APK et non un paquet Play : ce build sert à s'installer sur un téléphone,
            // pas à publier.
            EditorUserBuildSettings.buildAppBundle = false;

            report.AppendLine("Pension Royale, com.leia.pensionroyale");
            report.AppendLine("Paysage verrouillé, IL2CPP, ARM64, API 24 minimum.");
            report.AppendLine();
        }

        private static void Summarise(StringBuilder report, BuildSummary summary,
            DateTime started)
        {
            report.AppendLine();
            report.AppendLine($"Résultat : {summary.result}");
            report.AppendLine($"Durée : {(DateTime.UtcNow - started).TotalMinutes:0.0} min");

            if (summary.result != BuildResult.Succeeded)
            {
                report.AppendLine($"{summary.totalErrors} erreur(s). " +
                                  "Le détail est dans le journal de l'éditeur.");
                return;
            }

            // La taille du **fichier**, et non celle que rend le rapport de build.
            // `summary.totalSize` compte tout ce qui a été produit, intermédiaires de
            // compilation compris : il annonçait 821 Mo pour un APK de 51, soit seize fois
            // trop, et un budget mobile faussé d'autant. C'est le genre de chiffre qu'on
            // recopie sans le vérifier.
            var size = File.Exists(ApkPath)
                ? new FileInfo(ApkPath).Length / (1024f * 1024f)
                : 0f;

            report.AppendLine($"Taille de l'APK : {size:0.0} Mo " +
                              $"(le build a produit {summary.totalSize / (1024f * 1024f):0} Mo " +
                              "en tout, intermédiaires compris)");
            report.AppendLine($"Chemin : {ApkPath}");
            report.AppendLine();

            // Le budget mobile du GDD §7.2. Le dépasser n'est pas une erreur, mais ça se
            // sait maintenant plutôt qu'au moment de l'envoyer.
            report.AppendLine(size > 150f
                ? "AU-DESSUS de 150 Mo : à regarder avant de l'envoyer."
                : "Sous les 150 Mo.");
        }

        private static void Finish(StringBuilder report, string fatal)
        {
            if (fatal != null)
            {
                report.AppendLine(fatal);
            }

            var text = report.ToString();
            File.WriteAllText(ReportPath, text);
            Debug.Log($"[APK]\n{text}");
        }
    }
}
