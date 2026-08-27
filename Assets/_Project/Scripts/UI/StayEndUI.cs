using System.Collections.Generic;
using PensionRoyale.Dogs;
using PensionRoyale.Stays;
using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>
    /// L'écran de départ : quels chiens peuvent partir, et pour combien. Sans cet écran
    /// <see cref="PensionGame.EndStay"/> existe mais personne ne l'appelle jamais.
    ///
    /// Centré, pas dans un coin : contrairement à l'accueil, c'est une décision qui
    /// mérite l'attention, pas une file qu'on consulte en passant.
    ///
    /// La formule est affichée en clair (voir <see cref="StayPayment.ToString"/>), pas
    /// seulement le total : c'est le critère du ticket J1-15, un chiffre qui sort de
    /// nulle part ne se fait pas confiance.
    /// </summary>
    public class StayEndUI : MonoBehaviour
    {
        [SerializeField] private PensionRunner runner;

        private RectTransform _panel;
        private RectTransform _list;
        private readonly List<GameObject> _rows = new List<GameObject>();

        // PensionGame.Tick lève StayReady à chaque image tant qu'un séjour est
        // concluable : c'est un signal d'état, pas un évènement ponctuel. Sans cet
        // ensemble, chaque image reconstruirait le panneau pour rien.
        private readonly HashSet<string> _ready = new HashSet<string>();

        private void Awake() => Build();

        private void OnEnable()
        {
            if (runner != null)
            {
                runner.Changed += Refresh;

                if (runner.Game != null)
                {
                    runner.Game.StayReady += OnStayReady;
                    _subscribed = true;
                }
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (runner != null)
            {
                runner.Changed -= Refresh;

                if (runner.Game != null && _subscribed)
                {
                    runner.Game.StayReady -= OnStayReady;
                    _subscribed = false;
                }
            }
        }

        /// <summary>
        /// Ce que l'écran croit savoir. « Il ne se déclenche pas » a trois causes
        /// possibles — pas abonné, jamais prévenu, ou prévenu mais masqué — et rien à
        /// l'écran ne les distingue.
        /// </summary>
        public string Describe() =>
            $"[Départs] abonné : {_subscribed}, {_ready.Count} chien(s) prêt(s), " +
            $"panneau {(_panel != null && _panel.gameObject.activeSelf ? "allumé" : "éteint")}, " +
            $"gains en attente : {(runner != null && runner.HasPendingOfflineEarnings ? "oui" : "non")}";

        private bool _subscribed;

        /// <summary>
        /// S'abonne dès que la partie existe, et pas seulement à l'activation.
        ///
        /// C'est la cause de « l'écran des départs ne se déclenche pas » : l'abonnement
        /// était pris dans <c>OnEnable</c>, qui s'exécute avant que le runner ait chargé
        /// la partie. <c>runner.Game</c> valait alors null, la condition passait
        /// silencieusement à côté, et plus rien ne réessayait ensuite. Quatre séjours
        /// concluables, un écran qui ne l'a jamais su.
        ///
        /// Un booléen suffit à ce que ce test ne coûte rien une fois l'abonnement pris.
        /// </summary>
        private void Update()
        {
            if (_subscribed || runner == null || runner.Game == null)
            {
                return;
            }

            runner.Game.StayReady += OnStayReady;
            _subscribed = true;
        }

        private void OnStayReady(DogInstance dog)
        {
            // N'entraîne un Refresh que la première fois qu'on l'apprend : le chien
            // reste concluable image après image tant qu'il n'est pas rendu.
            if (_ready.Add(dog.Id))
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            if (runner == null || runner.Game == null)
            {
                return;
            }

            // Purge les chiens partis par un autre biais (adoption, etc.) : sans ça
            // un identifiant mort resterait affiché avec un paiement à zéro.
            _ready.RemoveWhere(id => runner.Game.FindDog(id) == null);

            foreach (var row in _rows)
            {
                Destroy(row);
            }

            _rows.Clear();

            // Un écran à la fois, et le retour passe devant.
            //
            // Les gains hors ligne et les départs occupent tous deux le centre de l'écran,
            // et les gains passent au premier plan en s'affichant : le panneau des départs
            // se retrouvait dessous, invisible, alors que quatre séjours étaient prêts à
            // être conclus. « Rendre le chien ne marche pas » était donc exact du point de
            // vue de la joueuse, sans qu'aucune ligne de la conclusion soit fautive.
            var waiting = runner.HasPendingOfflineEarnings;

            _panel.gameObject.SetActive(_ready.Count > 0 && !waiting);

            if (_ready.Count == 0 || waiting)
            {
                return;
            }

            // Et au premier plan : l'ordre de dessin d'un canevas suit l'ordre des enfants,
            // et les départs sont construits avant la boutique et le menu.
            _panel.SetAsLastSibling();

            _panel.sizeDelta = new Vector2(480f, 100f + _ready.Count * 176f);

            foreach (var dogId in _ready)
            {
                BuildRow(dogId);
            }
        }

        private void BuildRow(string dogId)
        {
            var dog = runner.Game.FindDog(dogId);

            if (dog == null || !runner.Game.Breeds.TryGet(dog.BreedId, out var breed))
            {
                return;
            }

            var stay = runner.Game.Save.FindStay(dogId);

            if (stay == null)
            {
                return;
            }

            var payment = StayPaymentCalculator.Compute(breed, stay, runner.Game.Prestige);

            var content = UIKit.Surface(_list, $"Départ {dog.DisplayName}",
                new Vector2(400f, 160f), UIKit.Cream, new Color(0.72f, 0.66f, 0.55f), 4f, false);

            var row = content.parent.gameObject;

            var name = UIKit.Label(content, $"{dog.DisplayName} part", 26, UIKit.Ink);
            name.rectTransform.anchorMin = new Vector2(0f, 1f);
            name.rectTransform.anchorMax = new Vector2(1f, 1f);
            name.rectTransform.pivot = new Vector2(0.5f, 1f);
            name.rectTransform.sizeDelta = new Vector2(0f, 32f);
            name.rectTransform.anchoredPosition = Vector2.zero;

            // La formule complète, terme par terme : c'est elle qui justifie le
            // total, pas l'inverse.
            var formula = UIKit.Label(content, payment.ToString(), 16,
                new Color(0.45f, 0.42f, 0.36f), TextAnchor.UpperLeft, FontStyle.Normal);
            formula.horizontalOverflow = HorizontalWrapMode.Wrap;
            formula.rectTransform.anchorMin = new Vector2(0f, 1f);
            formula.rectTransform.anchorMax = new Vector2(1f, 1f);
            formula.rectTransform.pivot = new Vector2(0.5f, 1f);
            formula.rectTransform.sizeDelta = new Vector2(0f, 62f);
            formula.rectTransform.anchoredPosition = new Vector2(0f, -36f);

            var button = UIKit.PillButton(content, $"Rendre · {payment.total} pièces",
                new Vector2(340f, 54f), UIKit.Gold, UIKit.GoldDark, UIKit.Ink,
                () => runner.EndStay(dogId));

            var buttonRect = button.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0.5f, 0f);
            buttonRect.anchorMax = new Vector2(0.5f, 0f);
            buttonRect.pivot = new Vector2(0.5f, 0f);
            buttonRect.anchoredPosition = new Vector2(0f, 6f);

            _rows.Add(row);
        }

        private void Build()
        {
            var canvas = GetComponentInParent<Canvas>();
            var parent = canvas != null ? canvas.transform : transform;

            var content = UIKit.Surface(parent, "Départs", new Vector2(480f, 200f),
                UIKit.Teal, UIKit.TealDark);

            _panel = content.parent.GetComponent<RectTransform>();
            _panel.anchorMin = new Vector2(0.5f, 0.5f);
            _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.anchoredPosition = Vector2.zero;

            var title = UIKit.Label(content, "SÉJOUR TERMINÉ", 22, Color.white, TextAnchor.MiddleCenter);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.sizeDelta = new Vector2(0f, 40f);
            title.rectTransform.anchoredPosition = Vector2.zero;

            _list = UIKit.Rect(content, "Liste", Vector2.zero);
            _list.anchorMin = Vector2.zero;
            _list.anchorMax = new Vector2(1f, 1f);
            _list.offsetMin = Vector2.zero;
            _list.offsetMax = new Vector2(0f, -48f);

            var layout = _list.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childControlWidth = false;
            layout.childAlignment = TextAnchor.UpperCenter;

            _panel.gameObject.SetActive(false);
        }
    }
}
