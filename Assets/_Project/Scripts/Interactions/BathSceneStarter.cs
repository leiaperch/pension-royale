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

            if (!breeds.TryGet(breedId, out var breed))
            {
                breed = breeds.All[0];
            }

            var instance = new DogInstance(breed, "Ravioli", 0, DogStatus.Guest);
            instance.SetNeed(NeedType.Cleanliness, startCleanliness);

            dog.Bind(instance, breed);
            bath.CleanlinessChanged += OnCleanlinessChanged;
            bath.Finished += OnFinished;
            bath.Begin();

            Debug.Log($"[Bain] {instance.DisplayName} ({breed.DisplayName}) entre dans le bain " +
                      $"à {startCleanliness:P0} de propreté, {bath.Progress.Count} taches.");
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
