using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// La marche boucle-t-elle proprement ?
    ///
    /// Le mouvement racine, lui, est réglé : mesuré à 0,00 m/s sur les deux clips de
    /// locomotion. Si un à-coup subsiste au bouclage, il vient donc de la **pose** — la
    /// dernière image du cycle ne rejoint pas la première, et le squelette saute d'un coup
    /// pour revenir au départ.
    ///
    /// On le mesure sur le vrai squelette : on échantillonne le clip à sa dernière image
    /// et à sa première, et on compare os par os. Le résultat n'a de sens que rapporté au
    /// mouvement courant du cycle : un écart de 3° entre deux images est normal si chaque
    /// image en fait 3, et c'est un saut franc si elles en font 0,2.
    /// </summary>
    public static class LoopSeamAudit
    {
        private const string ShellPath = "Assets/_Project/Prefabs/Dog.prefab";

        private static readonly string[] Clips =
        {
            "_POLYGON_Dog_Locomotion_Walking",
            "_POLYGON_Dog_Locomotion_Running"
        };

        public static void Execute()
        {
            var report = new StringBuilder();
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>(ShellPath);

            if (shell == null)
            {
                Debug.LogError($"[Couture] Coque introuvable : {ShellPath}");
                return;
            }

            var instance = Object.Instantiate(shell);

            try
            {
                var bones = instance.GetComponentsInChildren<Transform>();

                // Ceux qui déforment vraiment le maillage. La distinction est tout
                // l'intérêt de cette sonde : un rig Synty traîne des joints d'IK qui
                // peuvent gigoter tant qu'ils veulent sans que rien ne se voie à l'écran.
                // Compter un saut sur ces joints-là, c'est chasser un fantôme.
                var skinned = new HashSet<Transform>(
                    instance.GetComponentsInChildren<SkinnedMeshRenderer>()
                        .SelectMany(r => r.bones)
                        .Where(b => b != null));

                report.AppendLine($"{bones.Length} transforms, dont {skinned.Count} qui " +
                                  $"déforment le maillage.");
                report.AppendLine();

                foreach (var name in Clips)
                {
                    var clip = FindClip(name);

                    if (clip == null)
                    {
                        report.AppendLine($"{name} : introuvable");
                        continue;
                    }

                    report.AppendLine(Audit(clip, instance, bones));
                    report.AppendLine("    — en ne comptant que les os du maillage —");
                    report.AppendLine(Audit(clip, instance,
                        bones.Where(skinned.Contains).ToArray()));
                    report.AppendLine();
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }

            Debug.Log(report.ToString());
        }

        private static string Audit(AnimationClip clip, GameObject instance, Transform[] bones)
        {
            var step = 1f / Mathf.Max(1f, clip.frameRate);

            // La couture : ce que le squelette fait entre la dernière image et la
            // première. Sur un cycle propre, c'est un pas de plus, pas un saut.
            var seam = Difference(clip, instance, bones, clip.length - step, 0f);

            // Le pas courant, pour comparer. Pris au milieu du cycle, là où la marche est
            // établie.
            var stride = Difference(clip, instance, bones, clip.length * 0.5f,
                clip.length * 0.5f + step);

            var ratio = stride.angle > 0.0001f ? seam.angle / stride.angle : 0f;
            var shift = stride.distance > 0.00001f ? seam.distance / stride.distance : 0f;

            var verdict = ratio > 3f || shift > 3f
                ? $"SAUT — couture = {ratio:0.0}× un pas en rotation, {shift:0.0}× en position"
                : "couture continue";

            // Ce que la racine fait sur un cycle entier. Elle est censée rester sur place :
            // c'est notre code qui déplace le chien, pas le clip.
            var root = RootTravel(clip, instance, bones);

            return $"{clip.name}  durée={clip.length:0.00} s  {clip.frameRate:0} i/s\n" +
                   $"    couture : {seam.angle:0.00}° (pire : {seam.worst}) / " +
                   $"{seam.distance * 100f:0.0} cm (pire : {seam.mover})\n" +
                   $"    image courante : {stride.angle:0.00}° / {stride.distance * 100f:0.0} cm\n" +
                   $"    {verdict}\n" +
                   $"    course de la racine sur le cycle : {root}";
        }

        /// <summary>
        /// Pire écart angulaire, os par os, entre deux instants du clip.
        /// </summary>
        private static (float angle, float distance, string worst, string mover) Difference(
            AnimationClip clip, GameObject instance, Transform[] bones, float from, float to)
        {
            clip.SampleAnimation(instance, from);
            var rotations = bones.Select(b => b.localRotation).ToArray();
            var positions = bones.Select(b => b.localPosition).ToArray();

            clip.SampleAnimation(instance, to);

            var worstAngle = 0f;
            var worstDistance = 0f;
            var worstBone = "-";
            var worstMover = "-";

            for (var i = 0; i < bones.Length; i++)
            {
                var angle = Quaternion.Angle(rotations[i], bones[i].localRotation);
                var distance = Vector3.Distance(positions[i], bones[i].localPosition);

                if (angle > worstAngle)
                {
                    worstAngle = angle;
                    worstBone = bones[i].name;
                }

                if (distance > worstDistance)
                {
                    worstDistance = distance;
                    worstMover = bones[i].name;
                }
            }

            return (worstAngle, worstDistance, worstBone, worstMover);
        }

        /// <summary>
        /// L'amplitude du déplacement de la racine sur un cycle complet, axe par axe. Un
        /// clip figé en XZ doit y rendre zéro, zéro, et un peu de ballant vertical.
        /// </summary>
        private static string RootTravel(AnimationClip clip, GameObject instance,
            Transform[] bones)
        {
            // La racine animée est le premier enfant sous la coque : c'est lui que le clip
            // déplace, l'objet racine lui-même appartient à notre code.
            var root = bones.FirstOrDefault(b => b != instance.transform &&
                                                 b.parent == instance.transform);

            if (root == null)
            {
                return "racine animée introuvable";
            }

            var min = Vector3.positiveInfinity;
            var max = Vector3.negativeInfinity;

            for (var t = 0f; t <= clip.length; t += 1f / Mathf.Max(1f, clip.frameRate))
            {
                clip.SampleAnimation(instance, t);
                min = Vector3.Min(min, root.localPosition);
                max = Vector3.Max(max, root.localPosition);
            }

            var travel = max - min;

            return $"« {root.name} » X {travel.x * 100f:0.0} cm, " +
                   $"Y {travel.y * 100f:0.0} cm, Z {travel.z * 100f:0.0} cm";
        }

        private static AnimationClip FindClip(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AnimationClip"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);

                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (asset is AnimationClip clip && clip.name == name)
                    {
                        return clip;
                    }
                }
            }

            return null;
        }
    }
}
