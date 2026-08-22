using System;
using System.Collections.Generic;
using PensionRoyale.Arrivals;
using PensionRoyale.Dogs;
using PensionRoyale.Economy;
using PensionRoyale.Rooms;
using PensionRoyale.Shop;
using PensionRoyale.Stays;
using UnityEngine;

namespace PensionRoyale.Saves
{
    /// <summary>
    /// Contenu complet d'une partie. Ticket J1-19.
    ///
    /// Uniquement des données : aucune référence de scène, aucun ScriptableObject. Les
    /// chiens sont décrits par leur identifiant de race, pas par un lien vers l'asset,
    /// ce qui permet de renommer ou déplacer les races sans casser les sauvegardes.
    /// </summary>
    [Serializable]
    public class SaveGame
    {
        /// <summary>
        /// Version du format. À incrémenter dès qu'un champ change de sens, et à traiter
        /// dans <see cref="SaveMigrator"/>. Une sauvegarde sans version vaut 0.
        /// </summary>
        public const int CurrentVersion = 1;

        [SerializeField] private int version = CurrentVersion;
        [SerializeField] private long savedAtUtcTicks;

        [SerializeField, Tooltip("Horodatage de la dernière session ouverte, distinct de " +
                                 "SavedAtUtc : c'est lui qui sert de référence au gain hors " +
                                 "ligne, pas la date de la dernière écriture sur disque. " +
                                 "À zéro sur une sauvegarde d'avant ce champ : ComputeOfflineEarnings " +
                                 "traite ça comme une absence de session précédente, gain nul.")]
        private long lastSessionUtcTicks;

        [SerializeField] private int prestige;
        [SerializeField] private Wallet wallet = new Wallet(200);
        [SerializeField] private List<DogInstance> dogs = new List<DogInstance>();
        [SerializeField] private List<StayRecord> stays = new List<StayRecord>();
        [SerializeField] private List<RoomState> rooms = new List<RoomState>();
        [SerializeField] private DecorInventory inventory = new DecorInventory();
        [SerializeField] private ArrivalQueue queue = new ArrivalQueue();

        [SerializeField, Tooltip("Les chiens qui sont au jardin. Ils y restent, y compris " +
                                 "après avoir reposé le téléphone.")]
        private List<string> outdoorDogIds = new List<string>();

        [SerializeField, Tooltip("Les portées en cours. Une gestation dure des heures " +
                                 "réelles : elle doit survivre à la fermeture du jeu.")]
        private List<Breeding.Litter> litters = new List<Breeding.Litter>();

        [SerializeField, Tooltip("Le carnet de collection : races et robes déjà rencontrées. " +
                                 "Absent d'une sauvegarde antérieure à ce champ, auquel cas il " +
                                 "se recharge vide plutôt que de faire planter le chargement.")]
        private Dogs.BreedCodex codex = new Dogs.BreedCodex();

        public int Version
        {
            get => version;
            set => version = value;
        }

        public DateTime SavedAtUtc
        {
            get => new DateTime(savedAtUtcTicks, DateTimeKind.Utc);
            set => savedAtUtcTicks = value.Ticks;
        }

        /// <summary>
        /// Dernière fois qu'une session a démarré. Ticks à 0 = jamais enregistré (partie
        /// neuve, ou sauvegarde écrite avant l'ajout du champ) : à charge de l'appelant de
        /// ne rien rattraper dans ce cas, comme <see cref="Dogs.DogInstance.LastEvaluatedUtc"/>
        /// le fait déjà pour les besoins.
        /// </summary>
        public DateTime LastSessionUtc
        {
            get => new DateTime(lastSessionUtcTicks, DateTimeKind.Utc);
            set => lastSessionUtcTicks = value.Ticks;
        }

        public int Prestige
        {
            get => prestige;
            set => prestige = Mathf.Max(0, value);
        }

        public Wallet Wallet => wallet;
        public List<DogInstance> Dogs => dogs;
        public List<StayRecord> Stays => stays;
        public List<RoomState> Rooms => rooms;
        public DecorInventory Inventory => inventory;
        public ArrivalQueue Queue => queue;

        /// <summary>
        /// Les chiens sortis au jardin. C'est un état du chien, pas une position : la
        /// scène est reconstruite à chaque démarrage, donc le seul moyen de le retrouver
        /// dehors est de l'avoir écrit ici.
        /// </summary>
        public List<string> OutdoorDogIds => outdoorDogIds;

        /// <summary>Les portées en cours de gestation.</summary>
        public List<Breeding.Litter> Litters => litters;

        /// <summary>Le carnet de collection. Jamais null : une sauvegarde d'avant ce champ
        /// retombe sur l'instance créée par l'initialiseur ci-dessus.</summary>
        public Dogs.BreedCodex Codex => codex;

        public StayRecord FindStay(string dogId)
        {
            for (var i = 0; i < stays.Count; i++)
            {
                if (stays[i] != null && stays[i].DogId == dogId)
                {
                    return stays[i];
                }
            }

            return null;
        }
    }

    /// <summary>
    /// Mise à niveau des sauvegardes anciennes. Ticket J1-19.
    ///
    /// Chaque montée de version est une étape indépendante, appliquée dans l'ordre : on
    /// peut ainsi charger une partie de n'importe quelle version passée sans écrire un
    /// convertisseur par couple de versions.
    /// </summary>
    public static class SaveMigrator
    {
        public static bool Migrate(SaveGame save)
        {
            if (save == null)
            {
                return false;
            }

            var migrated = false;

            if (save.Version < 1)
            {
                // v0 → v1 : les sauvegardes d'avant l'ajout du champ de version n'avaient
                // ni prestige ni séjours. Les valeurs par défaut conviennent, il suffit
                // de marquer la version.
                save.Version = 1;
                migrated = true;
            }

            if (save.Version > SaveGame.CurrentVersion)
            {
                Debug.LogWarning($"[Save] Sauvegarde en version {save.Version}, plus récente " +
                                 $"que le jeu ({SaveGame.CurrentVersion}). Chargement tenté quand même.");
            }

            return migrated;
        }
    }
}
