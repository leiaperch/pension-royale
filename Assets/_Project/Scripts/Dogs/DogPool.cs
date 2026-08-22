using System.Collections.Generic;
using UnityEngine;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Réserve de chiens prêts à l'emploi. Ticket J1-04.
    ///
    /// Toutes les instanciations ont lieu au chargement. En cours de partie, prendre un
    /// chien revient à réactiver une coque et à allumer le bon maillage, ce qui ne
    /// déclenche aucune allocation ni aucun pic de GC.
    ///
    /// Une seule coque suffit pour toutes les races (voir <see cref="DogView"/>), donc
    /// la réserve est homogène : pas besoin d'un pool par race.
    /// </summary>
    public class DogPool : MonoBehaviour
    {
        [SerializeField, Tooltip("Coque SK_Dog_ALL_01 munie d'un DogView.")]
        private DogView shellPrefab;

        [SerializeField, Tooltip("Nombre de coques créées au chargement. Le GDD §7.2 plafonne " +
                                 "à 8 chiens visibles simultanément.")]
        private int prewarmCount = 8;

        [SerializeField, Tooltip("Autoriser la réserve à s'agrandir si elle est vide. " +
                                 "Coûte un Instantiate en cours de partie, donc on le signale.")]
        private bool growWhenEmpty = true;

        [SerializeField, Tooltip("Facultatif. Si présent, les chiens sortis du pool sont " +
                                 "automatiquement suivis par le service des besoins.")]
        private NeedService needService;

        [SerializeField, Tooltip("Facultatif. Si présent, un chiot sorti du pool s'affiche " +
                                 "plus petit selon son stade de croissance (GDD §4.6). Sans " +
                                 "réglages, tous les chiens s'affichent à l'échelle adulte.")]
        private GrowthSettings growthSettings;

        private readonly Stack<DogView> _available = new Stack<DogView>();
        private readonly List<DogView> _inUse = new List<DogView>();

        public int AvailableCount => _available.Count;
        public int InUseCount => _inUse.Count;

        private void Awake()
        {
            if (shellPrefab == null)
            {
                Debug.LogError($"[{name}] Aucune coque assignée, le pool ne peut rien produire.", this);
                return;
            }

            for (var i = 0; i < prewarmCount; i++)
            {
                _available.Push(CreateShell());
            }
        }

        /// <summary>
        /// Sort un chien de la réserve et l'habille. Renvoie null seulement si la coque
        /// manque ou si la réserve est vide sans autorisation de grandir.
        /// </summary>
        public DogView Get(DogInstance instance, BreedDefinition breed, Vector3 position, Quaternion rotation)
        {
            DogView view;

            if (_available.Count > 0)
            {
                view = _available.Pop();
            }
            else if (growWhenEmpty && shellPrefab != null)
            {
                Debug.LogWarning($"[{name}] Réserve vide, création d'une coque supplémentaire " +
                                 $"en cours de partie. Augmenter prewarmCount au-delà de {prewarmCount}.", this);
                view = CreateShell();
            }
            else
            {
                Debug.LogError($"[{name}] Réserve vide et agrandissement interdit.", this);
                return null;
            }

            view.transform.SetPositionAndRotation(position, rotation);
            view.gameObject.SetActive(true);
            view.Bind(instance, breed, growthSettings);

            if (needService != null)
            {
                var gauges = view.GetComponent<DogNeedGauges>();

                if (gauges != null)
                {
                    gauges.Initialise(needService);
                }

                needService.Track(view);
            }

            _inUse.Add(view);
            return view;
        }

        /// <summary>Rend un chien à la réserve. Sans effet s'il n'en venait pas.</summary>
        public void Release(DogView view)
        {
            if (view == null || !_inUse.Remove(view))
            {
                return;
            }

            if (needService != null)
            {
                needService.Untrack(view);
            }

            view.Unbind();
            view.gameObject.SetActive(false);
            view.transform.SetParent(transform, false);
            _available.Push(view);
        }

        /// <summary>Rend tous les chiens en circulation, par exemple au changement de scène.</summary>
        public void ReleaseAll()
        {
            for (var i = _inUse.Count - 1; i >= 0; i--)
            {
                Release(_inUse[i]);
            }
        }

        private DogView CreateShell()
        {
            var view = Instantiate(shellPrefab, transform);
            view.gameObject.SetActive(false);
            view.name = "Chien (libre)";
            return view;
        }
    }
}
