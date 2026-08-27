using System;
using System.Collections.Generic;
using UnityEngine;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Multiplicateur appliqué à la vitesse de chute d'un besoin pour une race donnée.
    /// Un husky vide son besoin de jeu bien plus vite qu'un shiba.
    /// </summary>
    [Serializable]
    public struct NeedModifier
    {
        public NeedType need;

        [Tooltip("1 = vitesse normale. 2 = le besoin se vide deux fois plus vite.")]
        [Range(0.25f, 3f)] public float decayMultiplier;
    }

    /// <summary>
    /// Tout ce qui définit une race. Ticket J1-03.
    ///
    /// Le pack Synty fournit les 18 races comme autant de maillages d'un même FBX sur un
    /// squelette unique (voir docs/DECISIONS.md, D-008). Une race est donc décrite ici par
    /// un prefab et ses matériaux de robe, pas par un rig ni des animations qui lui
    /// seraient propres : les 88 clips sont communs à tout le monde.
    ///
    /// Objectif de conception : ajouter une race ne doit demander aucune ligne de C#.
    /// </summary>
    [CreateAssetMenu(
        fileName = "Breed_",
        menuName = "Pension Royale/Race",
        order = 0)]
    public class BreedDefinition : ScriptableObject
    {
        [Header("Identité")]
        [SerializeField, Tooltip("Identifiant stable, jamais affiché. Ne plus le changer une fois des sauvegardes créées.")]
        private string breedId = "husky";

        [SerializeField, Tooltip("Nom affiché à la joueuse.")]
        private string displayName = "Husky sibérien";

        [SerializeField] private DogSize size = DogSize.Large;
        [SerializeField] private DogRarity rarity = DogRarity.Common;

        [Header("Apparence")]
        [SerializeField, Tooltip("Prefab Synty autonome de la race, par exemple SK_Dog_Husky_01. " +
                                 "Sert au décor et aux scènes de menu, pas au jeu.")]
        private GameObject modelPrefab;

        [SerializeField, Tooltip("Nom du maillage correspondant à l'intérieur de la coque SK_Dog_ALL_01, " +
                                 "par exemple SK_Animal_Dog_Husky_01. C'est celui-là que le pool active.")]
        private string meshObjectName = "SK_Animal_Dog_Husky_01";

        [SerializeField, Tooltip("Robes disponibles. La première sert de robe par défaut.")]
        private Material[] coatVariants = Array.Empty<Material>();

        [SerializeField, Tooltip("Nom de chaque robe, dans le même ordre que les matériaux ci-dessus. " +
                                  "Un index sans nom retombe sur « Robe N » plutôt que de planter l'affichage.")]
        private string[] coatNames = Array.Empty<string>();

        [Header("Comportement")]
        [SerializeField] private Temperament temperament = new Temperament(0.5f, 0.5f, 0.5f);

        [SerializeField, Tooltip("Nourriture préférée : bonus d'affinité quand on la sert. Vide = aucune.")]
        private string preferredFoodId = "";

        [SerializeField, Tooltip("Nourriture qui ne lui réussit pas : pénalité de satisfaction. Vide = aucune.")]
        private string forbiddenFoodId = "";

        [SerializeField, Tooltip("Besoins qui se vident plus ou moins vite que la normale pour cette race.")]
        private NeedModifier[] needModifiers = Array.Empty<NeedModifier>();

        [Header("Économie")]
        [SerializeField, Tooltip("Pièces versées pour un séjour d'une journée à satisfaction pleine, avant multiplicateur de prestige.")]
        private int baseDailyFee = 40;

        [SerializeField, Tooltip("Palier de prestige à partir duquel la race apparaît dans la file d'attente.")]
        private int prestigeRequired;

        [Header("Dex")]
        [SerializeField, TextArea(3, 6)] private string dexEntry;

        [Header("Accessoires")]
        [SerializeField, Tooltip("Vide dans presque tous les cas : la fin du nom des gilets " +
                                 "se déduit du maillage (« Famille_01 »). À remplir seulement " +
                                 "quand le pack s'écarte de ce motif pour cette race — mesuré " +
                                 "une fois sur le berger allemand, dont les gilets s'appellent " +
                                 "« Shepherd_02 » et pas « GermanShepherd_01 ». Voir AccessoryTests, " +
                                 "qui confronte chaque race réelle du projet à la coque.")]
        private string accessoryVestSuffixOverride = "";

        public string BreedId => breedId;
        public string DisplayName => displayName;
        public DogSize Size => size;
        public DogRarity Rarity => rarity;
        public GameObject ModelPrefab => modelPrefab;
        public string MeshObjectName => meshObjectName;

        /// <summary>
        /// Nom de famille de la race dans les noms d'accessoires du pack, par exemple
        /// « GoldenRetriever » pour `SK_Animal_Dog_GoldenRetriever_01`.
        ///
        /// Déduit du maillage plutôt que saisi à part : c'est la même valeur, et un champ
        /// de plus à remplir sur chaque race serait un champ de plus à oublier. Les gilets
        /// s'appellent `SK_Chr_Attach_Vest_{Type}_{Famille}_01` et sont cousus sur un corps
        /// précis, d'où le besoin.
        /// </summary>
        public string AccessoryFamily
        {
            get
            {
                if (string.IsNullOrEmpty(meshObjectName))
                {
                    return string.Empty;
                }

                var parts = meshObjectName.Split('_');
                return parts.Length >= 4 ? parts[3] : string.Empty;
            }
        }

        /// <summary>
        /// La fin du nom d'un gilet pour cette race, après le type
        /// (`SK_Chr_Attach_Vest_{Type}_`) : normalement <see cref="AccessoryFamily"/> suivi
        /// de « _01 », sauf override explicite pour les races où le pack ne suit pas ce
        /// motif. Vide si la race n'a pas de famille du tout.
        /// </summary>
        public string AccessoryVestSuffix
        {
            get
            {
                if (!string.IsNullOrEmpty(accessoryVestSuffixOverride))
                {
                    return accessoryVestSuffixOverride;
                }

                var family = AccessoryFamily;
                return string.IsNullOrEmpty(family) ? string.Empty : $"{family}_01";
            }
        }

        public IReadOnlyList<Material> CoatVariants => coatVariants;
        public IReadOnlyList<string> CoatNames => coatNames;
        public Temperament Temperament => temperament;
        public string PreferredFoodId => preferredFoodId;
        public string ForbiddenFoodId => forbiddenFoodId;
        public int BaseDailyFee => baseDailyFee;
        public int PrestigeRequired => prestigeRequired;
        public string DexEntry => dexEntry;

        /// <summary>
        /// Multiplicateur de dégradation pour un besoin. Renvoie 1 si la race n'a pas
        /// de particularité sur ce besoin.
        /// </summary>
        public float GetDecayMultiplier(NeedType need)
        {
            for (var i = 0; i < needModifiers.Length; i++)
            {
                if (needModifiers[i].need == need)
                {
                    return needModifiers[i].decayMultiplier;
                }
            }

            return 1f;
        }

        /// <summary>
        /// Robe correspondant à l'index donné, ramené dans les bornes. Renvoie null si la
        /// race n'a aucune robe renseignée, ce qui est une erreur de données et non un cas
        /// de jeu normal.
        /// </summary>
        public Material GetCoat(int index)
        {
            if (coatVariants.Length == 0)
            {
                return null;
            }

            return coatVariants[Mathf.Abs(index) % coatVariants.Length];
        }

        /// <summary>
        /// Nom affiché de la robe à l'index donné. Repli explicite sur « Robe N » (index
        /// affiché à partir de 1) si la race ne déclare pas de nom à cet index : une race
        /// mal renseignée doit rester lisible à l'écran, pas planter ni afficher une case
        /// vide.
        /// </summary>
        public string GetCoatName(int index)
        {
            var fallback = $"Robe {index + 1}";

            if (coatNames == null || index < 0 || index >= coatNames.Length)
            {
                return fallback;
            }

            var name = coatNames[index];
            return string.IsNullOrWhiteSpace(name) ? fallback : name;
        }

        /// <summary>
        /// Échelle appliquée au modèle. Tous les chiens Synty partagent le même squelette,
        /// c'est l'échelle qui distingue un shiba d'un husky à l'écran.
        /// </summary>
        public float GetScale()
        {
            switch (size)
            {
                case DogSize.Small:  return 0.75f;
                case DogSize.Large:  return 1.15f;
                default:             return 1f;
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(breedId))
            {
                Debug.LogWarning($"[{name}] breedId est vide, la race sera introuvable en base.", this);
            }

            if (coatNames != null && coatVariants != null && coatNames.Length != coatVariants.Length)
            {
                Debug.LogWarning($"[{name}] {coatVariants.Length} robe(s) mais {coatNames.Length} nom(s) : " +
                                  "les manquantes s'afficheront en « Robe N ».", this);
            }

            if (baseDailyFee < 1)
            {
                baseDailyFee = 1;
            }
        }
#endif
    }
}
