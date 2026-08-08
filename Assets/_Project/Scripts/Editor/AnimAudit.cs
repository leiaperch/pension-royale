using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// L'état réel des contrôleurs du chien : combien d'états, quelles transitions, et
    /// surtout si les clips bouclent d'eux-mêmes. Une transition d'un état vers lui-même
    /// sur un clip qui boucle déjà relance l'état à chaque tour, avec un fondu par-dessus :
    /// c'est un à-coup par cycle, et c'est exactement ce qui se voit à l'écran.
    /// </summary>
    public static class AnimAudit
    {
        public static string Execute()
        {
            var report = new StringBuilder();

            foreach (var guid in AssetDatabase.FindAssets("t:AnimatorController",
                new[] { "Assets/_Project/Settings" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);

                if (controller == null)
                {
                    continue;
                }

                report.Append($"\n{controller.name}");
                report.Append($"  parametres={controller.parameters.Length}");

                foreach (var layer in controller.layers)
                {
                    var states = layer.stateMachine.states;
                    report.Append($"  etats={states.Length}");

                    foreach (var child in states)
                    {
                        var state = child.state;
                        var clip = state.motion as AnimationClip;

                        report.Append($"\n    « {state.name} »");
                        report.Append($" transitions={state.transitions.Length}");

                        foreach (var transition in state.transitions)
                        {
                            var vers = transition.destinationState != null
                                ? transition.destinationState.name
                                : "?";

                            report.Append($" [vers {(vers == state.name ? "LUI-MEME" : vers)}" +
                                          $", sortie={transition.exitTime:0.00}" +
                                          $", fondu={transition.duration:0.00}]");
                        }

                        if (clip != null)
                        {
                            report.Append($"  clip={clip.name} duree={clip.length:0.00}s " +
                                          $"boucle={clip.isLooping}");
                        }
                    }
                }
            }

            return report.ToString();
        }
    }
}
