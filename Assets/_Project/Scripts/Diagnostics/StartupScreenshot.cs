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
        private static readonly float[] Moments = { 1.5f, 3f, 4.5f, 6f, 7.5f, 12f, 14f, 16f, 19f, 23f, 27f };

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

            // La surveillance des murs tourne dès le départ : un enfoncement qui ne dure
            // qu'une image ne se verrait pas sur une capture prise cinq secondes plus tard.
            host.AddComponent<WallWatch>();

            // Le pilote du parcours : il ne fait rien tant qu'aucun parcours ne tourne.
            host.AddComponent<AgilityAutopilot>();
        }

        /// <summary>Le porteur de la coroutine : une capture demande d'attendre.</summary>
        private class Runner : MonoBehaviour
        {
            /// <summary>Vrai quand on a demandé le parcours guidé.</summary>
            private static bool Guided => System.Array.IndexOf(
                System.Environment.GetCommandLineArgs(), "-autoplay") >= 0;

            /// <summary>
            /// Combien de fois avancer d'une pièce, avec « -pieces N ».
            ///
            /// Une seule avance ne mène qu'à la première chambre, et le jardin est au bout
            /// de la visite : sans ce réglage, il n'y a aucun moyen de faire constater un
            /// défaut du jardin par le joueur lui-même, c'est-à-dire hors de l'éditeur.
            /// </summary>
            private static int Steps
            {
                get
                {
                    var args = System.Environment.GetCommandLineArgs();
                    var index = System.Array.IndexOf(args, "-pieces");

                    return index >= 0 && index + 1 < args.Length &&
                           int.TryParse(args[index + 1], out var count)
                        ? Mathf.Clamp(count, 1, 32)
                        : 1;
                }
            }

            /// <summary>Déplie la fiche du chien, qui ne s'ouvre autrement qu'au doigt.</summary>
            private static void Open()
            {
                var sheet = FindFirstObjectByType<UI.DogSheetUI>();

                if (sheet == null)
                {
                    Debug.LogWarning("[Diagnostic] Pas de fiche de chien dans la scène.");
                    return;
                }

                sheet.Show();
                Debug.Log("[Diagnostic] Fiche du chien dépliée.");
            }

            /// <summary>Relève l'état de chaque texte, une fois tout affiché.</summary>
            private static void Dump()
            {

                // Et on relève chaque texte : contenu, taille, couleur, place occupée.
                // Un texte qui ne s'affiche pas peut être vide, transparent, sans police,
                // ou écrasé à zéro pixel — quatre causes qu'une capture ne distingue pas.
                // Tous les textes de la scène, et non ceux « sous la fiche » : elle est
                // montée sur le canevas, pas sous son propre composant. Une sonde qui ne
                // trouve rien doit d'abord se soupçonner elle-même.
                foreach (var text in FindObjectsByType<UnityEngine.UI.Text>(
                             FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var rect = text.rectTransform.rect;

                    // Le nombre de caractères réellement générés tranche entre les deux
                    // causes possibles : zéro glyphe veut dire que la police n'a pas su
                    // les tracer, un compte correct veut dire que quelque chose passe
                    // devant ou que la couleur se confond avec le fond.
                    var glyphes = text.cachedTextGenerator != null
                        ? text.cachedTextGenerator.characterCount
                        : -1;

                    Debug.Log($"[Texte] « {text.text} » " +
                              $"t{text.fontSize} " +
                              $"glyphes {glyphes} " +
                              $"couleur ({text.color.r:0.00},{text.color.g:0.00}," +
                              $"{text.color.b:0.00},{text.color.a:0.00}) " +
                              $"rect {rect.width:0}×{rect.height:0} " +
                              $"rang {text.transform.GetSiblingIndex()} " +
                              $"sous « {text.transform.parent?.name} »");
                }
            }

            /// <summary>Le premier de ces boutons qui existe.</summary>
            private static void PressAny(params string[] names)
            {
                foreach (var name in names)
                {
                    foreach (var button in FindObjectsByType<UnityEngine.UI.Button>(
                                 FindObjectsSortMode.None))
                    {
                        if (button.name != name)
                        {
                            continue;
                        }

                        Debug.Log($"[Diagnostic] Appui sur « {name} ».");
                        button.onClick.Invoke();
                        return;
                    }
                }

                Debug.LogWarning($"[Diagnostic] Aucun de ces boutons : " +
                                 $"{string.Join(", ", names)}.");
            }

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
                    // Un parcours guidé plutôt qu'une simple capture d'écran de départ :
                    // le menu, puis la pension, puis une chambre, puis la fiche du chien.
                    // C'est la seule façon d'aller voir un écran qui ne s'ouvre qu'au
                    // doigt, et donc de le juger sans l'appareil sous la main.
                    // Le relevé du parcours part à la **dernière** capture : au moment
                    // des écrans, la course n'a pas encore commencé et il ne dirait rien.
                    if (i == Moments.Length - 1)
                    {
                        var pilot = FindFirstObjectByType<AgilityAutopilot>();

                        if (pilot != null)
                        {
                            Debug.Log(pilot.Describe());
                        }
                    }

                    if (!Guided)
                    {
                        continue;
                    }

                    switch (i)
                    {
                        case 0: Press("Bouton Reprendre"); break;
                        case 1:
                            // L'écran de retour d'abord : il occupe le centre et masque le
                            // panneau des départs tant qu'on ne l'a pas encaissé.
                            PressAny("Bouton Encaisser");

                            for (var step = 0; step < Steps; step++)
                            {
                                PressAny("Bouton ›", "Bouton >");
                            }

                            break;
                        case 2: Open(); break;

                        // Le relevé attend la dernière image, et pas celle où la fiche
                        // s'ouvre : un texte qu'on vient d'afficher n'a pas encore été
                        // tracé, et son compte de glyphes vaut zéro pour cette seule
                        // raison. Mesurer trop tôt, c'est mesurer autre chose.
                        // Et, si on le demande, l'écran de dressage : il ne s'ouvre que
                        // depuis la fiche du chien, donc il n'y a aucun autre moyen de le
                        // voir sans l'appareil sous la main.
                        // Le parcours d'agility, qu'aucune capture n'avait jamais montré :
                        // il faut ouvrir la fiche d'un chien puis taper « Concours », donc
                        // il n'existe aucun autre moyen de le voir sans l'appareil en main.
                        case 4 when System.Array.IndexOf(
                                System.Environment.GetCommandLineArgs(), "-concours") >= 0:
                            // À 7,5 s et non 6 : la rangée d'actions de la fiche n'est
                            // montée qu'une image après son ouverture, et l'appui tombait
                            // dans le vide.
                            Press("Bouton Concours");
                            break;

                        case 3:
                            if (System.Array.IndexOf(
                                    System.Environment.GetCommandLineArgs(), "-carnet") >= 0)
                            {
                                // Le carnet vit maintenant dans le menu déplié, plus au
                                // premier niveau : il faut ouvrir le menu avant.
                                Press("Bouton Menu");
                                Press("Bouton Carnet");
                            }
                            else if (System.Array.IndexOf(
                                    System.Environment.GetCommandLineArgs(), "-dressage") >= 0)
                            {
                                Press("Bouton Dresser");
                            }
                            else
                            {
                                Dump();
                            }

                            // L'inventaire des écrans : lequel est monté, lequel est
                            // allumé, et dans quel ordre ils se dessinent. « L'écran ne se
                            // déclenche pas » a trois causes possibles — pas construit,
                            // pas allumé, ou allumé sous un autre — et une capture ne les
                            // distingue pas.
                            if (System.Array.IndexOf(
                                    System.Environment.GetCommandLineArgs(), "-ecrans") >= 0)
                            {
                                var canvas = FindFirstObjectByType<Canvas>();

                                if (canvas != null)
                                {
                                    var lines = new System.Text.StringBuilder();
                                    lines.AppendLine($"[Écrans] {canvas.transform.childCount} " +
                                                     $"sous le canevas, du fond vers l'avant :");

                                    for (var c = 0; c < canvas.transform.childCount; c++)
                                    {
                                        var child = canvas.transform.GetChild(c);
                                        lines.AppendLine($"  {c,2}. {(child.gameObject.activeSelf ? "allumé " : "éteint ")}" +
                                                         $"{child.name}");
                                    }

                                    Debug.Log(lines.ToString());
                                }

                                var pension = FindFirstObjectByType<PensionRunner>();

                                if (pension != null)
                                {
                                    Debug.Log(pension.DescribeExpansions());
                                }

                                var departs = FindFirstObjectByType<UI.StayEndUI>();

                                if (departs != null)
                                {
                                    Debug.Log(departs.Describe());
                                }

                                    var watch = FindFirstObjectByType<WallWatch>();

                                if (watch != null)
                                {
                                    Debug.Log(watch.Describe());
                                }
                            }

                            if (System.Array.IndexOf(
                                    System.Environment.GetCommandLineArgs(), "-sejours") >= 0)
                            {
                                var game = FindFirstObjectByType<PensionRunner>();

                                if (game != null)
                                {
                                    Debug.Log(game.DescribeStays());
                                }
                            }

                            if (System.Array.IndexOf(
                                    System.Environment.GetCommandLineArgs(), "-chiens") >= 0)
                            {
                                var runner = FindFirstObjectByType<PensionRunner>();

                                if (runner != null)
                                {
                                    Debug.Log(runner.DescribePlacement());
                                }
                            }

                            break;
                    }
                }
            }
        }
    }
}
