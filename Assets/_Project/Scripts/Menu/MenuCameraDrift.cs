using UnityEngine;

namespace PensionRoyale.Menu
{
    /// <summary>
    /// Lente orbite de la caméra autour de la pension, avec un léger flottement vertical.
    /// Sert de fond animé à l'écran titre.
    ///
    /// Volontairement très lent : un menu doit respirer, pas donner le tournis à la
    /// troisième seconde. 3°/s fait un tour complet en deux minutes.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class MenuCameraDrift : MonoBehaviour
    {
        [Header("Cible")]
        [SerializeField, Tooltip("Point regardé. Si vide, l'origine du monde.")]
        private Transform pivot;

        [SerializeField, Tooltip("Hauteur du point visé au-dessus du pivot. Plus elle est haute, moins la caméra plonge et moins on voit de pelouse vide.")]
        private float lookAtHeight = 1.2f;

        [Header("Balayage")]
        [Tooltip("Un aller-retour lent, pas une orbite complète : derrière, il n'y a que " +
                 "l'arrière de la maison, et la barrière du fond finirait par passer devant.")]
        [SerializeField] private float radius = 15f;

        [SerializeField] private float height = 5.2f;
        [SerializeField] private float centreAngleDegrees = -26f;
        [SerializeField] private float sweepAmplitudeDegrees = 22f;

        [Tooltip("Durée d'un aller-retour complet, en secondes.")]
        [SerializeField] private float sweepPeriod = 34f;

        [Header("Flottement")]
        [SerializeField] private float bobAmplitude = 0.35f;
        [SerializeField] private float bobSpeed = 0.4f;

        private void OnEnable()
        {
            Apply();
        }

        private void LateUpdate()
        {
            Apply();
        }

        private void Apply()
        {
            var center = pivot != null ? pivot.position : Vector3.zero;

            var phase = sweepPeriod > 0.01f ? Time.time * (2f * Mathf.PI / sweepPeriod) : 0f;
            var angle = centreAngleDegrees + Mathf.Sin(phase) * sweepAmplitudeDegrees;

            var radians = angle * Mathf.Deg2Rad;
            var bob = Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;

            transform.position = center + new Vector3(
                Mathf.Sin(radians) * radius,
                height + bob,
                Mathf.Cos(radians) * radius);

            transform.LookAt(center + Vector3.up * lookAtHeight);
        }
    }
}
