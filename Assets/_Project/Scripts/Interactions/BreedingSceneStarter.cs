using System.Collections.Generic;
using PensionRoyale.Breeding;
using PensionRoyale.Dogs;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PensionRoyale.Interactions
{
    /// <summary>
    /// Le pivot de la scène d'élevage : il reçoit la partie par
    /// <see cref="BreedingHandoff"/>, montre les deux parents choisis sur leurs coussins,
    /// et rapporte le couple à la pension. Même rôle que
    /// <see cref="BathSceneStarter"/> pour le bain.
    ///
    /// Toutes les règles restent où elles sont écrites : cette classe ne décide de rien,
    /// elle relaie <see cref="PensionGame.CanPair"/> et <see cref="BreedingRules.Explain"/>.
    /// </summary>
    public class BreedingSceneStarter : MonoBehaviour
    {
        [SerializeField] private BreedDatabase breeds;

        [SerializeField, Tooltip("Les deux coussins, dans l'ordre des emplacements de l'écran.")]
        private DogView[] stands = new DogView[2];

        /// <summary>La partie, ou null si la scène a été ouverte directement.</summary>
        public PensionGame Game => BreedingHandoff.Game;

        public bool HasGame => BreedingHandoff.IsPending;

        private void Start()
        {
            // Les coussins sont vides tant qu'aucun parent n'est choisi. La coque du chien
            // allume ses 118 maillages tant que Bind n'a pas tourné : la laisser visible
            // donnerait deux monstres couverts d'armures au milieu de la pièce.
            for (var i = 0; i < stands.Length; i++)
            {
                if (stands[i] != null)
                {
                    stands[i].gameObject.SetActive(false);
                }
            }

            if (!HasGame)
            {
                Debug.LogWarning("[Élevage] Scène ouverte sans partie : la station n'a " +
                                 "aucun chien à proposer. Passer par la pension.");
            }
        }

        /// <summary>Les chiens qu'on peut accoupler : les résidents, et eux seuls.</summary>
        public IEnumerable<DogInstance> Residents()
        {
            if (!HasGame)
            {
                yield break;
            }

            var dogs = Game.Save.Dogs;

            for (var i = 0; i < dogs.Count; i++)
            {
                if (dogs[i].Status == DogStatus.Resident)
                {
                    yield return dogs[i];
                }
            }
        }

        public DogInstance Find(string dogId) => HasGame ? Game.FindDog(dogId) : null;

        /// <summary>
        /// La race d'un chien, ou null si elle manque au catalogue. C'est elle qui porte le
        /// tempérament et la liste des robes, dont la station a besoin pour annoncer les
        /// chances d'une portée.
        /// </summary>
        public BreedDefinition BreedOf(DogInstance dog)
        {
            if (dog == null || breeds == null)
            {
                return null;
            }

            return breeds.TryGet(dog.BreedId, out var breed) ? breed : null;
        }

        public string BreedName(DogInstance dog)
        {
            var breed = BreedOf(dog);
            return breed != null ? breed.DisplayName : dog != null ? dog.BreedId : "—";
        }

        public PairingResult CanPair(string a, string b) =>
            HasGame ? Game.CanPair(a, b) : PairingResult.MemeChien;

        public bool IsExpecting(string dogId) => HasGame && Game.IsExpecting(dogId);

        public IReadOnlyList<Litter> Litters =>
            HasGame ? (IReadOnlyList<Litter>)Game.Save.Litters : System.Array.Empty<Litter>();

        /// <summary>
        /// Met (ou retire) un chien sur un coussin. C'est tout l'intérêt d'avoir une scène
        /// à part : on choisit un couple en **regardant les deux chiens**, pas deux noms
        /// écrits dans une liste.
        /// </summary>
        public void ShowParent(int slot, DogInstance dog)
        {
            if (slot < 0 || slot >= stands.Length || stands[slot] == null)
            {
                return;
            }

            var view = stands[slot];

            if (dog == null)
            {
                view.gameObject.SetActive(false);
                return;
            }

            if (breeds == null || !breeds.TryGet(dog.BreedId, out var breed))
            {
                return;
            }

            view.gameObject.SetActive(true);
            view.Bind(dog, breed);
        }

        /// <summary>
        /// Retient le couple et rentre. La portée est engagée par la pension, qui seule
        /// tient l'horloge et le fichier de sauvegarde : l'engager ici la perdrait au
        /// chargement de la scène suivante.
        /// </summary>
        public void EngageAndReturn(string motherId, string fatherId)
        {
            if (!HasGame || CanPair(motherId, fatherId) != PairingResult.Ok)
            {
                return;
            }

            BreedingHandoff.Engage(motherId, fatherId);
            SceneManager.LoadScene(BreedingHandoff.PensionScene);
        }

        /// <summary>
        /// Rentre sans rien engager. Le bain a été un cul-de-sac pendant des jours faute
        /// d'une sortie : celle-ci existe dès la première image, et ne dépend d'aucun état.
        /// </summary>
        public void ReturnToPension()
        {
            BreedingHandoff.Consume(out _, out _);
            SceneManager.LoadScene(BreedingHandoff.PensionScene);
        }
    }
}
