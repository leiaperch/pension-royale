using System;
using UnityEngine;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Effets particuliers d'un trait, au-delà des simples vitesses de besoin.
    /// Combinables : un chien peut arriver convalescent **et** craintif.
    /// </summary>
    [Flags]
    public enum TraitEffect
    {
        None = 0,

        /// <summary>Refuse le bain lors de son premier séjour.</summary>
        RefusesFirstBath = 1 << 0,

        /// <summary>Arrive avec sa collerette de vétérinaire, voir GDD §4.5bis.</summary>
        Convalescent = 1 << 1,

        /// <summary>Hurle quand son besoin de jeu tombe bas.</summary>
        Vocal = 1 << 2,

        /// <summary>Ne supporte pas d'être seul en chambre.</summary>
        HatesSolitude = 1 << 3,

        /// <summary>Adore l'eau : le bain rapporte de l'affinité au lieu d'en coûter.</summary>
        LovesWater = 1 << 4
    }

    /// <summary>
    /// Un trait de caractère, sous forme de données pures. Ticket J1-08.
    ///
    /// Pourquoi une classe simple plutôt qu'un ScriptableObject : la composition d'un
    /// background est du calcul, et on veut pouvoir la tester sans créer d'assets. Le
    /// ScriptableObject <see cref="DogTrait"/> ne fait qu'envelopper cette structure.
    /// </summary>
    [Serializable]
    public class TraitData
    {
        [SerializeField] private string id = "craintif";

        [SerializeField, TextArea(2, 4), Tooltip(
            "Morceau de phrase, sans majuscule ni point final : le composeur assemble.")]
        private string fragment = "il sursaute au moindre bruit";

        [SerializeField, Tooltip("Étiquettes portées par ce trait.")]
        private string[] tags = Array.Empty<string>();

        [SerializeField, Tooltip("Étiquettes incompatibles. Un chien ne peut pas être " +
                                 "à la fois « pile électrique » et « pantouflard ».")]
        private string[] conflictsWith = Array.Empty<string>();

        [SerializeField] private NeedModifier[] needModifiers = Array.Empty<NeedModifier>();
        [SerializeField] private TraitEffect effects = TraitEffect.None;

        [SerializeField, Range(0.1f, 5f), Tooltip("Poids de tirage. 1 = fréquence normale.")]
        private float weight = 1f;

        public TraitData() { }

        public TraitData(string id, string fragment, string[] tags, string[] conflictsWith,
            NeedModifier[] needModifiers, TraitEffect effects, float weight = 1f)
        {
            this.id = id;
            this.fragment = fragment;
            this.tags = tags ?? Array.Empty<string>();
            this.conflictsWith = conflictsWith ?? Array.Empty<string>();
            this.needModifiers = needModifiers ?? Array.Empty<NeedModifier>();
            this.effects = effects;
            this.weight = weight;
        }

        public string Id => id;
        public string Fragment => fragment;
        public string[] Tags => tags;
        public string[] ConflictsWith => conflictsWith;
        public NeedModifier[] NeedModifiers => needModifiers;
        public TraitEffect Effects => effects;
        public float Weight => weight;

        /// <summary>
        /// Deux traits sont incompatibles dès que l'un rejette une étiquette de l'autre.
        /// La relation est traitée comme symétrique : il suffit de la déclarer d'un côté.
        /// </summary>
        public bool ConflictsWithTrait(TraitData other)
        {
            if (other == null || other == this || other.id == id)
            {
                return true;
            }

            return RejectsAnyTagOf(this, other) || RejectsAnyTagOf(other, this);
        }

        private static bool RejectsAnyTagOf(TraitData rejecting, TraitData carrier)
        {
            for (var i = 0; i < rejecting.conflictsWith.Length; i++)
            {
                for (var j = 0; j < carrier.tags.Length; j++)
                {
                    if (rejecting.conflictsWith[i] == carrier.tags[j])
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    /// <summary>Enveloppe ScriptableObject, pour éditer les traits dans l'inspecteur.</summary>
    [CreateAssetMenu(fileName = "Trait_", menuName = "Pension Royale/Trait", order = 3)]
    public class DogTrait : ScriptableObject
    {
        [SerializeField] private TraitData data = new TraitData();
        public TraitData Data => data;
    }
}
