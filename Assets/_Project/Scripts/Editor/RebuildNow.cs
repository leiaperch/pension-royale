using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Déclencheur de reconstruction, appelable sans passer par le menu. Sert au pilotage
    /// de l'éditeur à distance, où l'on ne peut pas cliquer.
    /// </summary>
    public static class RebuildNow
    {
        [MenuItem("Pension Royale/Tout reconstruire")]
        public static void Execute()
        {
            PensionSceneBuilder.Run();
            Debug.Log("[Pension] Reconstruction terminée.");
        }
    }
}
