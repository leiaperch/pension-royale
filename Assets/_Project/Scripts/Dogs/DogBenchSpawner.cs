using UnityEngine;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Banc d'essai du ticket J1-04 : remplit la scène de chiens issus du pool pour
    /// vérifier le critère de performance. Ce n'est pas du code de jeu, il ne doit
    /// jamais finir dans une scène jouable.
    /// </summary>
    public class DogBenchSpawner : MonoBehaviour
    {
        [SerializeField] private DogPool pool;
        [SerializeField] private BreedDatabase breeds;

        [SerializeField, Tooltip("Plafond du GDD §7.2 : 8 chiens visibles simultanément.")]
        private int count = 8;

        [SerializeField] private float spacing = 2.6f;
        [SerializeField] private int perRow = 4;

        private void Start()
        {
            if (pool == null || breeds == null || breeds.Count == 0)
            {
                Debug.LogError($"[{name}] Pool ou catalogue manquant.", this);
                return;
            }

            for (var i = 0; i < count; i++)
            {
                var breed = breeds.All[i % breeds.Count];

                // Le catalogue peut compter moins de races que de chiens à afficher :
                // au-delà, on fait varier la robe pour que les chiens restent
                // distinguables à l'œil.
                var instance = new DogInstance(breed, $"Essai {i + 1}", i / breeds.Count, DogStatus.Guest);

                var column = i % perRow;
                var row = i / perRow;
                var position = new Vector3(
                    (column - (perRow - 1) * 0.5f) * spacing,
                    0f,
                    row * spacing * 1.5f);

                pool.Get(instance, breed, position, Quaternion.Euler(0f, 180f, 0f));
            }

            Debug.Log($"[Banc] {count} chiens sortis du pool. " +
                      $"Réserve restante : {pool.AvailableCount}, en service : {pool.InUseCount}.");
        }
    }
}
