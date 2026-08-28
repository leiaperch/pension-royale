using System;
using System.Collections.Generic;
using UnityEngine;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Représentation visuelle d'un chien. Ticket J1-04.
    ///
    /// Posée sur la coque SK_Dog_ALL_01, qui contient les 18 maillages de race et tous
    /// les accessoires sous un squelette unique. Changer de race revient donc à activer
    /// le bon maillage : aucun Instantiate, aucun chargement, et le même objet du pool
    /// peut devenir n'importe quelle race.
    /// </summary>
    [DisallowMultipleComponent]
    public class DogView : MonoBehaviour
    {
        [SerializeField] private Animator animator;

        /// <summary>
        /// Les noms d'états du contrôleur unique. Ils sont ici et pas dans le constructeur
        /// de scène parce que c'est cette classe qui les joue : les écrire des deux côtés
        /// est le meilleur moyen qu'ils divergent en silence, un état introuvable ne
        /// produisant aucune erreur, juste un chien qui ne bouge plus.
        /// </summary>
        public const string StateIdle = "Repos";
        public const string StateWalk = "Marche";
        public const string StateRun = "Course";
        public const string StateEat = "Mange";
        public const string StateReaction = "Caresse";
        public const string StatePlay = "Jeu";
        public const string StateShake = "Secoue";

        /// <summary>
        /// Le saut, joué en franchissant un agrès. C'est la version « en courant » du clip :
        /// le chien saute d'une foulée, il ne s'arrête pas pour bondir sur place.
        /// </summary>
        public const string StateJump = "Saut";

        /// <summary>
        /// Les trois poses du dressage, et leurs transitions depuis la station debout.
        ///
        /// Elles n'existaient pas : le contrôleur ne portait que huit états, et le mini-jeu
        /// de dressage se contentait donc de rejouer le repos à chaque ordre. On demandait
        /// « assis » à un chien qui restait debout — un jeu d'obéissance où rien n'obéit.
        ///
        /// Le pack les avait pourtant toutes, poses **et** transitions, depuis le début.
        /// </summary>
        public const string StateSit = "Assis";
        public const string StateLie = "Couche";
        public const string StateStand = "Debout";
        public const string StateBeg = "Beau";

        /// <summary>
        /// Les petites actions de la vie du chien.
        ///
        /// Le pack en contient une vingtaine et le contrôleur n'en exposait que huit : un
        /// chien au repos remuait la queue, indéfiniment, et rien d'autre. C'est ce qui
        /// donne l'impression d'une figurine plutôt que d'un animal — pas la qualité des
        /// clips, mais le fait qu'il n'y en ait qu'un.
        ///
        /// « Boit » mérite une mention : l'écuelle d'eau jouait jusqu'ici l'animation du
        /// **repas**, faute d'autre chose. Le chien mangeait son eau.
        /// </summary>
        /// <summary>
        /// Le petit saut, mesuré à +35 cm de racine contre 130 pour l'autre.
        ///
        /// Il en fallait un second : le grand saut soulève le chien de 1,30 m à lui tout
        /// seul, ce qui est parfait pour une haie et absurde pour un cerceau dont le trou
        /// est à 87 cm. Le chien survolait l'anneau entier. Aucun réglage de code ne peut
        /// rattraper ça — l'élévation vient du clip, pas du code, et on ne peut que
        /// **choisir** le bon clip.
        /// </summary>
        public const string StateHop = "Bond";

        public const string StateDrink = "Boit";
        public const string StateYawn = "Baille";
        public const string StateScratch = "Gratte";
        public const string StateSniff = "Renifle";
        public const string StateBark = "Aboie";
        public const string StateDig = "Creuse";
        public const string StateSleep = "Dort";

        public const string StateToSit = "VersAssis";
        public const string StateToLie = "VersCouche";
        public const string StateToStand = "VersDebout";

        /// <summary>
        /// Durée du fondu entre deux animations.
        ///
        /// 0,18 s : assez pour que le passage se voie comme un mouvement et non comme une
        /// coupure, assez court pour qu'un ordre du doigt reste immédiat. Au-delà de 0,25
        /// le chien a l'air de flotter entre deux poses.
        /// </summary>
        private const float Blend = 0.18f;

        /// <summary>
        /// Vitesses au sol pour lesquelles les clips de locomotion ont été animés, mesurées
        /// sur leur mouvement racine avant qu'il soit figé. Elles servent à caler la
        /// cadence des pattes sur la vitesse réelle, pour que le pas colle au sol.
        /// </summary>
        private const float WalkClipSpeed = 1.31f;
        private const float RunClipSpeed = 4.93f;

        /// <summary>
        /// De combien le museau dépasse le pivot, chien à l'échelle 1, **pendant qu'il
        /// mange** — c'est là qu'il baisse la tête, et c'est cette position qui doit tomber
        /// sur la gamelle. Mesuré sur « snout_C0_0_joint » à mi-clip : 0,76 m devant, à
        /// 0,40 m du sol.
        ///
        /// Le pivot est au milieu du corps, pas au museau, et un chien fait deux mètres de
        /// long. Sans cette distance, « se placer à 55 cm de la gamelle » ne veut rien
        /// dire : il mangeait à un mètre d'elle.
        /// </summary>
        private const float MuzzleReach = 0.76f;

        /// <summary>
        /// L'ordre dans lequel le constructeur pose les états, donc l'ordre des clips du
        /// contrôleur. Il sert à retrouver la durée d'un clip par son état.
        /// </summary>
        /// <remarks>
        /// Les nouveaux états s'ajoutent **à la fin**. La durée d'un clip se retrouve par
        /// l'indice de son état dans ce tableau, apparié à l'ordre des clips du contrôleur :
        /// insérer au milieu décalerait toutes les durées suivantes sans la moindre erreur.
        /// </remarks>
        public static readonly string[] StateOrder =
        {
            StateIdle, StateWalk, StateRun, StateEat, StateReaction, StatePlay, StateShake,
            StateJump, StateSit, StateLie, StateStand, StateBeg,
            StateToSit, StateToLie, StateToStand,
            StateDrink, StateYawn, StateScratch, StateSniff, StateBark, StateDig, StateSleep,
            StateHop
        };

        private readonly Dictionary<string, SkinnedMeshRenderer> _parts =
            new Dictionary<string, SkinnedMeshRenderer>();

        private SkinnedMeshRenderer _activeBody;
        private MaterialPropertyBlock _block;

        public DogInstance Instance { get; private set; }
        public BreedDefinition Breed { get; private set; }
        public bool IsBound => Instance != null;

        /// <summary>
        /// Point juste au-dessus de la tête, où poser un effet visuel.
        ///
        /// Mesuré sur le maillage allumé plutôt que par une hauteur fixe : les races vont
        /// du shiba au husky, et une valeur en dur laisse le cœur flotter très au-dessus
        /// des petits chiens tout en le plantant dans le dos des grands.
        /// </summary>
        public Vector3 OverheadPoint
        {
            get
            {
                if (_activeBody == null)
                {
                    return transform.position + Vector3.up * 0.7f;
                }

                var bounds = _activeBody.bounds;
                return new Vector3(bounds.center.x, bounds.max.y + 0.18f, bounds.center.z);
            }
        }

        private void Awake()
        {
            if (animator == null)
            {
                animator = GetComponent<Animator>();
            }

            _block = new MaterialPropertyBlock();
            IndexParts();
        }

        /// <summary>
        /// Habille la coque pour un chien donné. Sûr à appeler en boucle sur le même
        /// objet : l'ancien maillage est éteint avant d'allumer le nouveau.
        /// </summary>
        /// <param name="growth">
        /// Facultatif. Si fourni, réduit l'échelle de race selon le stade de croissance
        /// du chien au moment du Bind (GDD §4.6, backlog point 4). Sans lui (agility,
        /// bain, élevage), le chien s'affiche à l'échelle adulte de sa race, comme avant
        /// ce ticket.
        /// </param>
        public void Bind(DogInstance instance, BreedDefinition breed, GrowthSettings growth = null)
        {
            if (instance == null || breed == null)
            {
                Debug.LogError($"[{name}] Bind appelé avec une instance ou une race nulle.", this);
                return;
            }

            Instance = instance;
            Breed = breed;

            if (_activeBody != null)
            {
                _activeBody.gameObject.SetActive(false);
                _activeBody = null;
            }

            if (!_parts.TryGetValue(breed.MeshObjectName, out var body))
            {
                Debug.LogError($"[{name}] Maillage « {breed.MeshObjectName} » absent de la coque. " +
                               $"Vérifier le champ meshObjectName de la race {breed.BreedId}.", this);
                return;
            }

            body.gameObject.SetActive(true);
            _activeBody = body;

            var coat = breed.GetCoat(instance.CoatIndex);

            if (coat != null)
            {
                body.sharedMaterial = coat;
            }

            // Tous les chiens Synty partagent le même squelette : c'est l'échelle qui
            // distingue un shiba d'un husky à l'écran, et maintenant aussi un chiot d'un
            // adulte de la même race (GDD §4.6). Foulée, saut, portée du museau et hauteur
            // des moustaches d'évitement sont tous proportionnels à cette échelle (voir
            // DogAgent, DogNavigation) : un chiot plus petit se déplace donc aussi plus
            // lentement et sonde plus bas, sans code séparé pour ça.
            var growthFactor = DogGrowth.GetScaleFactor(instance, growth, DateTime.UtcNow);
            transform.localScale = Vector3.one * (breed.GetScale() * growthFactor);
            name = $"Chien {instance.DisplayName} ({breed.BreedId})";

            // Une coque recyclée par le pool garderait sinon la pose du chien précédent.
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                EndRoutine();

                // Sans fondu ici, exprès : la coque vient d'être recyclée, il n'y a aucune
                // pose précédente avec laquelle mélanger, et fondre depuis celle du chien
                // d'avant se verrait comme un fantôme.
                animator.Play(StateIdle, 0, 0f);
            }
        }

        /// <summary>Éteint le chien avant son retour au pool.</summary>
        public void Unbind()
        {
            if (_activeBody != null)
            {
                _activeBody.gameObject.SetActive(false);
                _activeBody = null;
            }

            Instance = null;
            Breed = null;
            name = "Chien (libre)";
        }

        /// <summary>
        /// Active ou désactive un accessoire de la coque : collier, muselière, ou la
        /// collerette de vétérinaire. Les noms sont ceux des enfants du prefab Synty.
        /// </summary>
        public void SetAttachment(string attachmentName, bool visible)
        {
            if (_parts.TryGetValue(attachmentName, out var part))
            {
                part.gameObject.SetActive(visible);
            }
        }

        /// <summary>
        /// Montre exactement ces accessoires-là, et aucun autre.
        ///
        /// On éteint tout avant d'allumer : la coque est recyclée par le pool, et le chien
        /// précédent laisserait son gilet sur le suivant. C'est le même raisonnement que
        /// pour les maillages de race, et la même conséquence si on l'oublie.
        ///
        /// Le maillage de race n'est jamais touché : <see cref="IndexParts"/> les indexe
        /// tous ensemble, alors on épargne explicitement celui qui est allumé.
        /// </summary>
        public void ShowAccessories(IReadOnlyList<string> meshNames)
        {
            foreach (var pair in _parts)
            {
                if (pair.Value != null && pair.Value != _activeBody)
                {
                    pair.Value.gameObject.SetActive(false);
                }
            }

            if (meshNames == null)
            {
                return;
            }

            for (var i = 0; i < meshNames.Count; i++)
            {
                SetAttachment(meshNames[i], true);
            }
        }

        /// <summary>
        /// Vrai pendant une séquence qui a une fin et un rappel : le repas, aujourd'hui.
        /// Le repos et la marche n'en sont pas, ils durent tant qu'on ne dit rien.
        /// </summary>
        public bool IsBusy => _routine != null;

        private Coroutine _routine;
        private System.Action _pending;

        /// <summary>
        /// Termine la séquence en cours, quelle qu'en soit la raison.
        ///
        /// Le rappel en attente est levé **même quand la séquence est interrompue**. Il ne
        /// sert pas qu'à jouer une animation : c'est lui qui vide la gamelle, compte le
        /// soin et relance la promenade. L'avaler quand le joueur caresse le chien au
        /// milieu de son repas laissait la gamelle pleine pour toujours, le soin non
        /// compté, et le chien figé en pause — plus rien ne pouvait le nourrir ensuite.
        /// </summary>
        private void EndRoutine()
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }

            // Vidé avant l'appel : le rappel repasse souvent par PlayIdle, qui revient ici.
            var pending = _pending;
            _pending = null;
            pending?.Invoke();
        }

        /// <summary>
        /// Réaction à une caresse. Le chien revient à son repos tout seul : l'appelant
        /// n'a rien à ordonnancer, il caresse et c'est tout.
        ///
        /// Une caresse ne coupe pas un repas. C'est le geste le plus facile à déclencher
        /// par accident, et il tombait pile sur le chien qu'on venait d'envoyer manger.
        /// </summary>
        public void PlayReaction(float duration = 1.4f)
        {
            if (animator == null || IsBusy)
            {
                return;
            }

            _routine = StartCoroutine(TimedRoutine(StateReaction, duration, null));
        }

        /// <summary>
        /// Le chien joue-t-il vraiment son repos ?
        ///
        /// C'est la seule question qui permette à un composant d'ambiance de savoir s'il
        /// a le droit d'intervenir. « Ne rien faire » ne se déduit ni de l'agent, qui
        /// n'est pas toujours celui qui pilote, ni de <see cref="IsBusy"/>, qui ne
        /// couvre que les séquences à rappel : sur le parcours d'agility, la position est
        /// pilotée directement et le chien court sans qu'aucun des deux ne le signale.
        /// </summary>
        public bool IsResting =>
            animator != null && animator.runtimeAnimatorController != null &&
            animator.GetCurrentAnimatorStateInfo(0).IsName(StateIdle);

        public void PlayIdle() => Swap(StateIdle);
        public void PlayWalk() => Swap(StateWalk);
        public void PlayRun() => Swap(StateRun);

        /// <summary>
        /// Le saut. À jouer au moment de l'impulsion, pas à l'arrivée : c'est le clip qui
        /// porte l'essentiel de l'élévation, et il commence par un ramassé.
        /// </summary>
        public void PlayJump() => Swap(StateJump);

        /// <summary>
        /// Ce que le clip de saut fait tout seul, mesuré image par image sur la racine du
        /// squelette (<c>JumpClipProbe</c>). Pas de secondes ni de mètres devinés : le
        /// franchissement doit se caler sur ce que l'animation fait réellement, faute de
        /// quoi le code soulève le chien pendant que le clip le laisse à terre.
        ///
        /// Le pas d'échantillonnage est de 0,05 s, de 0 à la fin du clip.
        /// </summary>
        private static readonly float[] JumpRootHeight =
        {
            0.000f, 0.000f, 0.000f, 0.000f, 0.000f, 0.018f, 0.108f, 0.232f, 0.416f,
            0.619f, 0.822f, 1.008f, 1.161f, 1.265f, 1.303f, 1.275f, 1.195f, 1.073f,
            0.918f, 0.737f, 0.540f, 0.335f, 0.131f, 0.000f, 0.000f, 0.000f, 0.000f
        };

        /// <summary>
        /// Le petit saut, relevé de la même façon sur « Jump_Walking ».
        /// </summary>
        private static readonly float[] HopRootHeight =
        {
            0.000f, 0.000f, 0.000f, 0.000f, 0.000f, 0.013f, 0.047f, 0.097f, 0.155f,
            0.215f, 0.271f, 0.317f, 0.345f, 0.350f, 0.336f, 0.308f, 0.269f, 0.224f,
            0.175f, 0.126f, 0.081f, 0.043f, 0.015f, 0.001f, 0.000f, 0.000f, 0.000f,
            0.000f, 0.000f
        };

        /// <summary>Instant de l'impulsion du petit saut.</summary>
        public const float HopTakeoff = 0.25f;

        /// <summary>Instant de sa réception.</summary>
        public const float HopLanding = 1.18f;

        /// <summary>Durée passée en l'air, petit saut.</summary>
        public const float HopAir = HopLanding - HopTakeoff;

        /// <summary>Sommet des deux sauts, chien à l'échelle 1.</summary>
        public const float JumpApexHeight = 1.303f;
        public const float HopApexHeight = 0.350f;

        private const float JumpSample = 0.05f;

        /// <summary>Instant de l'impulsion dans le clip : la racine décolle.</summary>
        public const float JumpTakeoff = 0.25f;

        /// <summary>Instant de la réception : la racine est revenue au sol.</summary>
        public const float JumpLanding = 1.15f;

        /// <summary>Durée passée en l'air, à cadence normale.</summary>
        public const float JumpAir = JumpLanding - JumpTakeoff;

        /// <summary>
        /// De combien le clip soulève ce chien-ci à cet instant du clip, en mètres.
        ///
        /// À l'échelle du chien : ils partagent le squelette de 0,75 à 1,15, et un shiba
        /// ne saute pas aussi haut qu'un husky.
        /// </summary>
        public float JumpLiftAt(float clipTime) => LiftAt(JumpRootHeight, clipTime);

        /// <summary>Idem pour le petit saut.</summary>
        public float HopLiftAt(float clipTime) => LiftAt(HopRootHeight, clipTime);

        private float LiftAt(float[] curve, float clipTime)
        {
            var position = clipTime / JumpSample;
            var index = Mathf.FloorToInt(position);

            if (index < 0)
            {
                return 0f;
            }

            if (index >= curve.Length - 1)
            {
                return curve[curve.Length - 1] * transform.localScale.y;
            }

            var lift = Mathf.Lerp(curve[index], curve[index + 1], position - index);

            return lift * transform.localScale.y;
        }

        /// <summary>Le petit saut, joué en franchissant un cerceau ou en montant sur une table.</summary>
        public void PlayHop() => Swap(StateHop);


        /// <summary>
        /// Prend une pose, en passant par sa transition.
        ///
        /// Contrairement à <see cref="PlayTimed"/>, la séquence ne revient **pas** au
        /// repos : le chien reste assis tant qu'on ne lui demande rien d'autre, ce qui est
        /// tout l'intérêt d'un ordre. Le fondu seul suffirait à peu près, mais la
        /// transition donne le mouvement de l'arrière-train qui fait qu'on lit « il
        /// s'assoit » plutôt que « il a changé de pose ».
        /// </summary>
        public void PlayPose(string transition, string pose, System.Action onDone = null)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                onDone?.Invoke();
                return;
            }

            EndRoutine();
            _pending = onDone;
            _routine = StartCoroutine(PoseRoutine(transition, pose, onDone));
        }

        private System.Collections.IEnumerator PoseRoutine(string transition, string pose,
            System.Action onDone)
        {
            animator.CrossFadeInFixedTime(transition, Blend);

            var duration = GetClipLength(transition, 0.6f);
            yield return new WaitForSeconds(Mathf.Max(0.05f, duration - Blend));

            animator.CrossFadeInFixedTime(pose, Blend);

            _routine = null;
            _pending = null;
            onDone?.Invoke();
        }

        /// <summary>
        /// Le chien boit. Distinct du repas : l'écuelle d'eau jouait l'animation de la
        /// gamelle, ce qui donnait un chien qui mâche son eau.
        /// </summary>
        public void PlayDrink(System.Action onDone = null) =>
            PlayTimed(StateDrink, 0f, onDone);

        /// <summary>
        /// Joue une petite action qui a une fin, puis revient au repos. C'est la porte
        /// d'entrée de la variété de repos : bâiller, se gratter, renifler, aboyer.
        /// </summary>
        public void PlayAction(string state, System.Action onDone = null) =>
            PlayTimed(state, 0f, onDone);

        /// <summary>Le chien s'ébroue, à la fin d'un bain.</summary>
        public void PlayShake(float duration, System.Action onDone = null) =>
            PlayTimed(StateShake, duration, onDone);

        /// <summary>
        /// Vitesse au sol pour laquelle le clip de locomotion a été animé, en mètres par
        /// seconde, à l'échelle de ce chien.
        ///
        /// C'est elle qui doit décider de la vitesse de déplacement, et non l'inverse.
        /// Mesuré sur les clips du pack : la marche est animée pour 1,31 m/s et la course
        /// pour 4,93. On déplaçait le chien à 1,4 et 3,6 : les pattes patinaient, de 7 %
        /// au pas et de 27 % en course. Et comme tous les chiens partagent le squelette à
        /// l'échelle près, un shiba doit avancer moins vite qu'un husky pour la même
        /// foulée.
        /// </summary>
        /// <summary>
        /// À quelle distance d'un objet ce chien-ci doit s'arrêter pour l'avoir sous le
        /// museau. Un shiba s'approche de plus près qu'un husky, forcément : ils partagent
        /// le squelette à l'échelle près, qui va de 0,75 à 1,15.
        /// </summary>
        public float MuzzleDistance => MuzzleReach * transform.localScale.z;

        public float GetStrideSpeed(bool running)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return 0f;
            }

            // Les clips jouent désormais **sur place** : leur position racine a été figée
            // à l'import, sinon ils glissaient en avant puis revenaient d'un coup au
            // bouclage — un à-coup toutes les 0,80 s au pas. Du coup leur vitesse moyenne
            // vaut zéro et ne peut plus servir de référence.
            //
            // On garde donc la mesure faite **avant** de les figer. C'est un chiffre en
            // dur, mais un chiffre relevé : 1,31 m/s au pas, 4,93 au galop.
            var authored = running ? RunClipSpeed : WalkClipSpeed;
            return authored * transform.localScale.x;
        }

        /// <summary>
        /// Cale la cadence de l'animation sur la vitesse réelle. Un chien qui ralentit
        /// pour tourner doit ralentir ses pattes, sinon il patine dans le virage.
        /// </summary>
        public void SetStrideRate(float rate)
        {
            if (animator != null)
            {
                animator.speed = Mathf.Clamp(rate, 0.15f, 2.5f);
            }
        }

        /// <summary>
        /// Le chien secoue son jouet, puis revient à son repos. Même contrat que le repas :
        /// le rappel part même si la séquence est coupée, sinon la balle resterait
        /// accrochée à sa gueule pour toujours.
        /// </summary>
        public void PlayWithToy(System.Action onDone = null) =>
            PlayTimed(StatePlay, 0f, onDone);

        /// <summary>
        /// Le chien mange, puis revient à son repos tout seul. Une durée nulle ou négative
        /// fait durer le repas le temps du clip, ce qui vaut mieux qu'un chiffre en dur :
        /// à 2,4 s, l'animation de 170 images était coupée aux deux tiers.
        /// </summary>
        public void PlayEat(float duration, System.Action onDone = null) =>
            PlayTimed(StateEat, duration, onDone);

        /// <summary>
        /// Joue une animation qui a une fin, puis revient au repos et prévient.
        ///
        /// Une durée nulle ou négative fait durer la séquence le temps du clip, ce qui
        /// vaut mieux qu'un chiffre en dur : à 2,4 s, le repas de 5,67 s était coupé aux
        /// deux tiers.
        /// </summary>
        private void PlayTimed(string state, float duration, System.Action onDone)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                onDone?.Invoke();
                return;
            }

            EndRoutine();

            if (duration <= 0f)
            {
                duration = GetClipLength(state, 2f);
            }

            _pending = onDone;
            _routine = StartCoroutine(TimedRoutine(state, duration, onDone));
        }

        /// <summary>
        /// Durée du clip d'un état, en secondes. Le contrôleur porte un clip par état, et
        /// leurs noms coïncident avec le fichier source : c'est ce qui permet de retrouver
        /// la durée sans la coder en dur nulle part.
        /// </summary>
        private float GetClipLength(string state, float fallback)
        {
            var clips = animator.runtimeAnimatorController.animationClips;
            var index = System.Array.IndexOf(StateOrder, state);

            return index >= 0 && clips != null && index < clips.Length && clips[index] != null
                ? clips[index].length
                : fallback;
        }

        /// <summary>
        /// Passe à une animation qui dure, en fondu.
        ///
        /// `CrossFade` et non `Play` : `Play` coupe net sur la première image du nouvel
        /// état, ce qui est exactement l'à-coup qu'on cherche à supprimer. Le fondu mélange
        /// les deux poses pendant un cinquième de seconde et le passage se lit comme un
        /// mouvement.
        /// </summary>
        private void Swap(string state)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            EndRoutine();
            animator.CrossFadeInFixedTime(state, Blend);
        }

        private System.Collections.IEnumerator TimedRoutine(
            string state, float duration, System.Action onDone)
        {
            animator.CrossFadeInFixedTime(state, Blend);

            // Le retour au repos est amorcé **avant** la fin, pour que le fondu se termine
            // pile quand la séquence s'achève. Sans ça le chien tient sa dernière pose le
            // temps du mélange, et on voit un temps mort.
            yield return new WaitForSeconds(Mathf.Max(0f, duration - Blend));

            animator.CrossFadeInFixedTime(StateIdle, Blend);

            _routine = null;
            _pending = null;
            onDone?.Invoke();
        }

        /// <summary>
        /// Indexe tous les maillages une fois pour toutes et les éteint. La coque en
        /// contient une centaine entre les races et les accessoires ; les renderers
        /// désactivés ne coûtent rien, ils ne sont pas skinnés.
        /// </summary>
        private void IndexParts()
        {
            _parts.Clear();

            foreach (var part in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var key = part.gameObject.name;

                if (!_parts.ContainsKey(key))
                {
                    _parts.Add(key, part);
                }

                part.gameObject.SetActive(false);
            }
        }
    }
}
