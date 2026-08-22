using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Lance la suite EditMode depuis l editeur deja ouvert, et journalise le bilan.
    ///
    /// La voie normale est la ligne de commande, editeur ferme : le lanceur en editeur ne
    /// progresse que quand la fenetre a le focus, ce qui a deja coute une demi-douzaine
    /// d allers-retours. Mais quand l editeur est ouvert, la ligne de commande ne peut pas
    /// ouvrir le projet, et il ne reste que cette voie-la.
    ///
    /// Le bilan part dans la console plutot que d etre rendu par la methode : l execution
    /// est asynchrone, la methode rend la main bien avant le premier test.
    /// </summary>
    public static class RunEditModeTests
    {
        private class Bilan : ICallbacks
        {
            public void RunStarted(ITestAdaptor tests) =>
                Debug.Log($"[Tests] Depart, {tests.TestCaseCount} cas.");

            public void RunFinished(ITestResultAdaptor result) =>
                Debug.Log($"[Tests] BILAN reussis={result.PassCount} " +
                          $"echecs={result.FailCount} ignores={result.SkipCount} " +
                          $"en {result.Duration:0.0} s");

            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (result.TestStatus == TestStatus.Failed && !result.HasChildren)
                {
                    Debug.Log($"[Tests] ECHEC {result.FullName} : {result.Message}");
                }
            }
        }

        public static void Execute()
        {
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(new Bilan());
            api.Execute(new ExecutionSettings(
                new Filter { testMode = TestMode.EditMode }));
        }
    }
}
