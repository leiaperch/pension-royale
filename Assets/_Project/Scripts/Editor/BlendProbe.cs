using System.Collections;
using System.Reflection;
using System.Text;
using PensionRoyale;
using PensionRoyale.Dogs;
using PensionRoyale.Menu;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Vérifie qu'un changement d'animation **fond** au lieu de sauter.
    ///
    /// La preuve ne se lit pas sur une capture : on demande à l'animator s'il est en
    /// transition et quel poids porte chacun des deux états. Un remplacement de contrôleur
    /// ne produit jamais de transition — c'est exactement ce qu'on vient de supprimer.
    /// </summary>
    public static class BlendProbe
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

            tour.Show(1);
            rig.transform.SetPositionAndRotation(tour.Current.position, tour.Current.rotation);
            typeof(PensionRunner).GetMethod("FollowCameraSelection", hidden).Invoke(runner, null);

            yield return new WaitForSeconds(0.6f);

            var view = runner.Selected;

            if (view == null)
            {
                Report.Append("aucun chien en Chambre 1");
                yield break;
            }

            var animator = view.GetComponent<Animator>();
            Report.Append($"chien={view.Instance.DisplayName} culling={animator.cullingMode}");

            // Le rig bouge-t-il vraiment ? On mesure un os en bout de chaîne.
            var tail = FindBone(view.transform, "tail_C0_3_joint");
            var before = tail != null ? tail.localRotation : Quaternion.identity;
            yield return new WaitForSeconds(0.4f);

            var moved = tail != null ? Quaternion.Angle(before, tail.localRotation) : 0f;
            Report.Append($"\n  repos : la queue parcourt {moved:0.0}° en 0,4 s");

            // Et maintenant le fondu : on demande la marche et on regarde l'image d'après.
            view.PlayWalk();
            yield return null;

            var info = animator.GetAnimatorTransitionInfo(0);
            Report.Append($"\n  passage au pas : en transition = {info.duration > 0f}");

            var from = animator.GetCurrentAnimatorStateInfo(0);
            var to = animator.GetNextAnimatorStateInfo(0);

            Report.Append($"  poids sortant={1f - info.normalizedTime:0.00}" +
                          $" entrant={info.normalizedTime:0.00}");
            Report.Append($"\n  etat quitte = {(from.IsName("Repos") ? "Repos" : "autre")}" +
                          $", etat vise = {(to.IsName("Marche") ? "Marche" : "autre")}");

            yield return new WaitForSeconds(0.5f);

            var settled = animator.GetCurrentAnimatorStateInfo(0);
            Report.Append($"\n  une demi-seconde apres : {(settled.IsName("Marche") ? "Marche" : "autre")}" +
                          $", transition terminee = {!animator.IsInTransition(0)}");
        }

        private static Transform FindBone(Transform root, string name)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    return child;
                }
            }

            return null;
        }
    }
}
