using System;
using UnityEngine;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Vitesse de dégradation d'un besoin, exprimée en points de jauge perdus par heure.
    /// 1 = la jauge passe de pleine à vide en une heure.
    /// </summary>
    [Serializable]
    public struct NeedDecayRate
    {
        public NeedType need;

        [Range(0.01f, 2f)] public float perHour;
    }

    /// <summary>
    /// Réglages globaux des besoins. Ticket J1-06.
    ///
    /// Toutes les valeurs sont ici et pas dans le code : elles seront reprises au ticket
    /// J4-02, sur tableur, et il faut pouvoir les changer sans recompiler.
    /// </summary>
    [CreateAssetMenu(
        fileName = "NeedSettings",
        menuName = "Pension Royale/Réglages des besoins",
        order = 2)]
    public class NeedSettings : ScriptableObject
    {
        [SerializeField, Tooltip("Vitesse de base par besoin, avant modificateur de race.")]
        private NeedDecayRate[] rates =
        {
            new NeedDecayRate { need = NeedType.Cleanliness, perHour = 0.06f },
            new NeedDecayRate { need = NeedType.Hunger,      perHour = 0.14f },
            new NeedDecayRate { need = NeedType.Play,        perHour = 0.11f },
            new NeedDecayRate { need = NeedType.Grooming,    perHour = 0.04f }
        };

        [SerializeField, Range(0f, 0.5f), Tooltip(
            "Plancher absolu. Une jauge ne descend jamais en dessous, même après une " +
            "semaine d'absence : ce n'est pas un jeu qui punit de fermer l'application.")]
        private float floor = 0.2f;

        [SerializeField, Range(0f, 1f), Tooltip(
            "En dessous de ce seuil, la jauge passe au corail et le chien réclame.")]
        private float alertThreshold = 0.3f;

        [SerializeField, Tooltip(
            "Plafond de temps pris en compte d'un coup, en heures. Au-delà, l'absence " +
            "n'aggrave plus rien : c'est ce qui rend le retour après trois jours indolore.")]
        private float maxCatchUpHours = 12f;

        public float Floor => floor;
        public float AlertThreshold => alertThreshold;
        public float MaxCatchUpHours => maxCatchUpHours;

        public float GetBaseRate(NeedType need)
        {
            for (var i = 0; i < rates.Length; i++)
            {
                if (rates[i].need == need)
                {
                    return rates[i].perHour;
                }
            }

            Debug.LogWarning($"[{name}] Aucune vitesse définie pour {need}, 0,1/h par défaut.", this);
            return 0.1f;
        }
    }
}
