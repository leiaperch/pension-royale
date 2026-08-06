using System.Collections.Generic;
using UnityEngine;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Catalogue des traits de caractère. Ticket J1-08.
    ///
    /// Ajouter un trait se fait en créant un asset et en le glissant ici : aucune ligne
    /// de C# à écrire, ce qui est l'objectif de conception du jalon 1.
    /// </summary>
    [CreateAssetMenu(
        fileName = "TraitTable",
        menuName = "Pension Royale/Table des traits",
        order = 4)]
    public class TraitTable : ScriptableObject
    {
        [SerializeField] private DogTrait[] traits = new DogTrait[0];

        private List<TraitData> _cache;

        public int Count => traits.Length;

        /// <summary>
        /// Vue en données pures, celle que consomme <see cref="BackgroundComposer"/>.
        /// Construite à la demande et gardée : la table ne change pas en cours de partie.
        /// </summary>
        public IReadOnlyList<TraitData> Data
        {
            get
            {
                if (_cache != null)
                {
                    return _cache;
                }

                _cache = new List<TraitData>(traits.Length);

                for (var i = 0; i < traits.Length; i++)
                {
                    if (traits[i] == null)
                    {
                        Debug.LogWarning($"[{name}] Entrée vide à l'index {i}, ignorée.", this);
                        continue;
                    }

                    _cache.Add(traits[i].Data);
                }

                return _cache;
            }
        }

        public void Invalidate() => _cache = null;

        private void OnDisable() => _cache = null;
    }
}
