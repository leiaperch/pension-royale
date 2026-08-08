using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Construit un exécutable Windows, pour **couper un problème en deux**.
    ///
    /// Ce n'est pas une cible du projet : le jeu part sur téléphone. C'est un outil de
    /// diagnostic, et il répond à la seule question qui compte quand une build mobile est
    /// cassée et l'éditeur non — le bogue est-il dans le code, ou propre à Android ?
    ///
    /// Un build Windows se compte en minutes là où l'Android en prend trente, et il tourne
    /// ici, où l'on peut lire son journal. Poser cette question coûte donc dix fois moins
    /// cher que de tenter une correction au jugé sur la plateforme lente.
    /// </summary>
    public static class DesktopBuilder
    {
        public static string ExePath =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Build", "Win",
                "PensionRoyale.exe"));

        public static void BuildNow()
        {
            var scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => s.path)
                .ToArray();

            Directory.CreateDirectory(Path.GetDirectoryName(ExePath) ?? ".");

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = ExePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development | BuildOptions.AllowDebugging
            };

            var summary = BuildPipeline.BuildPlayer(options).summary;

            Debug.Log($"[Windows] {summary.result}, {summary.totalErrors} erreur(s), " +
                      $"{(DateTime.UtcNow - summary.buildStartedAt).TotalMinutes:0.0} min, " +
                      $"{ExePath}");
        }
    }
}
