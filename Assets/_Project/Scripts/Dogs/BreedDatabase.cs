using System.Collections.Generic;
using UnityEngine;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Catalogue des races. Un seul asset dans tout le projet, référencé par les systèmes
    /// qui doivent instancier ou tirer un chien au sort. Ticket J1-03.
    ///
    /// L'index par identifiant est construit à la demande plutôt qu'à la sérialisation :
    /// ça évite d'avoir à re-sauver l'asset chaque fois qu'on ajoute une race depuis
    /// l'inspecteur.
    /// </summary>
    [CreateAssetMenu(
        fileName = "BreedDatabase",
        menuName = "Pension Royale/Catalogue des races",
        order = 1)]
    public class BreedDatabase : ScriptableObject
    {
        [SerializeField] private BreedDefinition[] breeds = new BreedDefinition[0];

        private Dictionary<string, BreedDefinition> _byId;

        public IReadOnlyList<BreedDefinition> All => breeds;
        public int Count => breeds.Length;

        /// <summary>
        /// Cherche une race par son identifiant. Renvoie false si elle n'existe pas,
        /// ce qui arrive typiquement en chargeant une sauvegarde plus récente que le
        /// catalogue : c'est à l'appelant de décider quoi faire, pas à la base.
        /// </summary>
        public bool TryGet(string breedId, out BreedDefinition breed)
        {
            EnsureIndex();
            return _byId.TryGetValue(breedId, out breed);
        }

        /// <summary>
        /// Races disponibles à un palier de prestige donné, pour alimenter la file
        /// d'attente de l'accueil (GDD §3.3).
        /// </summary>
        public List<BreedDefinition> GetAvailableAt(int prestige)
        {
            var result = new List<BreedDefinition>();

            for (var i = 0; i < breeds.Length; i++)
            {
                if (breeds[i] != null && breeds[i].PrestigeRequired <= prestige)
                {
                    result.Add(breeds[i]);
                }
            }

            return result;
        }

        /// <summary>
        /// Invalide l'index. À appeler si le tableau est modifié à l'exécution, ce qui
        /// ne devrait arriver que dans les tests.
        /// </summary>
        public void Invalidate()
        {
            _byId = null;
        }

        private void EnsureIndex()
        {
            if (_byId != null)
            {
                return;
            }

            _byId = new Dictionary<string, BreedDefinition>(breeds.Length);

            for (var i = 0; i < breeds.Length; i++)
            {
                var breed = breeds[i];

                if (breed == null)
                {
                    Debug.LogWarning($"[{name}] Entrée vide à l'index {i}, ignorée.", this);
                    continue;
                }

                if (_byId.ContainsKey(breed.BreedId))
                {
                    Debug.LogError($"[{name}] Identifiant en double : « {breed.BreedId} ». " +
                                   "La seconde race est ignorée.", this);
                    continue;
                }

                _byId.Add(breed.BreedId, breed);
            }
        }

        private void OnDisable()
        {
            // Les ScriptableObject survivent aux changements de mode Play de l'éditeur ;
            // sans ça, l'index garde des références sur des objets rechargés.
            _byId = null;
        }
    }
}
