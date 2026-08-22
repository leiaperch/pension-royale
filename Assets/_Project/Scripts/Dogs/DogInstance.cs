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

        [SerializeField, Tooltip("Sexe, nécessaire à l'accouplement (GDD §4.6).")]
        private DogSex sex;

        /// <summary>
        /// Les deux gènes de robe, dominant en premier. Le GDD §4.6 demande deux gènes par
        /// parent, dominant/récessif, pour que « je veux un chiot noir » devienne un
        /// objectif sur plusieurs générations.
        ///
        /// La robe affichée reste <see cref="CoatIndex"/> : c'est le gène dominant qui
        /// s'exprime, mais le récessif voyage et ressort chez un petit-enfant.
        /// </summary>
        [SerializeField] private int coatDominant = -1;
        [SerializeField] private int coatRecessive = -1;

        /// <summary>
        /// Tempérament propre à ce chien. Ticket J1-22 : il vivait sur la race, ce qui
        /// rendait deux chiens de même race strictement interchangeables et privait
        /// l'héritage de portée de tout effet (voir <see cref="Breeding.PuppyFactory.Inherit"/>).
        /// </summary>
        [SerializeField] private Temperament temperament;

        [SerializeField, Tooltip("Faux tant qu'aucun tempérament propre n'a été posé. Une " +
                                 "sauvegarde antérieure à ce champ vaut faux : elle retombe " +
                                 "alors sur le tempérament de la race.")]
        private bool hasTemperament;

        /// <summary>
        /// Plus haut tour de dressage réussi (GDD §4.3, <see cref="Dressage.DressageSession"/>).
        ///
        /// Vit ici et pas dans la sauvegarde de séjour : un résident garde ce champ tant
        /// qu'il vit dans <see cref="Saves.SaveGame.Dogs"/>, ce qui suffit à faire persister
        /// son dressage d'une visite à l'autre. Un pensionnaire qui repart est retiré de
        /// <c>Save.Dogs</c> par <c>PensionGame.EndStay</c> — son instance entière disparaît,
        /// donc ce champ avec elle. La remise à zéro promise par le GDD ne demande ainsi
        /// aucun code séparé : elle découle de la suppression du chien, pas d'une remise à
        /// zéro écrite quelque part.
        /// </summary>
        [SerializeField, Tooltip("Plus haut tour de dressage réussi. Repart de zéro si le " +
                                 "chien lui-même est retiré de la sauvegarde (fin de séjour).")]
        private int dressageLevel;

        /// <summary>
        /// Date UTC de naissance, en ticks. Backlog point 4, GDD §4.6 : sert à déduire le
        /// stade de croissance (voir <see cref="DogGrowth"/>), jamais stocké en double.
        ///
        /// 0 = inconnue : un chien qui n'est pas né d'une portée (acheté à la file
        /// d'attente) n'a pas de naissance suivie, tout comme une sauvegarde antérieure à
        /// ce champ. Les deux cas se lisent adulte, le même repli que partout ailleurs
        /// dans cette classe pour un champ manquant.
        /// </summary>
        [SerializeField, Tooltip("Date UTC de naissance, en ticks. 0 = inconnue (chien acheté, " +
                                 "ou sauvegarde antérieure à ce champ) : se lit alors adulte.")]
        private long birthUtcTicks;

        public string Id => id;
        public DogSex Sex => sex;

        /// <summary>Gène dominant de robe. Vaut la robe affichée pour un chien d'origine.</summary>
        public int CoatDominant => coatDominant >= 0 ? coatDominant : coatIndex;

        /// <summary>Gène récessif, invisible mais transmissible.</summary>
        public int CoatRecessive => coatRecessive >= 0 ? coatRecessive : coatIndex;

        /// <summary>
        /// Pose les deux gènes de robe d'un chiot. Réservé à la naissance : les changer
        /// ensuite reviendrait à réécrire son ascendance.
        /// </summary>
        public void SetCoatGenes(int dominant, int recessive)
        {
            coatDominant = dominant;
            coatRecessive = recessive;
            coatIndex = dominant;
        }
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

        /// <summary>Date de naissance, ou null si inconnue (voir <see cref="birthUtcTicks"/>).</summary>
        public DateTime? BirthUtc => birthUtcTicks == 0 ? (DateTime?)null : new DateTime(birthUtcTicks, DateTimeKind.Utc);

        /// <summary>
        /// Pose la date de naissance. Réservée à la fabrique de chiots
        /// (<see cref="Breeding.PuppyFactory"/>) : un chien acheté n'en a pas besoin, il
        /// se lit adulte par défaut.
        /// </summary>
        public void SetBirthUtc(DateTime value)
        {
            birthUtcTicks = value.Ticks;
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

            // Le sexe est tiré de l'identifiant plutôt qu'au hasard : deux exécutions du
            // même scénario de test doivent donner le même chien, et un chien rechargé
            // depuis une sauvegarde ancienne — sans ce champ — retrouve le même.
            sex = (Math.Abs(id.GetHashCode()) % 2) == 0 ? DogSex.Femelle : DogSex.Male;

            // Un chien d'origine est homozygote sur sa robe : il n'a rien de caché à
            // transmettre. Tout le récessif du jeu vient donc des croisements.
            coatDominant = coatIndex;
            coatRecessive = coatIndex;

            // Écart déterministe autour du tempérament de la race, tiré une fois pour
            // toutes sur l'identifiant : deux huskies ne sont plus des clones de
            // caractère, et recharger la même sauvegarde redonne le même écart.
            temperament = Nudge(breed.Temperament, id);
            hasTemperament = true;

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
        /// Tempérament de ce chien précis. Une sauvegarde antérieure à ce champ n'en a
        /// pas encore posé : elle retombe sur celui de la race transmise, ou sur un
        /// tempérament neutre si la race elle-même est introuvable.
        /// </summary>
        public Temperament GetTemperament(BreedDefinition breed)
        {
            if (hasTemperament)
            {
                return temperament;
            }

            return breed != null ? breed.Temperament : new Temperament(0.5f, 0.5f, 0.5f);
        }

        /// <summary>
        /// Fixe le tempérament propre de ce chien. Utilisé à la naissance d'un chiot, dont
        /// le caractère hérité (<see cref="Breeding.PuppyFactory.Inherit"/>) remplace
        /// l'écart provisoire posé par le constructeur.
        /// </summary>
        public void SetTemperament(Temperament value)
        {
            temperament = value;
            hasTemperament = true;
        }

        /// <summary>Plus haut tour de dressage réussi. Voir <see cref="dressageLevel"/>.</summary>
        public int DressageLevel => dressageLevel;

        /// <summary>
        /// Enregistre le tour atteint si c'est un progrès. Un tour déjà dépassé lors d'une
        /// séance précédente ne doit pas faire redescendre le niveau du chien — la séance
        /// suivante reprend toujours au plus loin qu'il ait été.
        /// </summary>
        public void AdvanceDressageLevel(int round)
        {
            if (round > dressageLevel)
            {
                dressageLevel = round;
            }
        }

        /// <summary>Amplitude de l'écart individuel. Choix de conception, pas une mesure.</summary>
        private const float IndividualDrift = 0.12f;

        /// <summary>
        /// Écarte un tempérament de base d'un cran, tiré une seule fois sur l'identifiant
        /// du chien : la même sauvegarde redonne toujours le même écart, et deux chiens
        /// de la même race cessent d'être des clones de caractère.
        /// </summary>
        private static Temperament Nudge(Temperament baseline, string dogId)
        {
            var random = new System.Random(dogId.GetHashCode());

            return new Temperament(
                DriftAxis(baseline.energy, random),
                DriftAxis(baseline.sociability, random),
                DriftAxis(baseline.dominance, random));
        }

        private static float DriftAxis(float value, System.Random random)
        {
            var offset = ((float)random.NextDouble() * 2f - 1f) * IndividualDrift;
            return Mathf.Clamp01(value + offset);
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
