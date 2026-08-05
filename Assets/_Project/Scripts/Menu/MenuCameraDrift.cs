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

        [SerializeField, Tooltip("Hauteur du point visé au-dessus du pivot.")]
        private float lookAtHeight = 1.6f;

        [Header("Orbite")]
        [SerializeField] private float radius = 13f;
        [SerializeField] private float height = 4.2f;
        [SerializeField] private float startAngleDegrees = 18f;
        [SerializeField] private float degreesPerSecond = 3f;

        [Header("Flottement")]
        [SerializeField] private float bobAmplitude = 0.35f;
        [SerializeField] private float bobSpeed = 0.4f;

        private float _angle;

        private void Awake()
        {
            _angle = startAngleDegrees;
        }

        private void OnEnable()
        {
            Apply();
        }

        private void LateUpdate()
        {
            _angle += degreesPerSecond * Time.deltaTime;

            if (_angle >= 360f)
            {
                _angle -= 360f;
            }

            Apply();
        }

        private void Apply()
        {
            var center = pivot != null ? pivot.position : Vector3.zero;
            var radians = _angle * Mathf.Deg2Rad;
            var bob = Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;

            transform.position = center + new Vector3(
                Mathf.Sin(radians) * radius,
                height + bob,
                Mathf.Cos(radians) * radius);

            transform.LookAt(center + Vector3.up * lookAtHeight);
        }
    }
}
