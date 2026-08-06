using UnityEngine;

namespace PensionRoyale.Interactions
{
    /// <summary>
    /// Avancement du brossage, indépendamment de toute représentation. Ticket J1-12.
    ///
    /// La règle qui fait tout : **c'est la distance parcourue sur le chien qui compte**,
    /// pas le temps ni le nombre de contacts. Poser la brosse et attendre ne brosse pas,
    /// et taper cinquante fois au même endroit non plus. Il faut passer la brosse.
    ///
    /// Un aller-retour vaut mieux qu'un long trait : on demande un minimum de
    /// changements de sens, sinon on peut tout finir en tirant la brosse une seule fois
    /// à travers l'écran, ce qui n'a rien d'un brossage.
    ///
    /// Calcul pur, sans MonoBehaviour : c'est ce qui permet de vérifier par test qu'un
    /// tapotement ne donne rien.
    /// </summary>
    public sealed class BrushStrokes
    {
        private readonly float _requiredDistance;
        private readonly int _requiredPasses;

        private float _distance;
        private int _passes;
        private float _lastSign;

        public BrushStrokes(float requiredDistance = 2.6f, int requiredPasses = 3)
        {
            _requiredDistance = Mathf.Max(0.01f, requiredDistance);
            _requiredPasses = Mathf.Max(1, requiredPasses);
        }

        /// <summary>Part du brossage accompli, de 0 à 1.</summary>
        public float Progress => Mathf.Min(
            _distance / _requiredDistance,
            _passes / (float)_requiredPasses);

        public bool IsDone => Progress >= 1f;

        public int Passes => _passes;

        /// <summary>
        /// Signale un déplacement de la brosse sur le pelage.
        /// </summary>
        /// <param name="movement">Déplacement depuis la dernière image, en unités monde.</param>
        /// <param name="along">Axe le long duquel on compte les allers-retours.</param>
        /// <returns>Le gain d'avancement, pour ne réagir que quand ça bouge vraiment.</returns>
        public float Stroke(Vector3 movement, Vector3 along)
        {
            var length = movement.magnitude;

            // Seuil de bruit : un doigt posé immobile tremble de quelques millimètres, et
            // sans ce filtre il finirait par brosser le chien tout seul.
            if (length < 0.004f)
            {
                return 0f;
            }

            var before = Progress;
            _distance += length;

            var sign = Mathf.Sign(Vector3.Dot(movement, along.normalized));

            if (Mathf.Abs(Vector3.Dot(movement.normalized, along.normalized)) > 0.35f &&
                !Mathf.Approximately(sign, _lastSign))
            {
                // Le tout premier mouvement compte comme une passe : sinon la première
                // caresse ne vaut rien et le geste paraît ne pas répondre.
                _passes++;
                _lastSign = sign;
            }

            return Progress - before;
        }

        public void Reset()
        {
            _distance = 0f;
            _passes = 0;
            _lastSign = 0f;
        }
    }
}
