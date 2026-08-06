using System;
using PensionRoyale.Dogs;
using UnityEngine;

namespace PensionRoyale.Shop
{
    public enum DecorCategory
    {
        Couchage,
        Mobilier,
        Sol,
        Mur,
        Plante,
        Eclairage,
        Divers
    }

    /// <summary>
    /// Comment un objet s'obtient. Les décos rares ne s'achètent pas : elles tombent en
    /// récompense de séjour parfait ou de concours (GDD §4.5). Sans cette distinction,
    /// il suffirait d'attendre d'avoir assez de pièces pour tout avoir.
    /// </summary>
    public enum DecorSource
    {
        Boutique,
        RecompenseSejourParfait,
        RecompenseConcours
    }

    /// <summary>Un objet de décoration. Ticket J1-17.</summary>
    [CreateAssetMenu(
        fileName = "Decor_",
        menuName = "Pension Royale/Décoration",
        order = 6)]
    public class DecorItem : ScriptableObject
    {
        [SerializeField] private string itemId = "panier_moelleux";
        [SerializeField] private string displayName = "Panier moelleux";
        [SerializeField] private DecorCategory category = DecorCategory.Couchage;
        [SerializeField] private DecorSource source = DecorSource.Boutique;

        [SerializeField, Tooltip("Prefab Synty posé dans la chambre.")]
        private GameObject prefab;

        [SerializeField, Tooltip("Prix en pièces. Ignoré pour un objet de récompense.")]
        private int price = 100;

        [SerializeField] private int prestigeRequired;

        [SerializeField, Tooltip("Points de prestige apportés une fois l'objet posé.")]
        private int prestigeValue = 1;

        [SerializeField, Tooltip("Ralentit la dégradation d'un besoin dans la chambre où " +
                                 "l'objet est posé. Un multiplicateur sous 1 est un bonus.")]
        private NeedModifier[] comfort = Array.Empty<NeedModifier>();

        [SerializeField] private DogRarity rarity = DogRarity.Common;

        public string ItemId => itemId;
        public string DisplayName => displayName;
        public DecorCategory Category => category;
        public DecorSource Source => source;
        public GameObject Prefab => prefab;
        public int Price => price;
        public int PrestigeRequired => prestigeRequired;
        public int PrestigeValue => prestigeValue;
        public NeedModifier[] Comfort => comfort;
        public DogRarity Rarity => rarity;

        public bool IsPurchasable => source == DecorSource.Boutique;

        public float GetComfortMultiplier(NeedType need)
        {
            for (var i = 0; i < comfort.Length; i++)
            {
                if (comfort[i].need == need)
                {
                    return comfort[i].decayMultiplier;
                }
            }

            return 1f;
        }
    }
}
