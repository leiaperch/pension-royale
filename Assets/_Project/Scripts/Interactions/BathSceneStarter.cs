using PensionRoyale.Dogs;
using UnityEngine;

namespace PensionRoyale.Interactions
{
    /// <summary>
    /// Met un chien sale dans la baignoire et lance le bain. Scène de vérification du
    /// ticket J1-09, pas du code de jeu : la vraie entrée en bain viendra de la chambre.
    /// </summary>
    public class BathSceneStarter : MonoBehaviour
    {
        [SerializeField] private BathController bath;
        [SerializeField] private DogView dog;
        [SerializeField] private BreedDatabase breeds;

        [SerializeField, Tooltip("Race testée. Vide = la première du catalogue.")]
        private string breedId = "husky";

        [SerializeField, Range(0f, 1f), Tooltip("Propreté de départ. Plus c'est bas, plus il y a de taches.")]
        private float startCleanliness = 0.15f;

        private void Start()
        {
            if (bath == null || dog == null || breeds == null || breeds.Count == 0)
            {
                Debug.LogError($"[{name}] Références manquantes.", this);
                return;
            }

            // Deux entrées possibles : la pension envoie un chien précis, ou l'on ouvre la
            // scène directement pour la mettre au point. Les valeurs de l'inspecteur
            // servent alors de secours, elles ne pilotent plus le jeu.
            var wantedBreed = BathHandoff.IsPending ? BathHandoff.BreedId : breedId;
            var wantedName = BathHandoff.IsPending ? BathHandoff.DogName : "Ravioli";
            var wantedCoat = BathHandoff.IsPending ? BathHandoff.CoatIndex : 0;
            var start = BathHandoff.IsPending ? BathHandoff.StartCleanliness : startCleanliness;

            if (!breeds.TryGet(wantedBreed, out var breed))
            {
                breed = breeds.All[0];
            }

            var instance = new DogInstance(breed, wantedName, wantedCoat, DogStatus.Guest);
            instance.SetNeed(NeedType.Cleanliness, start);

            dog.Bind(instance, breed);
            bath.CleanlinessChanged += OnCleanlinessChanged;
            bath.Finished += OnFinished;
            bath.Begin();

            Debug.Log($"[Bain] {instance.DisplayName} ({breed.DisplayName}) entre dans le bain " +
                      $"à {start:P0} de propreté, {bath.Progress.Count} taches.");
        }

        /// <summary>
        /// Sortie manuelle en cours de bain (bouton « Revenir » de <see cref="PensionRoyale.UI.BathUI"/>).
        /// Passe par <see cref="BathController.Abort"/> puis par le même retour que la fin
        /// normale : la propreté est déjà écrite dans <see cref="Dogs.DogInstance"/> à
        /// chaque frottement, Abort() n'a donc rien à annuler.
        /// </summary>
        public void AbortAndReturn()
        {
            if (bath != null)
            {
                bath.Abort();
            }

            ReturnToPension();
        }

        /// <summary>
        /// Revient à la pension en emportant ce qui a été frotté. Sortir avant la fin
        /// n'annule rien : le progrès est acquis, comme le veut le ticket J1-09.
        /// </summary>
        public void ReturnToPension()
        {
            if (!BathHandoff.IsPending)
            {
                return;
            }

            BathHandoff.Complete(bath != null && bath.Progress != null
                ? bath.Progress.Cleanliness
                : BathHandoff.StartCleanliness);

            UnityEngine.SceneManagement.SceneManager.LoadScene(BathHandoff.PensionScene);
        }

        private void OnCleanlinessChanged(float value)
        {
            // Trace volontairement peu bavarde : un point tous les dix pour cent.
            if (Mathf.Abs(value * 10f - Mathf.Round(value * 10f)) < 0.01f)
            {
                Debug.Log($"[Bain] Propreté : {value:P0}");
            }
        }

        private void OnFinished()
        {
            Debug.Log("[Bain] Terminé, le chien est propre.");
            ReturnToPension();
        }

        private void OnDestroy()
        {
            if (bath != null)
            {
                bath.CleanlinessChanged -= OnCleanlinessChanged;
                bath.Finished -= OnFinished;
            }
        }
    }
}
