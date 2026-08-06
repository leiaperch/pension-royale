using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>
    /// Lance la suite EditMode et écrit le résultat dans un fichier.
    ///
    /// La fenêtre Test Runner ne rend rien qu'un outil puisse lire, et la ligne de
    /// commande exige que l'éditeur soit fermé. Ce chemin-là permet de vérifier les
    /// cent trente tests sans quitter la session en cours.
    /// </summary>
    public static class EditModeTestRunner
    {
        public static string ReportPath =>
            Path.Combine(Application.temporaryCachePath, "tests.txt");

        // Gardées en statique tant que la suite tourne. Créées en local, l'API et son
        // rappel ne sont référencés par personne : le ramasse-miettes les emporte au
        // premier rechargement, la suite s'exécute quand même et le rapport n'est jamais
        // écrit. Le symptôme trompeur est un fichier bloqué sur « en cours ».
        private static TestRunnerApi _api;
        private static Report _report;

        [MenuItem("Pension Royale/Lancer les tests")]
        public static string Run()
        {
            File.WriteAllText(ReportPath, "en cours");

            _api = ScriptableObject.CreateInstance<TestRunnerApi>();
            _report = new Report();
            _api.RegisterCallbacks(_report);
            _api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode }));

            return ReportPath;
        }

        private class Report : ICallbacks
        {
            public void RunStarted(ITestAdaptor tests) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                var report = new StringBuilder();
                report.AppendLine($"reussis={result.PassCount} echecs={result.FailCount} " +
                                  $"ignores={result.SkipCount} duree={result.Duration:F1}s");

                Collect(result, report);
                File.WriteAllText(ReportPath, report.ToString());
            }

            private static void Collect(ITestResultAdaptor result, StringBuilder report)
            {
                if (result.TestStatus == TestStatus.Failed && !result.HasChildren)
                {
                    report.AppendLine($"ECHEC {result.Test.FullName}");
                    report.AppendLine("  " + (result.Message ?? string.Empty).Replace("\n", "\n  "));
                }

                foreach (var child in result.Children)
                {
                    Collect(child, report);
                }
            }
        }
    }
}
