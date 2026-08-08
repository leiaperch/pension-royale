using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>Le temps de jeu avance-t-il, appel après appel ?</summary>
    public static class TickProbe
    {
        public static string Execute()
        {
            return $"isPlaying={Application.isPlaying} " +
                   $"runInBackground={Application.runInBackground} " +
                   $"timeScale={Time.timeScale} " +
                   $"frame={Time.frameCount} time={Time.time:0.00}";
        }
    }
}
