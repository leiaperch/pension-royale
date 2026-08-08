using System.Text;
using PensionRoyale.Dogs;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Prouve que le passage d'une animation à l'autre **fond**, sans entrer en jeu.
    ///
    /// On instancie la coque, on demande une animation, puis on fait avancer l'animator à
    /// la main image par image et on lui demande s'il est en transition. Un remplacement
    /// de contrôleur — ce qu'on faisait avant — n'en produit jamais aucune : c'est la
    /// différence qui se voyait à l'écran.
    ///
    /// Hors mode Play exprès : une sonde en coroutine meurt dès qu'un fichier est modifié,
    /// parce que la recompilation sort du mode Play sans le dire. Ça a coûté trois essais.
    /// </summary>
    public static class FadeProbe
    {
        public static string Execute()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Dog.prefab");

            if (prefab == null)
            {
                return "coque introuvable";
            }

            var instance = Object.Instantiate(prefab);
            var report = new StringBuilder();

            try
            {
                var animator = instance.GetComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                report.Append($"controleur = {animator.runtimeAnimatorController.name}");
                report.Append($", {animator.runtimeAnimatorController.animationClips.Length} clips");

                // On part du repos, bien installé.
                animator.Play(DogView.StateIdle, 0, 0f);
                animator.Update(0f);
                animator.Update(0.3f);

                var idle = animator.GetCurrentAnimatorStateInfo(0);
                report.Append($"\n  etat de depart = {(idle.IsName(DogView.StateIdle) ? "Repos" : "AUTRE")}");

                // Puis on demande la marche en fondu, et on regarde ce qui se passe.
                animator.CrossFadeInFixedTime(DogView.StateWalk, 0.18f);
                animator.Update(0.06f);

                var enTransition = animator.IsInTransition(0);
                var info = animator.GetAnimatorTransitionInfo(0);
                var suivant = animator.GetNextAnimatorStateInfo(0);

                report.Append($"\n  a 0,06 s : en transition = {enTransition}");
                report.Append($", avancement = {info.normalizedTime:0.00}");
                report.Append($", etat vise = {(suivant.IsName(DogView.StateWalk) ? "Marche" : "?")}");

                // Et une fois le fondu passé, on doit être arrivé, plus en transition.
                animator.Update(0.2f);

                var arrive = animator.GetCurrentAnimatorStateInfo(0);
                report.Append($"\n  a 0,26 s : en transition = {animator.IsInTransition(0)}");
                report.Append($", etat = {(arrive.IsName(DogView.StateWalk) ? "Marche" : "AUTRE")}");

                // Le rig bouge-t-il vraiment pendant tout ça ?
                var tail = FindBone(instance.transform, "tail_C0_3_joint");
                var before = tail.localRotation;

                for (var i = 0; i < 12; i++)
                {
                    animator.Update(1f / 30f);
                }

                report.Append($"\n  la queue parcourt {Quaternion.Angle(before, tail.localRotation):0.0}° en 0,4 s");
            }
            catch (System.Exception error)
            {
                report.Append($"\n  EXCEPTION : {error.Message}");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }

            return report.ToString();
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
