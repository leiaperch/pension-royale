using System.Collections;
using System.IO;
using UnityEngine;

namespace PensionRoyale.Diagnostics
{
    /// <summary>
    /// Capture les premières secondes du jeu, dans un fichier.
    ///
    /// Écrite pour une raison précise : un menu « bleu et glitché » ne laisse **aucune
    /// trace** dans les journaux. Il n'y a ni exception, ni avertissement, rien à lire —
    /// et sans image, on en est réduit à enchaîner les hypothèses, chacune coûtant un
    /// cycle de build. Trois captures valent mieux que trois suppositions.
    ///
    /// Elle s'installe seule et ne vit que dans les builds de développement : un joueur
    /// n'a pas à écrire des PNG dans ses documents.
    /// </summary>
    public static class StartupScreenshot
    {
        /// <summary>
        /// Les instants capturés. La première dit ce qu'on voit en arrivant, les deux
        /// autres si quelque chose apparaît ensuite — une interface qui se monte en
        /// retard, une caméra qui dérive vers le décor.
        /// </summary>
        private static readonly float[] Moments = { 1.5f, 4f, 8f };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!Debug.isDebugBuild)
            {
                return;
            }

            var host = new GameObject("Captures de diagnostic");
            Object.DontDestroyOnLoad(host);
            host.AddComponent<Runner>();
        }

        /// <summary>Le porteur de la coroutine : une capture demande d'attendre.</summary>
        private class Runner : MonoBehaviour
        {
            /// <summary>Appuie sur un bouton par son nom, comme le ferait un doigt.</summary>
            private static void Press(string buttonName)
            {
                foreach (var button in FindObjectsByType<UnityEngine.UI.Button>(
                             FindObjectsSortMode.None))
                {
                    if (button.name != buttonName)
                    {
                        continue;
                    }

                    Debug.Log($"[Diagnostic] Appui sur « {buttonName} ».");
                    button.onClick.Invoke();
                    return;
                }

                Debug.LogWarning($"[Diagnostic] Bouton « {buttonName} » introuvable.");
            }

            private IEnumerator Start()
            {
                var folder = Path.Combine(Application.persistentDataPath, "Captures");
                Directory.CreateDirectory(folder);

                var previous = 0f;

                for (var i = 0; i < Moments.Length; i++)
                {
                    yield return new WaitForSecondsRealtime(Moments[i] - previous);
                    previous = Moments[i];

                    var path = Path.Combine(folder, $"demarrage_{Moments[i]:0.0}s.png");

                    // En fin d'image, sinon la capture attrape un tampon à moitié dessiné
                    // et l'on diagnostique un scintillement qu'on vient de fabriquer.
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(path);

                    Debug.Log($"[Capture] {path}");

                    // Après la première capture, on peut demander au diagnostic d'appuyer
                    // lui-même sur « Reprendre ». C'est la seule façon de vérifier qu'un
                    // bouton **lance** vraiment la partie : une capture montre un bouton,
                    // elle ne dit pas s'il est branché. Les trois boutons du menu ont eu
                    // l'air finis pendant deux jours sans l'être.
                    if (i == 0 && System.Array.IndexOf(
                            System.Environment.GetCommandLineArgs(), "-autoplay") >= 0)
                    {
                        Press("Bouton Reprendre");
                    }
                }
            }
        }
    }
}
