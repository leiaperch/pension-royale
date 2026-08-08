using System.Reflection;
using System.Text;
using PensionRoyale;
using PensionRoyale.Dogs;
using PensionRoyale.Menu;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Tout ce que le rayon traverse en visant le chien. L'étagère d'outils flotte devant
    /// la caméra et attrape le doigt avant la scène : si un de ses objets est sur le
    /// trajet, le tapotement grimpe dedans au lieu d'atteindre le chien.
    /// </summary>
    public static class RayProbe
    {
        public static string Execute()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;

            var runner = Object.FindFirstObjectByType<PensionRunner>();
            var tour = Object.FindFirstObjectByType<RoomTour>();
            var rig = Object.FindFirstObjectByType<CameraRig>();
            var camera = rig.GetComponent<Camera>();
            var report = new StringBuilder();

            tour.Show(1);
            rig.transform.SetPositionAndRotation(tour.Current.position, tour.Current.rotation);
            typeof(PensionRunner).GetMethod("FollowCameraSelection", hidden).Invoke(runner, null);
            Physics.SyncTransforms();

            var dog = runner.Selected;

            if (dog == null)
            {
                return "aucun chien en Chambre 1";
            }

            var target = dog.transform.position + Vector3.up * 0.5f;
            var screen = camera.WorldToScreenPoint(target);
            report.Append($"chien={dog.Instance.DisplayName} a l ecran=({screen.x:0},{screen.y:0}) sur {Screen.width}x{Screen.height}");

            var ray = camera.ScreenPointToRay(new Vector2(screen.x, screen.y));
            var hits = Physics.RaycastAll(ray, 30f);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            report.Append($"\nle rayon traverse {hits.Length} objet(s) :");

            foreach (var hit in hits)
            {
                var isDog = hit.collider.GetComponentInParent<DogView>() != null;
                report.Append($"\n  {hit.distance:0.00} m  {hit.collider.name}" +
                              $"  (parent {hit.collider.transform.parent?.name})" +
                              $"{(isDog ? "  <- LE CHIEN" : "")}");
            }

            // Et ce que l'étagère ferait de ce même rayon.
            var tray = Object.FindFirstObjectByType<Interactions.WorldToolTray>(FindObjectsInactive.Include);
            var visible = (bool)typeof(Interactions.WorldToolTray)
                .GetField("_visible", hidden).GetValue(tray);

            report.Append($"\netagere visible = {visible}");

            return report.ToString();
        }
    }
}
