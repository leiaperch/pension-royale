using UnityEngine;

namespace PensionRoyale.Audio
{
    /// <summary>
    /// Les sons du jeu, désignés par ce qu'ils veulent dire et non par leur fichier.
    ///
    /// C'est l'appelant qui compte : « une tâche vient d'être remplie » se lit dans le
    /// code du séjour, « ui_tache_cochee.ogg » non. Changer de fichier ne doit toucher
    /// qu'une ligne, ici.
    /// </summary>
    public enum GameSound
    {
        /// <summary>Toute tape de bouton. De loin le son le plus joué du jeu.</summary>
        Tape,

        Ouverture,
        Fermeture,

        /// <summary>Une tâche du séjour vient d'être remplie.</summary>
        TacheCochee,

        /// <summary>Action refusée : pas assez de prestige, pas assez de pièces.</summary>
        Refus,

        Selection,
        Pieces,

        /// <summary>La gamelle qu'on remplit.</summary>
        Gamelle,

        Brosse,

        /// <summary>Réception d'un saut d'agrès.</summary>
        Reception,

        AgilityParfait,
        AgilityBien,
        AgilityRate,
        Medaille
    }

    /// <summary>
    /// Joue les sons, où qu'on soit dans le jeu.
    ///
    /// Elle s'installe toute seule au démarrage plutôt que d'être posée par les
    /// constructeurs de scène. C'est un écart assumé à la règle du projet, et il a une
    /// raison : il y a **six scènes**, et une seule oubliée donnerait une pièce muette
    /// sans qu'aucune erreur ne le dise. Le son est exactement le genre de chose dont
    /// l'absence ne se remarque pas en relisant du code.
    ///
    /// Les clips passent donc par <c>Resources</c>, ce qu'on évite d'ordinaire — ils sont
    /// chargés au lancement et jamais déchargés. Quinze fichiers pour 208 Ko : le coût est
    /// mesuré, et il achète de n'avoir à toucher aucun constructeur.
    /// </summary>
    [DisallowMultipleComponent]
    public class GameAudio : MonoBehaviour
    {
        /// <summary>
        /// Le fichier de chaque son, dans le même ordre que <see cref="GameSound"/>.
        /// Un test vérifie que chacun se charge : renommer un fichier sans toucher cette
        /// table donnerait un son muet, et rien d'autre.
        /// </summary>
        private static readonly string[] Files =
        {
            "ui_tape",
            "ui_ouvre",
            "ui_ferme",
            "ui_tache_cochee",
            "ui_refus",
            "ui_selection",
            "pieces",
            "gamelle_pose",
            "brosse",
            "reception_herbe",
            "agility_parfait",
            "agility_bien",
            "agility_rate",
            "medaille"
        };

        /// <summary>Le dossier des sons, sous un dossier « Resources ».</summary>
        public const string Folder = "Audio";

        /// <summary>
        /// Combien de sons peuvent se superposer. Six suffisent : quatre chiens qui
        /// franchissent un agrès chacun leur tour, plus une tape et son écho d'interface.
        /// Au-delà, ce n'est plus un jeu de gestion, c'est une alarme.
        /// </summary>
        private const int Voices = 6;

        private static GameAudio _instance;

        private AudioClip[] _clips;
        private AudioSource[] _sources;
        private int _next;

        /// <summary>
        /// Le volume général. À zéro, rien ne joue — ce qui est le comportement voulu en
        /// test et sur un banc d'essai.
        /// </summary>
        public static float Volume { get; set; } = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (_instance != null)
            {
                return;
            }

            var host = new GameObject("Sons");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<GameAudio>();
        }

        private void Awake()
        {
            _instance = this;
            _clips = new AudioClip[Files.Length];

            for (var i = 0; i < Files.Length; i++)
            {
                _clips[i] = Resources.Load<AudioClip>($"{Folder}/{Files[i]}");

                if (_clips[i] == null)
                {
                    Debug.LogWarning($"[Sons] Introuvable : Resources/{Folder}/{Files[i]}");
                }
            }

            _sources = new AudioSource[Voices];

            for (var i = 0; i < Voices; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;

                // En 2D : la pension se regarde de loin, et un son spatialisé sur un chien
                // à douze mètres s'entendrait à peine. Ce qui compte est qu'on entende que
                // le geste a marché, pas d'où il vient.
                source.spatialBlend = 0f;
                _sources[i] = source;
            }
        }

        /// <summary>
        /// Joue un son. Sans faire de bruit si personne n'a encore installé le service,
        /// ce qui arrive dans les tests et au banc d'essai.
        /// </summary>
        public static void Play(GameSound sound, float volume = 1f)
        {
            if (_instance == null || Volume <= 0f)
            {
                return;
            }

            _instance.PlayClip((int)sound, volume * Volume);
        }

        /// <summary>
        /// Joue un son au plus une fois toutes les <paramref name="seconds"/> secondes.
        /// Le brossage compte ses allers-retours à la dizaine : sans ce frein, il déclenche
        /// un son par image et produit un grésillement, pas un coup de brosse.
        /// </summary>
        public static void PlayThrottled(GameSound sound, ref float nextTime, float seconds,
            float volume = 1f)
        {
            if (Time.time < nextTime)
            {
                return;
            }

            nextTime = Time.time + seconds;
            Play(sound, volume);
        }

        private void PlayClip(int index, float volume)
        {
            if (_clips == null || index < 0 || index >= _clips.Length || _clips[index] == null)
            {
                return;
            }

            // Tour de rôle plutôt que « la première libre » : chercher une source libre
            // coûte une boucle à chaque son, et couper la plus ancienne est exactement ce
            // qu'on veut quand ça se bouscule.
            var source = _sources[_next];
            _next = (_next + 1) % _sources.Length;

            source.PlayOneShot(_clips[index], Mathf.Clamp01(volume));
        }
    }
}
