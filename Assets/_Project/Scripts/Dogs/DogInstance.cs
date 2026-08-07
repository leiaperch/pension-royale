using System;
using System.Collections.Generic;
using UnityEngine;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Un chien précis, par opposition à sa race. Ticket J1-04.
    ///
    /// Classe de données pure, sans MonoBehaviour ni référence à Unity au-delà de
    /// Mathf : c'est exactement ce qui part dans la sauvegarde (ticket J1-19), et c'est
    /// aussi ce qui la rend testable sans lancer de scène.
    ///
    /// L'apparence n'est pas stockée ici : une race plus un index de robe suffisent à
    /// la reconstruire, et ça garde les sauvegardes petites.
    /// </summary>
    [Serializable]
    public class DogInstance
    {
        [SerializeField] private string id;
        [SerializeField] private string breedId;
        [SerializeField] private string displayName;
        [SerializeField] private int coatIndex;
        [SerializeField] private DogStatus status = DogStatus.Guest;
        [SerializeField, Range(0f, 1f)] private float affinity;

        /// <summary>
        /// Une valeur par entrée de <see cref="NeedType"/>, dans l'ordre de l'énumération.
        /// Un tableau plutôt qu'un dictionnaire : ça se sérialise nativement et l'ordre
        /// est déjà celui de l'affichage.
        /// </summary>
        [SerializeField] private float[] needs;

        [SerializeField, Tooltip("Date UTC de la dernière évaluation des besoins, en ticks. " +
                                 "C'est ce champ qui permet de traiter le temps passé en jeu " +
                                 "et le temps passé application fermée par le même chemin de code.")]
        private long lastEvaluatedUtcTicks;

        /// <summary>
        /// Accessoires portés, par identifiant. Un seul par emplacement — on ne met pas
        /// deux gilets — mais l'arbitrage est fait par le catalogue, pas ici : cette
        /// classe ne connaît rien aux emplacements et n'a pas à les connaître.
        /// </summary>
        [SerializeField] private List<string> accessoryIds = new List<string>();

        public string Id => id;
        public string BreedId => breedId;
        public string DisplayName => displayName;
        public int CoatIndex => coatIndex;
        public DogStatus Status => status;
        public float Affinity => affinity;
        public List<string> AccessoryIds => accessoryIds;

        public DateTime LastEvaluatedUtc
        {
            get => new DateTime(lastEvaluatedUtcTicks, DateTimeKind.Utc);
            set => lastEvaluatedUtcTicks = value.Ticks;
        }

        /// <summary>Constructeur sans argument requis par la désérialisation JSON.</summary>
        public DogInstance()
        {
            EnsureNeeds();
        }

        public DogInstance(BreedDefinition breed, string name, int coatIndex, DogStatus status)
        {
            if (breed == null)
            {
                throw new ArgumentNullException(nameof(breed));
            }

            id = Guid.NewGuid().ToString("N");
            breedId = breed.BreedId;
            displayName = name;
            this.coatIndex = coatIndex;
            this.status = status;
            affinity = 0f;

            EnsureNeeds();

            // Un chien qui arrive n'est ni parfait ni à l'agonie : la pension a quelque
            // chose à faire dès la première minute, sans que ce soit alarmant.
            for (var i = 0; i < needs.Length; i++)
            {
                needs[i] = 0.7f;
            }
        }

        public float GetNeed(NeedType need)
        {
            EnsureNeeds();
            return needs[(int)need];
        }

        public void SetNeed(NeedType need, float value)
        {
            EnsureNeeds();
            needs[(int)need] = Mathf.Clamp01(value);
        }

        public void AddNeed(NeedType need, float delta)
        {
            SetNeed(need, GetNeed(need) + delta);
        }

        public void AddAffinity(float delta)
        {
            affinity = Mathf.Clamp01(affinity + delta);
        }

        /// <summary>
        /// Passage de pensionnaire à résident, la passerelle du GDD §2. Sens unique :
        /// un résident ne redevient jamais pensionnaire.
        /// </summary>
        public void PromoteToResident()
        {
            status = DogStatus.Resident;
        }

        /// <summary>
        /// Moyenne des besoins, utilisée comme lecture rapide de l'état d'un chien.
        /// La satisfaction d'un séjour est un autre calcul, pondéré dans le temps (J1-15).
        /// </summary>
        public float GetAverageNeed()
        {
            EnsureNeeds();

            var total = 0f;

            for (var i = 0; i < needs.Length; i++)
            {
                total += needs[i];
            }

            return total / needs.Length;
        }

        /// <summary>
        /// Recrée le tableau si une sauvegarde plus ancienne en a moins que l'énumération
        /// n'a d'entrées. Sans ça, ajouter un besoin au jalon 2 casserait toutes les
        /// sauvegardes existantes.
        /// </summary>
        private void EnsureNeeds()
        {
            var expected = Enum.GetValues(typeof(NeedType)).Length;

            if (needs != null && needs.Length == expected)
            {
                return;
            }

            var resized = new float[expected];

            for (var i = 0; i < expected; i++)
            {
                resized[i] = needs != null && i < needs.Length ? needs[i] : 0.7f;
            }

            needs = resized;
        }
    }
}
