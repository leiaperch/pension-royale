using System;
using System.Collections.Generic;
using PensionRoyale.Dogs;
using PensionRoyale.Stays;
using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>
    /// La fiche du pensionnaire. Ticket J1-07.
    ///
    /// L'écran le plus important du jeu : c'est là que le passé du chien explique la liste
    /// de tâches. Traité comme un objet posé sur un comptoir, carton clair sur fond
    /// sombre, conformément à l'identité visuelle.
    ///
    /// Construite en code parce qu'elle n'a aucune image à charger : des aplats, du texte
    /// et des cases à cocher.
    ///
    /// **Elle ne s'ouvre que si on le demande.** Elle s'ouvrait jusqu'ici sur
    /// <see cref="PensionRunner.SelectionChanged"/>, or cet évènement est levé aussi bien
    /// par le doigt que par la caméra, qui choisit toute seule le chien de la pièce
    /// regardée : la fiche s'affichait donc en permanence, sur 680×900 unités, par-dessus
    /// le bandeau des pièces. Rien dans l'évènement ne permet de distinguer les deux cas
    /// — <c>Select(view, moveCamera)</c> connaît la différence mais ne la transmet pas, et
    /// il sort avant de lever l'évènement quand le chien tapoté est déjà sélectionné, ce
    /// qui est justement le cas le plus fréquent. Le dépliage passe donc par un onglet
    /// compact qui ne porte que le nom du chien, en bas à gauche, en miroir du bouton de
    /// menu en bas à droite.
    /// </summary>
    public class DogSheetUI : MonoBehaviour
    {
        [SerializeField] private PensionRunner runner;
        [SerializeField] private Font font;

        [SerializeField, Tooltip("Facultatif. Si présent, un bouton « Dresser » ouvre le " +
                                 "mini-jeu de dressage (GDD §4.3, backlog point 3) sur le " +
                                 "chien sélectionné.")]
        private DressageUI dressage;

        [SerializeField, Tooltip("Facultatif. Si présent, la fiche affiche le stade de " +
                                 "croissance du chien (GDD §4.6) à côté de sa race. Sans " +
                                 "réglages, tous les chiens se lisent adultes.")]
        private GrowthSettings growthSettings;

        [Header("Couleurs, voir l'identité visuelle")]
        [SerializeField] private Color card = new Color(0.96f, 0.94f, 0.89f);
        [SerializeField] private Color ink = new Color(0.09f, 0.13f, 0.11f);
        [SerializeField] private Color muted = new Color(0.43f, 0.41f, 0.35f);
        [SerializeField] private Color done = new Color(0.58f, 0.68f, 0.55f);
        [SerializeField] private Color teal = new Color(0.18f, 0.71f, 0.77f);

        private RectTransform _panel;
        private RectTransform _card;
        private VerticalLayoutGroup _cardLayout;
        private GameObject _tab;
        private Text _tabLabel;
        private bool _open;
        private Text _name;
        private Text _breed;
        private Text _story;
        private Text _temperament;
        private Button _outdoor;
        private Text _outdoorLabel;
        private RectTransform _taskList;
        private GameObject _trainButton;
        private RectTransform _needList;
        private readonly List<Image> _needBars = new List<Image>();
        private readonly List<GameObject> _taskRows = new List<GameObject>();

        private void Awake()
        {
            font = UIKit.Font;
            Build();
            Refresh();
        }

        private void OnEnable()
        {
            if (runner == null)
            {
                return;
            }

            runner.SelectionChanged += OnSelectionChanged;
            runner.DogTapped += OnDogTapped;
            runner.Changed += Refresh;
            runner.ModeChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (runner == null)
            {
                return;
            }

            runner.SelectionChanged -= OnSelectionChanged;
            runner.DogTapped -= OnDogTapped;
            runner.Changed -= Refresh;
            runner.ModeChanged -= Refresh;
        }

        /// <summary>
        /// La sélection a changé : la fiche se referme, quoi qu'il arrive. La caméra
        /// choisit le chien de la pièce qu'elle regarde ; laisser la fiche ouverte
        /// reviendrait à la rouvrir toute seule à chaque coup de flèche, ce qu'on cherche
        /// précisément à éviter.
        /// </summary>
        private void OnSelectionChanged(DogView view)
        {
            _open = false;
            Refresh();
        }

        /// <summary>
        /// Le doigt s'est posé sur le chien : c'est une demande de voir sa fiche, et c'est
        /// le geste le plus naturel pour ça. L'onglet reste là pour ceux qui préfèrent
        /// viser un bouton, et pour les chiens difficiles à toucher.
        /// </summary>
        private void OnDogTapped(DogView view)
        {
            if (view != null && view.IsBound)
            {
                // Seulement à l'ouverture : la fiche se rafraîchit à chaque changement, et
                // sonner à chaque fois donnerait un cliquetis permanent.
                if (!_open)
                {
                    Audio.GameAudio.Play(Audio.GameSound.Ouverture);
                }

                _open = true;
                Refresh();
            }
        }

        /// <summary>Sort le chien au jardin, ou l'y reprend.</summary>
        private void ToggleOutdoor()
        {
            var view = runner != null ? runner.Selected : null;

            if (view == null || !view.IsBound)
            {
                return;
            }

            if (runner.IsOutside(view))
            {
                runner.BringBack(view);
            }
            else
            {
                runner.TakeOutside(view);
            }

            Refresh();
        }

        /// <summary>
        /// Emmène le chien au parcours d'agility. On le rentre d'abord s'il était dehors :
        /// il reviendrait sinon du concours dans un jardin où la sauvegarde le croit
        /// encore, et la pension le reposerait dans l'herbe sans que sa chambre le sache.
        /// </summary>
        private void SendToAgility()
        {
            var view = runner != null ? runner.Selected : null;

            if (view == null || !view.IsBound)
            {
                return;
            }

            if (runner.IsOutside(view))
            {
                runner.BringBack(view);
            }

            runner.SendToAgility(view);
        }

        /// <summary>
        /// Ouvre le dressage sur le chien sélectionné. Contrairement au concours, aucune
        /// scène à charger : l'écran se pose sur la chambre, il suffit de le montrer.
        /// </summary>
        private void SendToDressage()
        {
            var view = runner != null ? runner.Selected : null;

            if (view == null || !view.IsBound || dressage == null)
            {
                return;
            }

            // La fiche se replie derrière : le dressage est le seul écran du jeu dont le
            // sujet est le chien lui-même, et la fiche lui mange la moitié de la pièce.
            // C'est aussi ce qui distingue « ouvrir un écran » de « poser un panneau
            // par-dessus le précédent ».
            Hide();
            dressage.Open(view);
        }

        private void Toggle()
        {
            _open = !_open;

            Audio.GameAudio.Play(_open
                ? Audio.GameSound.Ouverture
                : Audio.GameSound.Fermeture);

            Refresh();
        }

        /// <summary>
        /// Déplie la fiche. Pendant du <see cref="Hide"/>, et le seul moyen d'y arriver
        /// autrement qu'au doigt — ce dont un diagnostic a besoin pour la photographier.
        /// </summary>
        public void Show()
        {
            _open = true;
            Refresh();
        }

        public void Hide()
        {
            _open = false;
            Refresh();
        }

        private void Refresh()
        {
            var view = runner != null ? runner.Selected : null;

            // Pendant qu'on aménage, la fiche et son onglet s'effacent : aménager, c'est
            // regarder la pièce, et la fiche couvre le tiers droit de l'écran.
            var furnishing = runner != null && runner.IsFurnishing;

            if (furnishing || view == null || !view.IsBound || runner.Game == null)
            {
                _open = false;
                _tab.SetActive(false);
                _panel.gameObject.SetActive(false);
                runner?.SetSheetOpen(false);
                return;
            }

            _tab.SetActive(true);
            _tabLabel.text = view.Instance.DisplayName;
            _panel.gameObject.SetActive(_open);

            // Sans dressage assigné, le bouton n'aurait rien à ouvrir : mieux vaut ne pas
            // le montrer que le laisser s'enfoncer sous le doigt sans effet.
            _trainButton.SetActive(dressage != null);

            if (_open)
            {
                // Un écran à la fois, dans les deux sens : ouvrir une fiche referme le
                // carnet, qui occupe tout l'écran.
                FindFirstObjectByType<CodexUI>()?.Close();
                _panel.SetAsLastSibling();
            }

            // La navigation s'efface tant que la fiche est dépliée : elle recouvre la
            // flèche droite, qui resterait à moitié visible et intapable.
            runner.SetSheetOpen(_open);

            if (!_open)
            {
                return;
            }

            var dog = view.Instance;
            var stay = runner.Game.Save.FindStay(dog.Id);

            _name.text = dog.DisplayName;

            var breedName = view.Breed != null ? view.Breed.DisplayName : dog.BreedId;
            var stage = DogGrowth.GetStage(dog, growthSettings, DateTime.UtcNow);

            // Affiché seulement une fois que le chien a un stade à montrer : sans
            // réglages assignés, tout le monde se lirait « Adulte », ce qui n'apprend
            // rien et alourdirait la fiche de tous les pensionnaires pour rien.
            _breed.text = growthSettings != null
                ? $"{breedName}  ·  {DogGrowth.Describe(stage)}"
                : breedName;

            // Le tempérament est propre à ce chien : deux résidents de même race ne
            // disent plus la même chose ici.
            var t = dog.GetTemperament(view.Breed);
            _temperament.text = $"{t.DescribeEnergy}  ·  {t.DescribeSociability}" +
                                $"\n{t.DescribeDominance}";

            RefreshNeeds(dog);

            var background = runner.Game.GetBackground(dog.Id);
            _story.text = background != null && !string.IsNullOrEmpty(background.Text)
                ? $"« {background.Text} »"
                : string.Empty;

            RebuildTasks(stay);
            RefreshOutdoor(view);
        }

        /// <summary>
        /// Le bouton du jardin. C'est le seul endroit du jeu où l'on court après une balle,
        /// et rien n'y menait : le jardin est une pièce sans chambre, donc sans occupant,
        /// donc sans outils. Sortir un chien lui donne aussi sa promenade.
        /// </summary>
        private void RefreshOutdoor(DogView view)
        {
            if (_outdoor == null)
            {
                return;
            }

            _outdoor.gameObject.SetActive(runner.CanGoOutside);
            _outdoorLabel.text = runner.IsOutside(view) ? "Rentrer" : "Sortir au jardin";
        }

        private void RefreshNeeds(DogInstance dog)
        {
            for (var i = 0; i < _needBars.Count; i++)
            {
                var value = dog.GetNeed((NeedType)i);
                _needBars[i].fillAmount = value;

                // Corail sous 30 % : c'est le seul moment où cette couleur apparaît,
                // donc elle veut dire quelque chose.
                _needBars[i].color = value <= 0.3f ? UIKit.Coral : UIKit.Gold;
            }
        }

        private void RebuildTasks(StayRecord stay)
        {
            foreach (var row in _taskRows)
            {
                Destroy(row);
            }

            _taskRows.Clear();

            if (stay == null)
            {
                return;
            }

            for (var i = 0; i < stay.Tasks.Count; i++)
            {
                var task = stay.Tasks[i];
                var row = new GameObject($"Tâche {task.Type}", typeof(RectTransform));
                row.transform.SetParent(_taskList, false);

                var rect = row.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(0f, 44f);

                var layout = row.AddComponent<HorizontalLayoutGroup>();
                layout.spacing = 12f;
                layout.childAlignment = TextAnchor.MiddleLeft;
                layout.childForceExpandWidth = false;
                layout.childControlWidth = false;

                rect.sizeDelta = new Vector2(0f, 58f);

                // La case cochée est le seul endroit où le vert apparaît.
                var tick = MakeText(row.transform, task.IsDone ? "✓" : "○", 30,
                    task.IsDone ? done : muted);
                tick.GetComponent<RectTransform>().sizeDelta = new Vector2(32f, 46f);
                tick.alignment = TextAnchor.MiddleCenter;

                var label = MakeText(row.transform,
                    task.TargetCount > 1 ? $"{task.Label}  ({task.DoneCount}/{task.TargetCount})" : task.Label,
                    21, task.IsDone ? muted : ink);
                label.GetComponent<RectTransform>().sizeDelta = new Vector2(330f, 46f);

                // Le bouton de soin, sur la ligne de la tâche : on lit ce qu'il faut
                // faire et on le fait au même endroit, sans chercher ailleurs.
                if (!task.IsDone)
                {
                    var type = task.Type;
                    UIKit.PillButton(row.transform, PensionGame.CareLabel(type),
                        new Vector2(150f, 46f), UIKit.Gold, UIKit.GoldDark, UIKit.Ink,
                        () => runner.Care(type));
                }

                _taskRows.Add(row);
            }

            FitToContent(stay.Tasks.Count);
        }

        /// <summary>
        /// Ajuste la hauteur de la fiche à ce qu'elle contient vraiment.
        ///
        /// La liste des tâches avait une hauteur **fixe** de 300 points, dimensionnée pour
        /// les trois ou quatre tâches d'un séjour ordinaire. Un séjour à cinq tâches en
        /// demande 306, et comme le carton empile ses enfants sans jamais mesurer si ça
        /// rentre, la dernière ligne et son bouton sortaient par le bas — ils se posaient
        /// sur les deux boutons du pied de fiche, puis sur le bouton « Boutique ».
        ///
        /// Un panneau de taille fixe qui reçoit un contenu de taille variable finit
        /// toujours par déborder ; la seule question est quand. La liste des tâches est
        /// donc devenue une zone **défilante** (<see cref="BuildTaskList"/>) : sa fenêtre
        /// garde une hauteur fixe quel que soit le nombre de tâches, et c'est elle — pas
        /// son contenu, qui continue de grandir derrière le masque — que la boucle
        /// ci-dessous compte parmi les enfants du carton. La hauteur de la fiche ne dépend
        /// donc plus du nombre de tâches ; le clamp qui suit reste en filet de sécurité
        /// pour un futur enfant qu'on oublierait de border de la même façon.
        /// </summary>
        private void FitToContent(int taskCount)
        {
            if (_taskList == null || _card == null || _panel == null)
            {
                return;
            }

            const float rowHeight = 58f;
            const float rowSpacing = 4f;

            // Le contenu défilant, lui, grandit toujours avec le nombre de tâches : c'est
            // ce qui donne au `ScrollRect` de quoi défiler au-delà de sa fenêtre.
            _taskList.sizeDelta = new Vector2(540f, Mathf.Max(TaskViewportHeight,
                taskCount * rowHeight + Mathf.Max(0, taskCount - 1) * rowSpacing));

            // La hauteur se compte sur les enfants eux-mêmes, et non en demandant sa
            // hauteur préférée à la mise en page.
            //
            // `GetPreferredHeight` sur ce carton renvoie une valeur bien trop basse : ses
            // enfants ne déclarent aucune hauteur préférée — le groupe est en
            // `childControlHeight = false`, chacun garde la sienne — et la mise en page
            // additionne donc des zéros. La fiche se refermait sur deux tâches, le masque
            // coupant proprement tout le reste.
            // En flottant, et non en entier : les marges d'un RectOffset sont des int, et
            // laisser l'inférence choisir faisait un compteur entier auquel on ajoute
            // ensuite des hauteurs fractionnaires.
            var wanted = (float)(_cardLayout.padding.top + _cardLayout.padding.bottom);
            var children = 0;

            foreach (RectTransform child in _card)
            {
                if (!child.gameObject.activeSelf)
                {
                    continue;
                }

                wanted += child.sizeDelta.y;
                children++;
            }

            wanted += Mathf.Max(0, children - 1) * _cardLayout.spacing + FooterHeight;

            // Bornée : au-delà, la fiche passerait sous le bandeau de pièces, en haut à
            // droite. Le masque coupe alors proprement plutôt que d'empiéter.
            _panel.sizeDelta = new Vector2(_panel.sizeDelta.x, Mathf.Clamp(wanted, 520f, 900f));
        }

        // ------------------------------------------------------------- construction

        /// <summary>
        /// La bande du bas, réservée à la rangée d'actions. Leur hauteur (56), leur marge
        /// au bord (8), et de quoi respirer entre elles et le texte.
        /// </summary>
        private const float FooterHeight = 82f;

        /// <summary>
        /// Hauteur de la fenêtre des tâches, fixe quel que soit le nombre de tâches — voir
        /// <see cref="FitToContent"/>. Au-delà, on défile plutôt que d'agrandir la fiche.
        ///
        /// 176, et non une valeur ronde : c'est tout ce qui reste une fois retranchés du
        /// plafond de 900 les autres éléments du carton, fixes eux aussi (476 de contenu,
        /// 110 d'entre-deux à 10 chacun, 56 de marge intérieure, 82 de pied de fiche). Le
        /// dépasser referait grandir la fiche sous le bandeau de pièces, ce que le plafond
        /// existe justement pour empêcher.
        /// </summary>
        private const float TaskViewportHeight = 176f;

        private void Build()
        {
            var canvas = GetComponentInParent<Canvas>();

            var outer = UIKit.Surface(canvas != null ? canvas.transform : transform,
                "Fiche", new Vector2(680f, 900f), UIKit.Teal, UIKit.TealDark);

            var panelObject = UIKit.Surface(outer, "Carton", new Vector2(620f, 820f),
                UIKit.Cream, new Color(0.72f, 0.66f, 0.55f), 4f, false).gameObject;

            _panel = outer.parent.GetComponent<RectTransform>();
            var inner = panelObject.GetComponent<RectTransform>();
            _card = inner;
            inner.anchorMin = Vector2.zero;
            inner.anchorMax = Vector2.one;

            // Filet de sécurité : ce qui déborderait malgré l'ajustement est **coupé** au
            // bord du carton plutôt que dessiné par-dessus le reste de l'écran. Une ligne
            // de tâche qui s'échappait allait se poser sur le bouton « Boutique », en bas
            // à droite, où plus rien n'indiquait à quoi elle appartenait.
            panelObject.AddComponent<RectMask2D>();

            // Le carton s'arrête au-dessus des boutons du bas au lieu de descendre
            // jusqu'au bord du cadre.
            //
            // Il le remplissait entièrement, et les deux boutons posés par-dessus
            // recouvraient la dernière ligne de la liste des tâches : « Le brosser 4 fois »
            // et son bouton disparaissaient derrière « Sortir au jardin ». Augmenter la
            // marge basse du carton n'y aurait rien fait, ses enfants étant empilés depuis
            // le haut — c'est la hauteur du carton qu'il faut réduire, pas son
            // remplissage.
            inner.offsetMin = new Vector2(0f, FooterHeight);
            inner.offsetMax = Vector2.zero;

            // Ancrée à droite : la moitié gauche reste libre pour voir le chien dont on
            // lit la fiche.
            _panel.anchorMin = new Vector2(1f, 0.5f);
            _panel.anchorMax = new Vector2(1f, 0.5f);
            _panel.pivot = new Vector2(1f, 0.5f);
            // Descendue de quarante points : centrée, une fiche de 900 de haut vient
            // toucher le bandeau de pièces, qui occupe le coin haut droit.
            _panel.anchoredPosition = new Vector2(-32f, -40f);

            // La fiche est opaque au doigt. UIKit pose ses images en
            // raycastTarget = false : sans ce bloqueur, un tapotement sur le carton
            // traverse jusqu'à la caméra, qui le prend pour une sélection dans la pièce.
            var blocker = _panel.gameObject.AddComponent<Image>();
            blocker.color = Color.clear;
            blocker.raycastTarget = true;

            BuildTab(canvas != null ? canvas.transform : transform);
            BuildActionRow(outer);

            var layout = _cardLayout = panelObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(32, 32, 28, 28);
            layout.spacing = 10f;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = false;
            layout.childAlignment = TextAnchor.UpperLeft;

            MakeText(panelObject.transform, "PENSIONNAIRE", 18, muted).GetComponent<RectTransform>()
                .sizeDelta = new Vector2(560f, 28f);

            _name = MakeText(panelObject.transform, "—", 52, ink);
            _name.GetComponent<RectTransform>().sizeDelta = new Vector2(540f, 76f);

            _breed = MakeText(panelObject.transform, "—", 22, muted);
            _breed.GetComponent<RectTransform>().sizeDelta = new Vector2(560f, 34f);

            MakeRule(panelObject.transform);

            // Le tempérament en mots : « Pile électrique » se lit d'un coup d'œil,
            // « énergie 0,92 » demande une conversion mentale.
            _temperament = MakeText(panelObject.transform, "", 21, teal);
            _temperament.GetComponent<RectTransform>().sizeDelta = new Vector2(540f, 66f);

            MakeRule(panelObject.transform);

            MakeText(panelObject.transform, "SES BESOINS", 17, muted).GetComponent<RectTransform>()
                .sizeDelta = new Vector2(540f, 26f);

            _needList = UIKit.Rect(panelObject.transform, "Besoins", new Vector2(540f, 86f));
            var needLayout = _needList.gameObject.AddComponent<VerticalLayoutGroup>();
            needLayout.spacing = 5f;
            needLayout.childForceExpandHeight = false;
            needLayout.childControlHeight = false;
            needLayout.childForceExpandWidth = false;
            needLayout.childControlWidth = false;

            var needNames = new[] { "Propreté", "Faim", "Jeu", "Toilettage" };

            for (var i = 0; i < needNames.Length; i++)
            {
                var line = UIKit.Rect(_needList, needNames[i], new Vector2(540f, 18f));
                var lineLayout = line.gameObject.AddComponent<HorizontalLayoutGroup>();
                lineLayout.spacing = 8f;
                lineLayout.childForceExpandWidth = false;
                lineLayout.childControlWidth = false;
                lineLayout.childAlignment = TextAnchor.MiddleLeft;

                var caption = MakeText(line, needNames[i], 15, muted);
                caption.GetComponent<RectTransform>().sizeDelta = new Vector2(96f, 22f);

                _needBars.Add(UIKit.Gauge(line, new Vector2(420f, 18f), UIKit.Gold));
            }

            MakeRule(panelObject.transform);

            _story = MakeText(panelObject.transform, "", 22, ink);
            _story.fontStyle = FontStyle.Italic;
            _story.GetComponent<RectTransform>().sizeDelta = new Vector2(540f, 124f);

            MakeText(panelObject.transform, "À FAIRE PENDANT LE SÉJOUR", 18, muted).GetComponent<RectTransform>()
                .sizeDelta = new Vector2(560f, 30f);

            BuildTaskList(panelObject.transform);
        }

        /// <summary>
        /// La liste des tâches, dans une fenêtre qui **défile** au lieu de grandir.
        ///
        /// Elle grandissait avec la fiche entière, plafonnée à 900 : au-delà de trois ou
        /// quatre tâches, les dernières sortaient du carton et le masque du carton les
        /// coupait net, sans aucun moyen de les atteindre. Même montage qu'ailleurs dans le
        /// jeu — <see cref="CodexUI"/> fait défiler le détail d'une race de la même façon —
        /// une fenêtre de hauteur fixe (<see cref="TaskViewportHeight"/>) posée dans le
        /// carton, masquée par <see cref="RectMask2D"/>, et un contenu qui grandit derrière
        /// elle. Le glissé tactile et son inertie viennent gratuitement avec
        /// <see cref="ScrollRect"/> : c'est le même composant que la boutique et le carnet.
        /// </summary>
        private void BuildTaskList(Transform parent)
        {
            var viewport = UIKit.Rect(parent, "Fenêtre tâches", new Vector2(540f, TaskViewportHeight));
            viewport.gameObject.AddComponent<RectMask2D>();

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;

            var listObject = new GameObject("Tâches", typeof(RectTransform));
            _taskList = listObject.GetComponent<RectTransform>();
            _taskList.SetParent(viewport, false);
            _taskList.anchorMin = new Vector2(0f, 1f);
            _taskList.anchorMax = new Vector2(0f, 1f);
            _taskList.pivot = new Vector2(0f, 1f);
            _taskList.sizeDelta = new Vector2(540f, TaskViewportHeight);
            _taskList.anchoredPosition = Vector2.zero;

            var listLayout = listObject.AddComponent<VerticalLayoutGroup>();
            listLayout.spacing = 4f;
            listLayout.childForceExpandHeight = false;
            listLayout.childControlHeight = false;
            listLayout.childForceExpandWidth = false;
            listLayout.childControlWidth = false;
            listLayout.childAlignment = TextAnchor.UpperLeft;

            scroll.viewport = viewport;
            scroll.content = _taskList;
        }

        /// <summary>
        /// La rangée d'actions du bas, sur le cadre extérieur et non sur le carton, qui
        /// empile ses enfants dans un `VerticalLayoutGroup` : les boutons s'y seraient
        /// rangés au fil du texte.
        ///
        /// Les quatre actions vivaient à trois endroits différents — « Fermer » et
        /// « Dresser » empilés dans le coin haut droit du cadre, « Sortir au jardin » et
        /// « Concours » côte à côte en bas — ce qui fait trois zones à repérer pour quatre
        /// boutons. Regroupées en une seule rangée, dans l'ordre où on en a besoin :
        /// sortir d'abord, puis les deux activités, la sortie vers le jardin en dernier.
        /// </summary>
        private void BuildActionRow(Transform outer)
        {
            // Largeur fixe et centrée, comme « Sortir au jardin » et « Concours » l'étaient
            // déjà sur ce même cadre : 636, pour tenir dans les 658 que laisse le contour
            // de la fiche (680 de large, moins l'incrustation de bord de UIKit.Surface).
            var row = UIKit.Rect(outer, "Actions", new Vector2(636f, 56f));
            row.anchorMin = new Vector2(0.5f, 0f);
            row.anchorMax = new Vector2(0.5f, 0f);
            row.pivot = new Vector2(0.5f, 0f);
            row.anchoredPosition = new Vector2(0f, 14f);

            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8f;
            layout.childForceExpandWidth = false;
            layout.childControlWidth = false;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = false;
            layout.childAlignment = TextAnchor.MiddleCenter;

            // Toujours en premier, et rouge comme partout ailleurs dans le jeu : sortir
            // d'un écran plein se fait au même endroit, quel que soit l'écran.
            UIKit.PillButton(row, "Fermer", new Vector2(100f, 56f),
                UIKit.Coral, new Color(0.62f, 0.2f, 0.1f), Color.white, Toggle);

            var train = UIKit.PillButton(row, "Dresser", new Vector2(112f, 56f),
                UIKit.Teal, UIKit.TealDark, Color.white, SendToDressage);
            _trainButton = train.gameObject;

            _outdoor = UIKit.PillButton(row, "Sortir au jardin", new Vector2(200f, 56f),
                UIKit.Teal, UIKit.TealDark, Color.white, ToggleOutdoor);
            _outdoorLabel = _outdoor.GetComponentInChildren<Text>();

            // Le concours, en or : c'est l'action qui rapporte le plus sur cet écran — et
            // la seule qui rapporte du prestige.
            UIKit.PillButton(row, "Concours", new Vector2(200f, 56f),
                UIKit.Gold, UIKit.GoldDark, UIKit.Ink, SendToAgility);
        }

        /// <summary>
        /// L'onglet qui déplie la fiche : le nom du chien, et rien d'autre. En bas à
        /// gauche — le bandeau des pièces tient le haut droit, la plaque de la pièce le
        /// haut centre, et le menu (carnet, boutique, élevage) le bas droit.
        /// </summary>
        private void BuildTab(Transform parent)
        {
            // 72 unités de haut sur une hauteur de référence de 1080 : la même que le
            // bouton « Boutique » qui lui fait face, et bien au-delà des 44 points.
            var tab = UIKit.PillButton(parent, "—", new Vector2(300f, 72f),
                UIKit.Teal, UIKit.TealDark, Color.white, Toggle);

            tab.gameObject.name = "Onglet fiche";
            _tab = tab.gameObject;
            _tabLabel = tab.GetComponentInChildren<Text>();

            var rect = tab.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 0f);
            rect.pivot = new Vector2(0f, 0f);
            rect.anchoredPosition = new Vector2(32f, 32f);
        }

        private Text MakeText(Transform parent, string content, int size, Color color)
        {
            var go = new GameObject("Texte", typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var text = go.AddComponent<Text>();
            text.text = content;
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            // Déborder plutôt que tronquer.
            //
            // « Tronquer » ne coupe pas une ligne, il l'efface entièrement dès qu'elle ne
            // tient pas dans son cadre. Le jour où la police est passée à Nunito, dont les
            // lignes sont environ 1,36 fois la taille du texte contre 1,15 pour Arial,
            // **tous les textes au cadre ajusté ont disparu d'un coup** : le nom du chien,
            // « SES BESOINS », les libellés des jauges. Mesuré : 0 glyphe généré, alors que
            // le composant était actif, opaque et bien rempli.
            //
            // Une ligne qui dépasse d'un pixel se voit à peine. Un texte absent ne se
            // rattrape pas.
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private void MakeRule(Transform parent)
        {
            var go = new GameObject("Filet", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(560f, 2f);

            var image = go.AddComponent<Image>();
            image.color = new Color(ink.r, ink.g, ink.b, 0.15f);
        }
    }
}
