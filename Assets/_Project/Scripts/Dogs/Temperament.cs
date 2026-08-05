using System;
using UnityEngine;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Tempérament sur trois axes, chacun entre 0 et 1. Voir GDD §4.2.
    /// Sert dès le jalon 1 à colorer le comportement d'un chien, et devient au
    /// jalon 2 la base du calcul de compatibilité dans la zone de jeu.
    /// </summary>
    [Serializable]
    public struct Temperament
    {
        [Tooltip("0 = pantouflard, 1 = pile électrique. Pilote la vitesse de chute du besoin de jeu.")]
        [Range(0f, 1f)] public float energy;

        [Tooltip("0 = solitaire, 1 = adore les autres chiens.")]
        [Range(0f, 1f)] public float sociability;

        [Tooltip("0 = soumis, 1 = veut mener. Deux dominants ensemble se chamaillent.")]
        [Range(0f, 1f)] public float dominance;

        public Temperament(float energy, float sociability, float dominance)
        {
            this.energy = Mathf.Clamp01(energy);
            this.sociability = Mathf.Clamp01(sociability);
            this.dominance = Mathf.Clamp01(dominance);
        }

        /// <summary>
        /// Moyenne de deux tempéraments, utilisée pour l'héritage d'une portée (GDD §4.6).
        /// La variation aléatoire est ajoutée par l'appelant, pas ici, pour que cette
        /// fonction reste testable.
        /// </summary>
        public static Temperament Average(Temperament a, Temperament b)
        {
            return new Temperament(
                (a.energy + b.energy) * 0.5f,
                (a.sociability + b.sociability) * 0.5f,
                (a.dominance + b.dominance) * 0.5f);
        }
    }
}
