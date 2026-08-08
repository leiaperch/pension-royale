using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PensionRoyale.Audio
{
    /// <summary>Les morceaux, désignés par le lieu qu'ils accompagnent.</summary>
    public enum MusicTrack
    {
        Aucune,
        Menu,
        Pension,
        Jardin,
        Bain,
        Nurserie
    }

    /// <summary>
    /// La musique, et le passage de l'une à l'autre.
    ///
    /// Elle suit la scène toute seule, sans qu'aucun constructeur ait à la déclarer : le
    /// nom de la scène suffit à dire quel morceau va dessus. Le jardin fait exception,
    /// parce qu'il est une pièce de la pension et non une scène — c'est
    /// <see cref="Menu.RoomTour"/> qui le signale en changeant de point de vue.
    ///
    /// Le passage se fait en fondu croisé sur une seconde et demie. Une coupe franche est
    /// audible même quand on ne l'écoute pas, et c'est exactement ce qu'on ne veut pas
    /// d'une musique de fond : qu'on la remarque.
    /// </summary>
    [DisallowMultipleComponent]
    public class GameMusic : MonoBehaviour
    {
        public const string Folder = "Musique";

        /// <summary>Le fichier de chaque morceau, dans l'ordre de l'énumération.</summary>
        private static readonly string[] Files =
        {
            null,
            "menu",
            "pension",
            "jardin",
            "bain",
            "nurserie"
        };

        /// <summary>
        /// Durée du fondu. Une seconde et demie : le temps d'une porte qu'on referme, et
        /// assez court pour qu'entrer au jardin ne se joue pas sur la musique du couloir.
        /// </summary>
        private const float Fade = 1.5f;

        private static GameMusic _instance;

        private AudioSource _a;
        private AudioSource _b;
        private bool _onA;
        private Coroutine _swap;

        /// <summary>Le morceau en cours.</summary>
        public static MusicTrack Current { get; private set; }

        /// <summary>Volume de la musique, nettement sous celui des effets.</summary>
        public static float Volume { get; set; } = 0.45f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (_instance != null)
            {
                return;
            }

            var host = new GameObject("Musique");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<GameMusic>();
        }

        private void Awake()
        {
            _instance = this;
            _a = Make();
            _b = Make();

            SceneManager.activeSceneChanged += OnSceneChanged;
            Play(ForScene(SceneManager.GetActiveScene().name));
        }

        private void OnDestroy() => SceneManager.activeSceneChanged -= OnSceneChanged;

        private AudioSource Make()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            return source;
        }

        /// <summary>
        /// Le morceau d'une scène. Le parcours d'agility n'a pas encore le sien — il lui
        /// faut un morceau à 90 BPM, pour que le slalom, dont les portes sont espacées de
        /// 673 ms, tombe sur le temps. En attendant, celui du jardin fait l'affaire : c'est
        /// le même dehors, et le silence serait pire.
        /// </summary>
        public static MusicTrack ForScene(string sceneName) => sceneName switch
        {
            "MainMenu" => MusicTrack.Menu,
            "Pension" => MusicTrack.Pension,
            "Bain" => MusicTrack.Bain,
            "Elevage" => MusicTrack.Nurserie,
            "Agility" => MusicTrack.Jardin,
            _ => MusicTrack.Aucune
        };

        private void OnSceneChanged(Scene from, Scene to) => Play(ForScene(to.name));

        /// <summary>
        /// Lance un morceau. Sans rien faire s'il tourne déjà : le jardin le redemande à
        /// chaque coup de flèche, et le relancer le ferait repartir du début à chaque fois.
        /// </summary>
        public static void Play(MusicTrack track)
        {
            if (_instance == null || Current == track)
            {
                return;
            }

            Current = track;
            _instance.Swap(track);
        }

        private void Swap(MusicTrack track)
        {
            var clip = Files[(int)track] != null
                ? Resources.Load<AudioClip>($"{Folder}/{Files[(int)track]}")
                : null;

            if (Files[(int)track] != null && clip == null)
            {
                Debug.LogWarning($"[Musique] Introuvable : Resources/{Folder}/{Files[(int)track]}");
            }

            if (_swap != null)
            {
                StopCoroutine(_swap);
            }

            _swap = StartCoroutine(FadeTo(clip));
        }

        private IEnumerator FadeTo(AudioClip clip)
        {
            var outgoing = _onA ? _a : _b;
            var incoming = _onA ? _b : _a;
            _onA = !_onA;

            incoming.clip = clip;
            incoming.volume = 0f;

            if (clip != null)
            {
                incoming.Play();
            }

            var from = outgoing.volume;

            for (var t = 0f; t < Fade; t += Time.unscaledDeltaTime)
            {
                var k = t / Fade;
                outgoing.volume = Mathf.Lerp(from, 0f, k);
                incoming.volume = clip != null ? Mathf.Lerp(0f, Volume, k) : 0f;
                yield return null;
            }

            outgoing.Stop();
            outgoing.clip = null;
            incoming.volume = clip != null ? Volume : 0f;
            _swap = null;
        }
    }
}
