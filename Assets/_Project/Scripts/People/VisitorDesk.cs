using PensionRoyale.Dogs;
using UnityEngine;

namespace PensionRoyale.People
{
    /// <summary>
    /// Fait venir les clients à l'accueil. Ticket J1-13, critère « le chien arrive
    /// accompagné de son maître ».
    ///
    /// Le maître entre par la porte, traverse l'accueil avec son chien, attend au
    /// comptoir, et repart une fois le chien confié ou refusé. C'est ce qui donne au
    /// séjour un poids qu'une fiche apparaissant seule n'a pas : on voit quelqu'un
    /// confier son animal, puis s'en aller sans lui.
    ///
    /// Le personnage et la robe sont tirés de l'identifiant du candidat, donc stables :
    /// le même client revient identique après une sauvegarde ou un rechargement.
    /// </summary>
    public class VisitorDesk : MonoBehaviour
    {
        [SerializeField] private PensionRunner runner;
        [SerializeField] private BreedDatabase breeds;
        [SerializeField] private DogPool pool;
        [SerializeField] private GameObject humanPrefab;

        [SerializeField, Tooltip("La porte : point d'entrée et de sortie.")]
        private Transform entrance;

        [SerializeField, Tooltip("Où le client se tient pour parler à l'accueil.")]
        private Transform counter;

        private HumanView _human;
        private HumanAgent _agent;
        private DogView _dog;
        private string _servedCandidateId;
        private bool _leaving;

        private void OnEnable()
        {
            if (runner != null)
            {
                runner.Changed += Refresh;
            }
        }

        private void OnDisable()
        {
            if (runner != null)
            {
                runner.Changed -= Refresh;
            }
        }

        private void Start() => Refresh();

        private void Update()
        {
            // La file se remplit toute seule avec le temps, sans passer par une action de
            // la joueuse : il faut donc regarder, pas seulement écouter les changements.
            if (_servedCandidateId == null && !_leaving)
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            if (runner == null || runner.Game == null || humanPrefab == null)
            {
                return;
            }

            var candidates = runner.Game.Queue.Candidates;
            var head = candidates.Count > 0 ? candidates[0] : null;

            // Le client servi a disparu de la file : accepté ou refusé, il s'en va.
            if (_servedCandidateId != null && runner.Game.Queue.Find(_servedCandidateId) == null)
            {
                Leave();
            }

            if (head == null || _servedCandidateId != null || _leaving)
            {
                return;
            }

            Welcome(head);
        }

        private void Welcome(Arrivals.ArrivalCandidate candidate)
        {
            if (entrance == null || counter == null)
            {
                Debug.LogWarning("[Accueil] Porte ou comptoir non renseigné : aucun client ne peut entrer.");
                return;
            }

            _servedCandidateId = candidate.CandidateId;

            var seed = Mathf.Abs(candidate.CandidateId.GetHashCode());

            var instance = Instantiate(humanPrefab, entrance.position, entrance.rotation, transform);
            _human = instance.GetComponent<HumanView>();
            _agent = instance.GetComponent<HumanAgent>();
            _human.Bind(seed % HumanView.MeshNames.Length);

            // Le chien marche à côté de son maître, pas dedans.
            var beside = counter.position + counter.right * 0.7f;
            _agent.GoTo(counter.position);
            ShowDog(candidate, entrance.position + entrance.right * 0.7f, beside);
        }

        /// <summary>
        /// Le chien du candidat, avant même qu'il soit accepté. On fabrique une fiche
        /// jetable : le vrai chien naîtra à l'acceptation, avec son propre identifiant.
        /// Lier l'aperçu à la vraie fiche obligerait à créer un chien qu'on peut refuser.
        /// </summary>
        private void ShowDog(Arrivals.ArrivalCandidate candidate, Vector3 from, Vector3 to)
        {
            if (pool == null || breeds == null || !breeds.TryGet(candidate.BreedId, out var breed))
            {
                return;
            }

            var preview = new DogInstance(breed, candidate.DogName, candidate.CoatIndex, DogStatus.Guest);
            _dog = pool.Get(preview, breed, from, entrance.rotation);

            if (_dog == null)
            {
                return;
            }

            var agent = _dog.GetComponent<Interactions.DogAgent>();

            if (agent != null)
            {
                agent.GoTo(to);
            }
        }

        private void Leave()
        {
            _servedCandidateId = null;
            _leaving = true;

            // Le chien accepté est repris en main par le runner, qui le fait apparaître
            // dans sa chambre : celui-ci n'est qu'un aperçu, il disparaît dans tous les cas.
            if (_dog != null)
            {
                pool.Release(_dog);
                _dog = null;
            }

            if (_agent == null || entrance == null)
            {
                Dismiss();
                return;
            }

            _agent.GoTo(entrance.position, Dismiss);
        }

        private void Dismiss()
        {
            if (_human != null)
            {
                Destroy(_human.gameObject);
            }

            _human = null;
            _agent = null;
            _leaving = false;
        }
    }
}
