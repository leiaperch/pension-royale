using UnityEngine;
using PensionRoyale.Dogs;

namespace PensionRoyale.Shop
{
    /// <summary>
    /// Emplacement d'un accessoire. Un seul objet par emplacement : on ne porte pas deux
    /// gilets, et acheter un nouveau collier remplace l'ancien.
    /// </summary>
    public enum AccessorySlot
    {
        Tete,
        Corps
    }

    /// <summary>
    /// Un accessoire à porter, vendu par la boutique. Ticket J1-17.
    ///
    /// Rien n'est modélisé ni instancié : la coque du chien porte déjà **90 maillages**
    /// d'accessoires sous le même squelette, mesurés sur `Dog.prefab`. Vendre un gilet
    /// revient donc à allumer le bon maillage, comme changer de race revient à allumer le
    /// bon corps. C'est aussi pour ça qu'un accessoire ne coûte ni chargement ni draw call
    /// supplémentaire une fois éteint.
    ///
    /// Le nom du maillage se reconstruit à partir d'un motif, parce que le pack décline
    /// ses accessoires différemment selon l'emplacement :
    ///   corps → `SK_Chr_Attach_Vest_{Type}_{Race}_01`, un maillage par race, puisqu'il est
    ///           cousu sur ce corps-là ;
    ///   tête  → `SK_Chr_Attach_Head_{Type}_{Taille}_01`, où la taille vaut Small, Medium
    ///           ou Large — la tête, elle, ne dépend pas de la race.
    /// </summary>
    [CreateAssetMenu(fileName = "Accessoire_", menuName = "Pension Royale/Accessoire", order = 5)]
    public class DogAccessory : ScriptableObject
    {
        [SerializeField] private string accessoryId = "gilet_secours";
        [SerializeField] private string displayName = "Gilet de secours";
        [SerializeField] private AccessorySlot slot = AccessorySlot.Corps;

        [SerializeField, Tooltip("Le type, tel qu'il apparaît dans le nom du maillage : " +
                                 "Rescue, Police, HighVis, Military, Saddle, War pour le " +
                                 "corps ; Goggles, Muzzle, Straps, GasMask pour la tête.")]
        private string meshType = "Rescue";

        [SerializeField, Min(0)] private int price = 60;
        [SerializeField, Min(0), Tooltip("Sans effet aujourd'hui : le prestige ne vient " +
                                         "que des décorations posées dans les pièces. " +
                                         "Gardé pour le jour où les accessoires compteront, " +
                                         "mais l'écran ne l'annonce plus — il promettait " +
                                         "des points qui n'arrivaient jamais.")]
        private int prestigeValue = 1;

        [SerializeField, Tooltip("Affinité gagnée en le posant sur un chien. Un accessoire " +
                                 "n'a pas d'effet sur les besoins : il fait plaisir, c'est tout.")]
        private float affinityBonus = 0.05f;

        public string AccessoryId => accessoryId;
        public string DisplayName => displayName;
        public AccessorySlot Slot => slot;
        public int Price => price;
        public int PrestigeValue => prestigeValue;
        public float AffinityBonus => affinityBonus;

        /// <summary>
        /// Nom du maillage à allumer pour ce chien précis. Renvoie une chaîne vide si la
        /// race n'est pas déclinée, ce qui arrive : le pack ne couvre pas toutes les races
        /// pour tous les gilets.
        /// </summary>
        public string ResolveMeshName(BreedDefinition breed)
        {
            if (breed == null || string.IsNullOrEmpty(meshType))
            {
                return string.Empty;
            }

            if (slot == AccessorySlot.Tete)
            {
                return $"SK_Chr_Attach_Head_{meshType}_{ResolveSize(breed.Size)}_01";
            }

            // La fin du nom (famille + suffixe) vient de la race : la plupart suivent le
            // motif « Famille_01 », et une race peut la redéfinir quand le pack s'en
            // écarte (voir BreedDefinition.AccessoryVestSuffix, mesuré sur le berger
            // allemand, dont les gilets s'appellent « Shepherd_02 »).
            var suffix = breed.AccessoryVestSuffix;
            return string.IsNullOrEmpty(suffix)
                ? string.Empty
                : $"SK_Chr_Attach_Vest_{meshType}_{suffix}";
        }

        /// <summary>
        /// Les accessoires de tête n'existent qu'en trois tailles, pas par race : on
        /// rabat donc la taille du chien dessus.
        /// </summary>
        private static string ResolveSize(DogSize size)
        {
            switch (size)
            {
                case DogSize.Small: return "Small";
                case DogSize.Large: return "Large";
                default:            return "Medium";
            }
        }
    }
}
