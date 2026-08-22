using System;
using System.Collections.Generic;
using PensionRoyale.Arrivals;
using PensionRoyale.Breeding;
using PensionRoyale.Dogs;
using PensionRoyale.Economy;
using PensionRoyale.Rooms;
using PensionRoyale.Saves;
using PensionRoyale.Shop;
using PensionRoyale.Stays;
using UnityEngine;

namespace PensionRoyale
{
    public enum AcceptResult
    {
        Ok,
        UnknownCandidate,
        UnknownBreed,
        NoCompatibleRoom
    }

    /// <summary>
    /// La partie en cours. Assemble la bourse, les chambres, la boutique, l'accueil, les
    /// besoins et les séjours en une seule façade que l'interface pilote.
    ///
    /// Sans MonoBehaviour, et sans rien de visuel : c'est ce qui permet de dérouler une
    /// partie entière dans un test, du chien qui se présente au chien qui repart payé.
    /// Les écrans n'auront qu'à appeler ces méthodes et à afficher ce qu'elles renvoient.
    /// </summary>
    public class PensionGame
    {
        private readonly BreedDatabase _breeds;
        private readonly TraitTable _traits;
        private readonly NeedSettings _needs;
        private readonly DecorShop _shop;
        private readonly AccessoryShop _accessories;

        /// <summary>Passés déjà composés, indexés par la graine du séjour.</summary>
        private readonly Dictionary<int, DogBackground> _backgrounds =
            new Dictionary<int, DogBackground>();

        private bool _warnedAboutTraits;

        /// <summary>Lancers de balle réussis depuis le démarrage, par chien.</summary>
        private readonly Dictionary<string, int> _playCounts = new Dictionary<string, int>();

        public PensionGame(SaveGame save, BreedDatabase breeds, TraitTable traits,
            NeedSettings needs, IEnumerable<RoomDefinition> roomDefinitions,
            IEnumerable<DecorItem> decor, IEnumerable<DogAccessory> accessories = null)
        {
            Save = save ?? new SaveGame();
            _breeds = breeds;
            _traits = traits;
            _needs = needs;
            _shop = new DecorShop(decor);
            _accessories = new AccessoryShop(accessories);
            Rooms = new PensionRooms(roomDefinitions, Save.Rooms);
        }

        public SaveGame Save { get; }
        public PensionRooms Rooms { get; }
        public DecorShop Shop => _shop;
        public AccessoryShop Accessories => _accessories;
        public BreedDatabase Breeds => _breeds;
        public Wallet Wallet => Save.Wallet;
        public ArrivalQueue Queue => Save.Queue;
        public BreedCodex Codex => Save.Codex;

        /// <summary>Prestige recalculé à partir des décorations posées.</summary>
        public int Prestige => RoomComfort.GetTotalPrestige(Rooms.States, _shop);

        /// <summary>Levé quand un séjour peut se conclure, pour que l'interface le signale.</summary>
        public event Action<DogInstance> StayReady;

        /// <summary>
        /// Levé quand une robe inédite vient d'être enregistrée au carnet — race et index
        /// de robe. L'écran du carnet s'en sert pour une notification, pas pour se
        /// rafraîchir : il relit <see cref="Codex"/> à l'ouverture de toute façon.
        /// </summary>
        public event Action<BreedDefinition, int> CodexDiscovery;

        /// <summary>
        /// Levé une seule fois, la première fois que toutes les robes de toutes les races
        /// du catalogue sont découvertes.
        /// </summary>
        public event Action CodexCompleted;

        /// <summary>
        /// Récompenses du carnet. Décision de conception, pas une mesure : réutilisent la
        /// seule monnaie du jeu plutôt que d'en inventer une seconde. La récompense par
        /// race est de l'ordre de quelques jours de pension pour une race courante
        /// (<see cref="BreedDefinition.BaseDailyFee"/> tourne autour de 40), la récompense
        /// de complétion totale est nettement plus rare et donc plus haute.
        /// </summary>
        public const int BreedCompletionReward = 150;

        public const int FullCodexCompletionReward = 500;

        // -------------------------------------------------------------- hors ligne

        /// <summary>
        /// Calcule le gain accumulé pendant l'absence, à appeler une fois au démarrage de
        /// la session, avant toute autre logique. Enregistre <paramref name="nowUtc"/> comme
        /// nouvelle référence dans tous les cas, y compris quand le gain est nul : c'est ce
        /// qui borne l'absence suivante, qu'elle ait été collectée ou non.
        ///
        /// Aucune session précédente enregistrée (partie neuve, ou sauvegarde d'avant ce
        /// champ) : aucun gain, on se contente de démarrer l'horloge. Même garde que
        /// <see cref="Dogs.NeedDecay.Evaluate"/> face à un chien jamais évalué.
        /// </summary>
        public Economy.OfflineEarningsResult ComputeOfflineEarnings(DateTime nowUtc)
        {
            var last = Save.LastSessionUtc;

            if (last.Ticks == 0)
            {
                Save.LastSessionUtc = nowUtc;
                return default;
            }

            var elapsed = nowUtc - last;
            var result = Economy.OfflineEarningsCalculator.Compute(elapsed, CountGuests(), Prestige);

            Save.LastSessionUtc = nowUtc;
            return result;
        }

        /// <summary>Encaisse un gain hors ligne déjà calculé. L'écran de retour appelle ceci
        /// au moment où la joueuse tape « Encaisser », pas avant.</summary>
        public void CollectOfflineEarnings(Economy.OfflineEarningsResult earnings) =>
            Wallet.AddCoins(earnings.total);

        /// <summary>
        /// Pensionnaires actuellement en séjour. Un résident n'en fait pas partie (GDD
        /// §2.1) : c'est le même partage que dans <see cref="Tick"/>, ce n'est pas lui qui
        /// occupe une chambre payante pendant l'absence.
        /// </summary>
        private int CountGuests()
        {
            var count = 0;

            for (var i = 0; i < Save.Dogs.Count; i++)
            {
                if (Save.Dogs[i].Status == DogStatus.Guest)
                {
                    count++;
                }
            }

            return count;
        }

        // ------------------------------------------------------------------ boucle

        /// <summary>
        /// Fait avancer la partie jusqu'à <paramref name="nowUtc"/> : arrivées, besoins,
        /// satisfaction accumulée. Idempotent, et sûr après plusieurs jours d'absence.
        /// </summary>
        /// <summary>
        /// Prépare une partie neuve : quelqu'un attend déjà à l'accueil.
        ///
        /// Sans ça, on ouvre le jeu pour la première fois et il ne se passe rien pendant
        /// douze minutes. Une première session doit commencer par une décision, pas par
        /// une salle d'attente vide.
        /// </summary>
        public void EnsureFirstArrival(DateTime nowUtc)
        {
            if (Save.Dogs.Count > 0 || Queue.Count > 0)
            {
                return;
            }

            // On antidate la file de deux délais : deux candidats se présentent au
            // premier passage, donc il y a déjà un choix à faire.
            Queue.LastRefillUtc = nowUtc.AddMinutes(-Queue.RefillMinutes * 2f);
        }

        /// <summary>
        /// Prépare une partie neuve : la joueuse a déjà son propre chien, résident, installé
        /// au chenil (GDD §2 : « ma pension est belle, mes chiens sont heureux »). Ce n'est
        /// pas un pensionnaire qu'elle a fait venir, c'est le sien depuis le début.
        ///
        /// Idempotent comme <see cref="EnsureFirstArrival"/> : dès qu'un résident existe,
        /// la méthode ne touche plus à rien, même si la joueuse a depuis fait adopter,
        /// déplacé ou perdu ce chien précis. Elle ne recrée que le tout premier résident,
        /// jamais un remplaçant.
        /// </summary>
        public void EnsureStarterResident(DateTime utcNow)
        {
            for (var i = 0; i < Save.Dogs.Count; i++)
            {
                if (Save.Dogs[i].Status == DogStatus.Resident)
                {
                    return;
                }
            }

            if (_breeds == null)
            {
                return;
            }

            // Disponible au prestige 0, comme toute race qui peut se présenter dès le
            // lancement : le chien de la joueuse n'est pas une exception au catalogue.
            var available = _breeds.GetAvailableAt(0);

            foreach (var breed in available)
            {
                var kennel = Rooms.FindFreeRoomFor(breed.Size, DogStatus.Resident);

                if (kennel == null)
                {
                    continue;
                }

                // Le nom vient du même vivier de noms de nourriture que tous les autres
                // chiens (CandidateFactory) : rien ne le distingue à l'affichage, seul son
                // statut de résident change. Index 0 = Ravioli, le nom que Lou a donné à
                // son premier chien.
                var dog = new DogInstance(breed, CandidateFactory.GetName(0), 0, DogStatus.Resident);
                dog.LastEvaluatedUtc = utcNow;

                // C'est déjà son chien, pas un inconnu qui vient d'arriver : affinité
                // haute et besoins pleins dès la première seconde, jamais les 0.7 par
                // défaut d'un candidat qu'on découvre.
                dog.AddAffinity(0.8f);

                foreach (NeedType need in Enum.GetValues(typeof(NeedType)))
                {
                    dog.SetNeed(need, 1f);
                }

                Save.Dogs.Add(dog);
                Rooms.Place(kennel.RoomId, dog.Id, breed.Size, DogStatus.Resident);
                RegisterDiscovery(breed, dog.CoatIndex, utcNow);
                return;
            }
        }

        public void Tick(DateTime nowUtc)
        {
            var prestige = Prestige;

            Queue.Refill(nowUtc, index => CandidateFactory.Create(
                _breeds != null ? _breeds.GetAvailableAt(prestige) : null,
                unchecked(nowUtc.GetHashCode() + index * 7919),
                nowUtc));

            for (var i = 0; i < Save.Dogs.Count; i++)
            {
                var dog = Save.Dogs[i];

                if (_breeds == null || !_breeds.TryGet(dog.BreedId, out var breed))
                {
                    continue;
                }

                // Un résident n'a pas de séjour : ses besoins tombent lentement et se
                // posent haut, sans jamais produire de pénalité ni de notification
                // (GDD §2.1). Il n'entre donc jamais dans le calcul de satisfaction ni
                // dans StayReady, qui sont réservés aux pensionnaires.
                if (dog.Status == DogStatus.Resident)
                {
                    NeedDecay.Evaluate(dog, breed, _needs, nowUtc, ResidentNeedDecay.GetMultiplier);
                    ResidentNeedDecay.ApplyFloor(dog);
                    continue;
                }

                var stay = Save.FindStay(dog.Id);

                if (stay == null)
                {
                    continue;
                }

                var background = GetBackground(dog, stay);
                var roomId = Rooms.FindRoomOf(dog.Id);
                var room = roomId != null ? Rooms.FindState(roomId) : null;

                // Le chien se dégrade selon sa race, son caractère et sa chambre.
                var hours = NeedDecay.Evaluate(dog, breed, _needs, nowUtc,
                    need => background.GetDecayMultiplier(need) *
                            RoomComfort.GetMultiplier(room, _shop, need));

                stay.Accumulate(dog.GetAverageNeed(), hours);

                if (stay.CanConclude(nowUtc))
                {
                    StayReady?.Invoke(dog);
                }
            }
        }

        // ---------------------------------------------------------------- accueil

        public AcceptResult CanAccept(string candidateId)
        {
            var candidate = Queue.Find(candidateId);

            if (candidate == null)
            {
                return AcceptResult.UnknownCandidate;
            }

            if (_breeds == null || !_breeds.TryGet(candidate.BreedId, out var breed))
            {
                return AcceptResult.UnknownBreed;
            }

            return Rooms.HasRoomFor(breed.Size) ? AcceptResult.Ok : AcceptResult.NoCompatibleRoom;
        }

        /// <summary>
        /// Accepte un candidat : il devient pensionnaire, reçoit sa liste de tâches et
        /// une chambre. Renvoie le chien créé, ou null avec la raison du refus.
        /// </summary>
        public AcceptResult Accept(string candidateId, DateTime nowUtc, out DogInstance dog)
        {
            dog = null;
            var check = CanAccept(candidateId);

            if (check != AcceptResult.Ok)
            {
                return check;
            }

            var candidate = Queue.Find(candidateId);
            _breeds.TryGet(candidate.BreedId, out var breed);

            dog = CandidateFactory.Accept(candidate, breed);
            dog.LastEvaluatedUtc = nowUtc;

            var stay = new StayRecord(dog.Id, nowUtc, candidate.RequestedDays, candidate.BackgroundSeed);
            var background = GetBackground(dog, stay);
            stay.Tasks.AddRange(StayTaskGenerator.Generate(breed, background, candidate.RequestedDays,
                dog.GetTemperament(breed)));

            Save.Dogs.Add(dog);
            Save.Stays.Add(stay);
            Rooms.Place(Rooms.FindFreeRoomFor(breed.Size).RoomId, dog.Id, breed.Size);
            Queue.Remove(candidateId);
            RegisterDiscovery(breed, dog.CoatIndex, nowUtc);

            return AcceptResult.Ok;
        }

        public bool Refuse(string candidateId) => Queue.Remove(candidateId);

        // ------------------------------------------------------------------ soins

        /// <summary>
        /// Signale un soin donné. Renvoie true si une tâche vient de se terminer, ce que
        /// l'interface traduit par une pastille sur l'icône de fiche.
        /// </summary>
        public bool ReportCare(string dogId, StayTaskType type)
        {
            var stay = Save.FindStay(dogId);
            var dog = FindDog(dogId);

            if (stay == null || dog == null)
            {
                return false;
            }

            // Le soin remplit le besoin correspondant. C'est une règle du jeu, pas de
            // l'affichage : l'interface ne doit jamais toucher aux jauges elle-même.
            switch (type)
            {
                case StayTaskType.Bath:   dog.SetNeed(NeedType.Cleanliness, 1f); break;
                case StayTaskType.Groom:  dog.SetNeed(NeedType.Grooming, 1f); break;
                case StayTaskType.Feed:   dog.AddNeed(NeedType.Hunger, 0.5f); break;
                case StayTaskType.Play:   dog.AddNeed(NeedType.Play, 0.6f); break;
                case StayTaskType.Social: dog.AddNeed(NeedType.Play, 0.4f); break;
                case StayTaskType.Walk:   dog.AddNeed(NeedType.Play, 0.5f); break;
            }

            dog.AddAffinity(0.02f);
            return StayTaskGenerator.Report(stay.Tasks, type);
        }

        /// <summary>
        /// Un lancer de balle rapporté. Ticket J1-11.
        ///
        /// Le gain fond à chaque lancer de la même session : sans ça, relancer vingt fois
        /// de suite remplit la jauge et le jeu se réduit à répéter un geste. La décroissance
        /// est géométrique et plancher à un cinquième — jouer encore n'est jamais inutile,
        /// mais ce n'est plus la façon la plus rapide de s'occuper d'un chien.
        ///
        /// Le compteur vit en mémoire et pas dans la sauvegarde : « la même session » veut
        /// dire d'affilée. Reposer le téléphone et revenir, c'est un nouveau jeu.
        /// </summary>
        public bool ReportPlay(string dogId)
        {
            _playCounts.TryGetValue(dogId, out var already);
            _playCounts[dogId] = already + 1;

            var dog = FindDog(dogId);
            var stay = Save.FindStay(dogId);

            if (dog == null)
            {
                return false;
            }

            var yield = Mathf.Max(0.2f, Mathf.Pow(0.65f, already));
            dog.AddNeed(NeedType.Play, 0.6f * yield);
            dog.AddAffinity(0.02f);

            return stay != null && StayTaskGenerator.Report(stay.Tasks, StayTaskType.Play);
        }

        // ---------------------------------------------------------------- élevage

        /// <summary>Levé quand une portée arrive à terme, pour que l'écran le signale.</summary>
        public event Action<Litter> LitterReady;

        /// <summary>Le profil de compatibilité d'un chien, tel que la station le lit.</summary>
        public DogCompatibility.Profile ProfileOf(DogInstance dog)
        {
            _breeds.TryGet(dog.BreedId, out var breed);

            return new DogCompatibility.Profile
            {
                temperament = dog.GetTemperament(breed),
                size = breed != null ? breed.Size : DogSize.Medium,
                background = GetBackground(dog.Id)
            };
        }

        public PairingResult CanPair(string motherId, string fatherId)
        {
            var mother = FindDog(motherId);
            var father = FindDog(fatherId);

            if (mother == null || father == null)
            {
                return PairingResult.MemeChien;
            }

            var engaged = IsExpecting(motherId) || IsExpecting(fatherId);

            return BreedingRules.CanPair(mother, father,
                ProfileOf(mother), ProfileOf(father), engaged);
        }

        public bool IsExpecting(string dogId)
        {
            for (var i = 0; i < Save.Litters.Count; i++)
            {
                if (Save.Litters[i].Involves(dogId))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Engage une portée. L'échéance est tirée entre 12 et 24 h comme le veut le GDD,
        /// à partir de la graine : deux parties identiques attendent le même temps.
        /// </summary>
        public PairingResult StartLitter(string motherId, string fatherId, DateTime nowUtc)
        {
            var check = CanPair(motherId, fatherId);

            if (check != PairingResult.Ok)
            {
                return check;
            }

            var seed = (motherId + fatherId).GetHashCode();
            var random = new System.Random(seed);
            var hours = 12f + (float)random.NextDouble() * 12f;

            // La mère est celle des deux qui est femelle : l'interface laisse choisir dans
            // n'importe quel ordre, et l'ascendance ne doit pas dépendre de ce hasard-là.
            var first = FindDog(motherId);
            var mother = first.Sex == DogSex.Femelle ? motherId : fatherId;
            var father = mother == motherId ? fatherId : motherId;

            Save.Litters.Add(new Litter(mother, father, nowUtc.AddHours(hours), seed));
            return PairingResult.Ok;
        }

        /// <summary>
        /// Fait naître les portées arrivées à terme. Appelé par la boucle de jeu, donc
        /// aussi au retour d'une absence : c'est là que se rattrapent les douze heures
        /// passées application fermée.
        /// </summary>
        public int DeliverLitters(DateTime nowUtc)
        {
            var born = 0;

            for (var i = Save.Litters.Count - 1; i >= 0; i--)
            {
                var litter = Save.Litters[i];

                if (!litter.IsReady(nowUtc))
                {
                    continue;
                }

                var mother = FindDog(litter.MotherId);
                var father = FindDog(litter.FatherId);

                // Un parent parti entre-temps annule la portée plutôt que de laisser une
                // entrée qui ne pourra jamais aboutir.
                if (mother == null || father == null)
                {
                    Save.Litters.RemoveAt(i);
                    continue;
                }

                born += Deliver(litter, mother, father, nowUtc);
                Save.Litters.RemoveAt(i);
                LitterReady?.Invoke(litter);
            }

            return born;
        }

        private int Deliver(Litter litter, DogInstance mother, DogInstance father, DateTime nowUtc)
        {
            // Même race des deux côtés = la race. Sinon celle de la mère, faute de table
            // de croisements : le bâtard unique du GDD viendra avec elle.
            var breedId = mother.BreedId == father.BreedId ? mother.BreedId : mother.BreedId;

            if (!_breeds.TryGet(breedId, out var breed))
            {
                return 0;
            }

            var count = PuppyFactory.LitterSize(litter.Seed);

            for (var i = 0; i < count; i++)
            {
                var name = PuppyNames.Pick(litter.Seed, i);

                // La date d'échéance de la portée, pas l'instant du rattrapage : un chiot
                // livré après une absence doit naître à l'heure où sa portée était prête,
                // sinon son stade de croissance repartirait de zéro à chaque retour.
                var puppy = PuppyFactory.Create(mother, father, breed, litter.Seed, i, name, litter.DueUtc);
                Save.Dogs.Add(puppy);

                // Une portée referme sa case du carnet dès la naissance, jamais avant : le
                // backlog est explicite (« livrer un chiot ne referme jamais sa case »),
                // mais naître en est une, que le chiot soit ensuite livré ou gardé.
                RegisterDiscovery(breed, puppy.CoatIndex, nowUtc);
            }

            return count;
        }

        // ------------------------------------------------------------- accessoires

        /// <summary>
        /// Achète un accessoire, sans le faire porter. Les deux gestes sont séparés parce
        /// qu'un accessoire acheté appartient à la pension et non à un chien : on peut le
        /// passer d'un pensionnaire à l'autre au fil des séjours.
        /// </summary>
        public PurchaseResult BuyAccessory(string accessoryId) =>
            _accessories.Buy(accessoryId, Wallet, Save.Inventory);

        /// <summary>
        /// Fait porter un accessoire déjà acheté. Renvoie faux si le chien est inconnu ou
        /// si l'accessoire n'appartient pas encore à la pension.
        /// </summary>
        public bool WearAccessory(string dogId, string accessoryId)
        {
            if (!Save.Inventory.Owns(accessoryId))
            {
                return false;
            }

            return _accessories.Wear(FindDog(dogId), accessoryId);
        }

        public bool RemoveAccessory(string dogId, string accessoryId) =>
            _accessories.Remove(FindDog(dogId), accessoryId);

        /// <summary>Libellé court d'un soin, pour les boutons.</summary>
        public static string CareLabel(StayTaskType type)
        {
            switch (type)
            {
                case StayTaskType.Bath:   return "Laver";
                case StayTaskType.Feed:   return "Nourrir";
                case StayTaskType.Play:   return "Jouer";
                case StayTaskType.Groom:  return "Brosser";
                case StayTaskType.Social: return "Copain";
                case StayTaskType.Walk:   return "Sortir";
                default:                  return type.ToString();
            }
        }

        // -------------------------------------------------------------- carnet

        /// <summary>
        /// Note la rencontre d'une robe au carnet, et remet les récompenses qu'elle
        /// déclenche. Unique point d'appel — <see cref="EnsureStarterResident"/>,
        /// <see cref="Accept"/> et <see cref="Deliver"/> — plutôt que de le refaire à
        /// chaque endroit où un chien rejoint <see cref="Saves.SaveGame.Dogs"/> : c'est ce
        /// qui garantit qu'aucun nouveau chien n'est oublié du carnet.
        /// </summary>
        private void RegisterDiscovery(BreedDefinition breed, int coatIndex, DateTime nowUtc)
        {
            if (breed == null || !Save.Codex.RegisterSighting(breed.BreedId, coatIndex, nowUtc))
            {
                return;
            }

            CodexDiscovery?.Invoke(breed, coatIndex);

            var progress = CodexProgressCalculator.For(breed, Save.Codex);

            if (progress.IsComplete)
            {
                Wallet.AddCoins(BreedCompletionReward);
            }

            if (!Save.Codex.FullCompletionRewardGranted &&
                CodexProgressCalculator.IsFullyComplete(_breeds, Save.Codex))
            {
                Save.Codex.MarkFullCompletionRewardGranted();
                Wallet.AddCoins(FullCodexCompletionReward);
                CodexCompleted?.Invoke();
            }
        }

        public DogBackground GetBackground(string dogId)
        {
            var dog = FindDog(dogId);
            var stay = Save.FindStay(dogId);
            return dog == null || stay == null ? null : GetBackground(dog, stay);
        }

        // ------------------------------------------------------------------ départ

        /// <summary>
        /// Conclut un séjour : le chien repart, la pension est payée, la chambre se
        /// libère. Renvoie le détail du calcul pour que l'écran montre la formule.
        /// </summary>
        public bool EndStay(string dogId, out StayPayment payment)
        {
            payment = default;

            var dog = FindDog(dogId);
            var stay = Save.FindStay(dogId);

            if (dog == null || stay == null || _breeds == null || !_breeds.TryGet(dog.BreedId, out var breed))
            {
                return false;
            }

            payment = StayPaymentCalculator.Compute(breed, stay, Prestige);
            Wallet.AddCoins(payment.total);

            if (stay.IsPerfect)
            {
                var reward = _shop.RollReward(DecorSource.RecompenseSejourParfait,
                    Save.Inventory, dog.Id.GetHashCode());

                if (reward != null)
                {
                    _shop.Grant(reward.ItemId, Save.Inventory);
                }
            }

            Rooms.Remove(dogId);
            Save.Dogs.Remove(dog);
            Save.Stays.Remove(stay);
            return true;
        }

        // ------------------------------------------------------------------ chenil

        /// <summary>
        /// Adopte un pensionnaire à affinité maximale : il devient résident et rejoint le
        /// chenil (GDD §2, ticket J3-01). Termine le séjour en cours sans paiement ni
        /// pénalité de satisfaction, une place de chenil libre est la seule condition
        /// matérielle, jamais un frais.
        /// </summary>
        public bool Adopt(string dogId, out string reason)
        {
            var dog = FindDog(dogId);

            if (dog == null)
            {
                reason = "Ce chien est introuvable.";
                return false;
            }

            if (dog.Status == DogStatus.Resident)
            {
                reason = "Ce chien vit déjà au chenil.";
                return false;
            }

            if (dog.Affinity < 1f)
            {
                reason = "Il faut une affinité maximale pour proposer l'adoption.";
                return false;
            }

            if (_breeds == null || !_breeds.TryGet(dog.BreedId, out var breed))
            {
                reason = "Race inconnue, adoption impossible.";
                return false;
            }

            var kennel = Rooms.FindFreeRoomFor(breed.Size, DogStatus.Resident);

            if (kennel == null)
            {
                reason = "Le chenil est complet.";
                return false;
            }

            // Sens unique, comme PromoteToResident : le séjour s'arrête là où il en est,
            // sans qu'aucune pénalité ne sanctionne l'état des besoins au moment de
            // l'adoption (GDD §2.1).
            var stay = Save.FindStay(dogId);
            Save.Stays.Remove(stay);

            dog.PromoteToResident();
            Rooms.Place(kennel.RoomId, dog.Id, breed.Size, DogStatus.Resident);

            reason = null;
            return true;
        }

        /// <summary>
        /// Remet une récompense de concours, gagnée sur le parcours d'agility.
        ///
        /// C'est la seule source de cette catégorie, et elle manquait : le trophée valait
        /// six points de prestige que **rien ne distribuait**, ce qui laissait le barème
        /// des chambres sans marge. Un parcours réussi le rend atteignable.
        ///
        /// Renvoie l'objet remis, ou nul quand la joueuse les possède déjà tous — auquel
        /// cas le ticket est perdu, ce qui est la règle des récompenses par tirage : elles
        /// s'épuisent quand la collection est complète.
        /// </summary>
        public DecorItem GrantContestReward(int seed)
        {
            var reward = _shop.RollReward(DecorSource.RecompenseConcours, Save.Inventory, seed);

            if (reward != null)
            {
                _shop.Grant(reward.ItemId, Save.Inventory);
            }

            return reward;
        }

        // ------------------------------------------------------------- dépenses

        public PurchaseResult BuyDecor(string itemId) =>
            _shop.Buy(itemId, Wallet, Save.Inventory, Prestige);

        public DecorPlacementResult PlaceDecor(string roomId, string itemId) =>
            Rooms.PlaceDecor(roomId, itemId, Save.Inventory, _shop);

        /// <summary>Achète le déblocage d'une chambre. L'argent n'est pris qu'en cas de succès.</summary>
        public bool UnlockRoom(string roomId)
        {
            var definition = Rooms.GetDefinition(roomId);
            var state = Rooms.FindState(roomId);

            if (definition == null || state == null || state.Unlocked ||
                definition.PrestigeRequired > Prestige || !Wallet.TrySpend(definition.UnlockPrice))
            {
                return false;
            }

            return Rooms.Unlock(roomId);
        }

        // ----------------------------------------------------------------- outils

        public DogInstance FindDog(string dogId)
        {
            for (var i = 0; i < Save.Dogs.Count; i++)
            {
                if (Save.Dogs[i].Id == dogId)
                {
                    return Save.Dogs[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Le passé d'un chien, composé une fois puis gardé.
        ///
        /// Il est déterministe — même graine, même résultat — mais le recomposer coûtait un
        /// tirage pondéré et l'assemblage d'une phrase **par chien et par image**, puisque
        /// la boucle de jeu le demande à chaque passage. La clé est la graine du séjour et
        /// non l'identifiant du chien : deux séjours du même chien ont deux passés, et un
        /// chien parti ne laisse rien derrière lui.
        /// </summary>
        private DogBackground GetBackground(DogInstance dog, StayRecord stay)
        {
            var pool = _traits != null ? _traits.Data : null;

            if (pool == null || pool.Count == 0)
            {
                // Une fois, pas à chaque image : le même avertissement répété par chien et
                // par image noyait la console au point de masquer tout le reste.
                if (!_warnedAboutTraits)
                {
                    _warnedAboutTraits = true;
                    UnityEngine.Debug.LogWarning(
                        "[Pension] Aucun trait disponible : les chiens n'auront ni passé " +
                        "ni modificateur de besoin. Vérifier la table des traits du runner.");
                }

                return new DogBackground(new List<TraitData>(), string.Empty);
            }

            if (_backgrounds.TryGetValue(stay.BackgroundSeed, out var known))
            {
                return known;
            }

            var background = BackgroundComposer.Compose(pool, stay.BackgroundSeed, dog.DisplayName);
            _backgrounds[stay.BackgroundSeed] = background;
            return background;
        }
    }
}
