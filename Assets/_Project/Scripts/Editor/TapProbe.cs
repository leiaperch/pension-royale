using System.Collections;
using System.Reflection;
using System.Text;
using PensionRoyale;
using PensionRoyale.Menu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Tapote un chien avec une **vraie souris**, injectée dans le système d'entrée.
    ///
    /// Les deux tentatives précédentes appelaient le gestionnaire par réflexion : elles
    /// sautaient donc tout le trajet du doigt — le seuil qui distingue un tap d'un glissé,
    /// le verrou de l'étagère d'outils, l'interface qui absorbe le clic — et déclaraient
    /// bon quelque chose qui ne marchait pas. On passe donc par le vrai chemin.
    /// </summary>
    public static class TapProbe
    {
        private static readonly StringBuilder Report = new StringBuilder();

        public static string Execute()
        {
            var runner = Object.FindFirstObjectByType<PensionRunner>();

            if (runner == null || !Application.isPlaying)
            {
                return "le jeu ne tourne pas";
            }

            Report.Clear();
            runner.StartCoroutine(Probe(runner));
            return "sonde lancee, rappeler Result()";
        }

        public static string Result() => Report.Length > 0 ? Report.ToString() : "en cours";

        private static IEnumerator Probe(PensionRunner runner)
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;

            var tour = Object.FindFirstObjectByType<RoomTour>();
            var rig = Object.FindFirstObjectByType<CameraRig>();
            var camera = rig.GetComponent<Camera>();

            tour.Show(1);

            // On laisse la caméra arriver : elle s'amortit vers son point de vue, et viser
            // un chien pendant qu'elle glisse donne un tap à côté.
            yield return new WaitForSeconds(1.5f);

            var dog = runner.Selected;

            if (dog == null)
            {
                Report.Append("aucun chien en Chambre 1");
                yield break;
            }

            var target = dog.transform.position + Vector3.up * 0.5f;
            var screen = camera.WorldToScreenPoint(target);
            Report.Append($"chien={dog.Instance.DisplayName} vise=({screen.x:0},{screen.y:0})");
            Report.Append($"\n  fiche avant = {Sheet()}");

            var mouse = InputSystem.GetDevice<Mouse>() ?? InputSystem.AddDevice<Mouse>();
            var position = new Vector2(screen.x, screen.y);

            // Poser le doigt, attendre une image, le lever : c'est exactement la séquence
            // que CameraRig attend pour reconnaître un tap plutôt qu'un glissé.
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            InputSystem.Update();
            yield return null;

            InputSystem.QueueStateEvent(mouse,
                new MouseState { position = position }.WithButton(MouseButton.Left));
            InputSystem.Update();
            yield return null;

            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            InputSystem.Update();
            yield return null;
            yield return null;

            Report.Append($"\n  fiche juste apres = {Sheet()}");

            // Et surtout : deux secondes plus tard, pour attraper le tic qui la refermait.
            yield return new WaitForSeconds(2.2f);
            Report.Append($"\n  fiche deux secondes apres = {Sheet()}");
            Report.Append($"\n  selection = {(runner.Selected != null ? runner.Selected.Instance.DisplayName : "perdue")}");
        }

        private static string Sheet()
        {
            var canvas = Object.FindFirstObjectByType<Canvas>();

            foreach (Transform child in canvas.transform)
            {
                if (child.name == "Fiche")
                {
                    return child.gameObject.activeInHierarchy ? "VISIBLE" : "cachee";
                }
            }

            return "introuvable";
        }
    }
}
