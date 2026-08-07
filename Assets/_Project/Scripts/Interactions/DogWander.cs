using System.Collections;
using PensionRoyale.Dogs;
using UnityEngine;

namespace PensionRoyale.Interactions
{
    /// <summary>
    /// Fait vivre un chien dans son box quand personne ne s'occupe de lui.
    ///
    /// Un chien planté sur son ancrage a l'air d'un décor, même avec une animation de
    /// repos : c'est le **déplacement** qui fait qu'une pension a l'air habitée, pas le
    /// clignement des oreilles. Il choisit donc un coin de sa chambre, y va, s'arrête un
    /// moment, recommence.
    ///
    /// Le tirage est aléatoire et non déterministe, contrairement au reste du projet :
    /// ici c'est voulu. Quatre chiens qui font exactement le même trajet en même temps
    /// se remarquent immédiatement, et rien de tout ça n'est sauvegardé.
    /// </summary>
    [RequireComponent(typeof(DogAgent))]
    public class DogWander : MonoBehaviour
    {
        [SerializeField, Tooltip("Temps d'arrêt entre deux déplacements, en secondes.")]
        private Vector2 pauseRange = new Vector2(2.5f, 7f);

        private DogAgent _agent;
        private Vector3 _home;
        private float _radius;
        private Coroutine _routine;

        /// <summary>Vrai quand la joueuse a la main : on ne se promène pas pendant un soin.</summary>
        public bool Paused { get; private set; }

        private void Awake() => _agent = GetComponent<DogAgent>();

        /// <summary>
        /// Définit le territoire. Le rayon reste bien en deçà de la demi-chambre : le
        /// déplacement est en ligne droite et sans évitement, un chien qui vise le coin
        /// finirait dans le lit.
        /// </summary>
        public void SetArea(Vector3 home, float radius)
        {
            _home = home;
            _radius = Mathf.Max(0.2f, radius);

            if (_routine == null && isActiveAndEnabled)
            {
                _routine = StartCoroutine(Loop());
            }
        }

        public void Pause() => Paused = true;

        public void Resume() => Paused = false;

        private void OnDisable()
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }
        }

        private IEnumerator Loop()
        {
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(pauseRange.x, pauseRange.y));

                // On ne coupe jamais la parole : ni pendant un soin, ni pendant un trajet
                // commandé, sinon le chien appelé à sa gamelle repart en balade en route.
                if (Paused || _agent.IsMoving)
                {
                    continue;
                }

                var offset = Random.insideUnitCircle * _radius;
                _agent.GoTo(_home + new Vector3(offset.x, 0f, offset.y));
            }
        }
    }
}
