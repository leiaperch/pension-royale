using PensionRoyale.Dogs;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PensionRoyale.Agility
{
    /// <summary>
    /// Met le chien sur la ligne de départ et rend le résultat à la pension.
    ///
    /// Deux entrées, comme au bain : la pension envoie un chien précis, ou l'on ouvre la
    /// scène toute seule pour la mettre au point. Dans le second cas les valeurs de
    /// l'inspecteur servent de secours, et rien n'est renvoyé à personne.
    /// </summary>
    public class AgilitySceneStarter : MonoBehaviour
    {
        [SerializeField] private AgilityController course;
        [SerializeField] private DogView dog;
        [SerializeField] private BreedDatabase breeds;

        [SerializeField, Tooltip("Race courue quand on ouvre la scène directement.")]
        private string breedId = "border";

        [SerializeField, Range(0f, 1f), Tooltip("Énergie de secours. Elle décide de l'allure.")]
        private float energy = 1f;

        private void Start()
        {
            if (course == null || dog == null || breeds == null || breeds.Count == 0)
            {
                Debug.LogError($"[{name}] Références manquantes.", this);
                return;
            }

            var wantedBreed = AgilityHandoff.IsPending ? AgilityHandoff.BreedId : breedId;
            var wantedName = AgilityHandoff.IsPending ? AgilityHandoff.DogName : "Ravioli";
            var wantedCoat = AgilityHandoff.IsPending ? AgilityHandoff.CoatIndex : 0;
            var start = AgilityHandoff.IsPending ? AgilityHandoff.Energy : energy;

            if (!breeds.TryGet(wantedBreed, out var breed))
            {
                breed = breeds.All[0];
            }

            var instance = new DogInstance(breed, wantedName, wantedCoat, DogStatus.Guest);
            dog.Bind(instance, breed);

            course.Begin(start);

            Debug.Log($"[Agility] {instance.DisplayName} ({breed.DisplayName}) s'élance, " +
                      $"énergie {start:P0}, {course.Run?.ObstacleCount} obstacles sur " +
                      $"{course.Run?.Length:0.0} m.");
        }

        /// <summary>
        /// Abandon en cours de parcours. Ce qui est franchi reste acquis, comme au bain :
        /// une joueuse qui quitte après cinq obstacles réussis garde son bronze. Punir
        /// l'abandon obligerait à finir un parcours mal parti, ce qui n'amuse personne.
        /// </summary>
        public void AbortAndReturn()
        {
            if (course != null)
            {
                course.Abort();
            }

            ReturnToPension();
        }

        public void ReturnToPension()
        {
            if (!AgilityHandoff.IsPending)
            {
                // Scène ouverte toute seule : il n'y a pas de pension derrière, et la
                // charger enverrait la mise au point dans une partie vide.
                Debug.Log("[Agility] Aucun retour attendu : scène ouverte hors partie.");
                return;
            }

            var run = course != null ? course.Run : null;

            AgilityHandoff.Complete(
                run != null ? run.Score : 0,
                run != null ? run.Medal : AgilityMedal.Aucune,
                run != null ? run.Tickets : 0);

            SceneManager.LoadScene(AgilityHandoff.PensionScene);
        }
    }
}
