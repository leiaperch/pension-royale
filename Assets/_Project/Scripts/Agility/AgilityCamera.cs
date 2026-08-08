using UnityEngine;

namespace PensionRoyale.Agility
{
    /// <summary>
    /// La caméra qui suit le concurrent.
    ///
    /// De trois quarts arrière, et non de côté ni dans l'axe. De côté, on ne voit pas
    /// venir l'obstacle et le jeu devient injouable ; dans l'axe, la profondeur écrase les
    /// distances et l'on ne sait plus à combien de mètres il est. De biais, on garde les
    /// deux : ce qui arrive, et à quelle distance.
    ///
    /// L'amortissement est faible et la caméra devance légèrement le chien. Une caméra qui
    /// traîne derrière un jeu de rythme fait rater des obstacles qu'on n'a pas vus venir,
    /// ce qui se ressent comme de l'injustice bien avant de se comprendre comme un défaut
    /// de caméra.
    /// </summary>
    public class AgilityCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;

        [SerializeField, Tooltip("Recul derrière le chien, en mètres.")]
        private float back = 5.5f;

        [SerializeField, Tooltip("Décalage latéral. C'est lui qui donne le trois quarts.")]
        private float side = 3.2f;

        [SerializeField, Tooltip("Hauteur de la caméra.")]
        private float height = 3f;

        [SerializeField, Tooltip("De combien on regarde devant le chien plutôt que lui. " +
                                 "C'est ce qui laisse voir l'obstacle qui arrive.")]
        private float lookAhead = 6f;

        [SerializeField, Tooltip("Vivacité du suivi. Plus haut, plus la caméra colle.")]
        private float damping = 7f;

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            var forward = target.forward;
            forward.y = 0f;

            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = Vector3.forward;
            }

            forward.Normalize();

            var right = Vector3.Cross(Vector3.up, forward);
            var wanted = target.position - forward * back + right * side + Vector3.up * height;

            // Amorti indépendant de la cadence d'images : le même mouvement à 30 et à 60.
            var t = 1f - Mathf.Exp(-damping * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, wanted, t);

            var focus = target.position + forward * lookAhead + Vector3.up * 0.6f;
            var rotation = Quaternion.LookRotation(focus - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotation, t);
        }
    }
}
