using PensionRoyale.Dogs;
using UnityEngine;

namespace PensionRoyale.Interactions
{
    /// <summary>
    /// De temps en temps, le chien fait quelque chose.
    ///
    /// C'est la réponse à « le décor manque d'animations », côté chien plutôt que côté
    /// jardin. Un chien qui n'a rien à faire rejouait indéfiniment le même remuement de
    /// queue : le pack contient une vingtaine d'actions, le contrôleur n'en exposait
    /// aucune, et ce n'est pas la qualité des clips qui fait figurine, c'est qu'il n'y en
    /// ait qu'un.
    ///
    /// Le composant ne décide jamais **pendant** qu'il se passe autre chose : il vérifie
    /// que le chien n'est ni en déplacement, ni occupé par une séquence, ni en train de
    /// franchir un agrès. Une action jouée par-dessus un repas couperait le repas — le
    /// rappel de <see cref="DogView"/> part alors quand même, mais le chien mangerait en
    /// bâillant, ce qui n'est pas mieux.
    /// </summary>
    [RequireComponent(typeof(DogView))]
    public class DogIdleFlavour : MonoBehaviour
    {
        [SerializeField, Tooltip("Attente minimale entre deux petites actions, en secondes.")]
        private float minWait = 8f;

        [SerializeField, Tooltip("Attente maximale. L'écart entre les deux compte autant " +
                                 "que leur valeur : à intervalle fixe, dix chiens finissent " +
                                 "par bâiller ensemble.")]
        private float maxWait = 19f;

        private DogView _view;
        private DogAgent _agent;
        private ObstacleCrossing _crossing;
        private float _next;

        /// <summary>
        /// Ce que le chien peut faire quand il ne fait rien, et à quel point c'est
        /// fréquent. Les poids sont des choix : renifler et se gratter sont des gestes
        /// ordinaires, aboyer est ponctuel, et dormir doit rester rare — un chien qui
        /// s'endort au milieu du salon toutes les quinze secondes a l'air malade.
        /// </summary>
        private static readonly (string state, int weight)[] Actions =
        {
            (DogView.StateSniff, 5),
            (DogView.StateScratch, 4),
            (DogView.StateYawn, 3),
            (DogView.StateBark, 2),
            (DogView.StateSit, 3),
            (DogView.StateBeg, 1),
            (DogView.StateSleep, 1)
        };

        private void Awake()
        {
            _view = GetComponent<DogView>();
            _agent = GetComponent<DogAgent>();
            _crossing = GetComponent<ObstacleCrossing>();
            Schedule();
        }

        private void OnEnable() => Schedule();

        private void Schedule() => _next = Time.time + Random.Range(minWait, maxWait);

        private void Update()
        {
            // La condition qui compte est « le chien joue son repos », et non « aucun
            // des composants que je connais ne le pilote ».
            //
            // Les trois tests ci-dessous ne voyaient rien du parcours d'agility, où la
            // position est pilotée directement par le contrôleur du parcours : le chien
            // courait, l'agent ne bougeait pas, aucune séquence n'était en cours, et
            // l'ambiance venait donc le faire renifler en plein saut. Toutes les
            // animations du parcours en paraissaient cassées.
            //
            // Se fier à l'état réellement joué couvre aussi le bain, le dressage et tout
            // ce qu'on branchera demain, sans avoir à y penser.
            if (_view == null || !_view.IsBound || !_view.IsResting || _view.IsBusy ||
                (_agent != null && _agent.IsMoving) ||
                (_crossing != null && _crossing.IsCrossing))
            {
                // Le compteur repart : on ne veut pas qu'une action se déclenche à la
                // seconde où le chien s'arrête, ce qui la rendrait paradoxalement
                // systématique — il s'arrête souvent.
                Schedule();
                return;
            }

            if (Time.time < _next)
            {
                return;
            }

            Play();
            Schedule();
        }

        private void Play()
        {
            var total = 0;

            for (var i = 0; i < Actions.Length; i++)
            {
                total += Actions[i].weight;
            }

            var draw = Random.Range(0, total);

            for (var i = 0; i < Actions.Length; i++)
            {
                draw -= Actions[i].weight;

                if (draw >= 0)
                {
                    continue;
                }

                // Toutes minutées, y compris « assis ».
                //
                // La pose tenue convient au dressage, où un ordre doit durer, mais pas
                // ici : un chien assis n'est plus au repos, donc l'ambiance cessait de
                // le regarder et il restait assis jusqu'à ce qu'un autre système le fasse
                // marcher. Minutée, la pose retombe d'elle-même.
                _view.PlayAction(Actions[i].state);

                return;
            }
        }
    }
}
