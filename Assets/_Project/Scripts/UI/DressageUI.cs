using System.Collections;
using PensionRoyale.Dogs;
using PensionRoyale.Dressage;
using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>
    /// L'écran de dressage (backlog point 3, GDD §4.3) : un panneau posé sur la chambre,
    /// pas une scène à part — contrairement au parcours d'agility, il n'y a ni terrain ni
    /// déplacement à construire, donc rien à charger ailleurs.
    ///
    /// Reprend le découpage du parcours, cité comme modèle à suivre dans le backlog : les
    /// règles vivent hors MonoBehaviour, dans <see cref="DressageSession"/>. Cette classe ne
    /// fait qu'afficher la séquence et relayer les tapes du doigt.
    /// </summary>
    public class DressageUI : MonoBehaviour
    {
        [SerializeField] private PensionRunner runner;

        private RectTransform _root;
        private Text _roundLabel;
        private Text _sequenceLabel;
        private Text _judgementLabel;
        private RectTransform _summaryRoot;
        private Text _summaryTitle;
        private Text _summaryDetail;
        private Button _sitButton;
        private Button _downButton;
        private Button _stayButton;

        private DogView _view;
        private DressageSession _session;
        private int _startingRound;
        private Coroutine _reveal;

        private void Awake() => Build();

        /// <summary>Ouvre l'écran pour ce chien-ci. Un chien non lié ne déclenche rien.</summary>
        public void Open(DogView view)
        {
            if (view == null || !view.IsBound || runner == null)
            {
                return;
            }

            _view = view;

            // Au premier plan : le bandeau est construit avant celui des pièces, et l'ordre
            // de dessin d'un canevas suit l'ordre des enfants.
            _root.SetAsLastSibling();
            _startingRound = view.Instance.DressageLevel;

            // Le tempérament propre du chien, pas celui de sa race : deux chiens de la même
            // race ne doivent pas apprendre pareil (voir DressageSession et le ticket J1-22
            // qui a porté le tempérament sur l'individu).
            var temperament = view.Instance.GetTemperament(view.Breed);
            _session = new DressageSession(temperament, _startingRound);

            _root.gameObject.SetActive(true);
            _summaryRoot.gameObject.SetActive(false);
            SetButtonsInteractable(false);

            Audio.GameAudio.Play(Audio.GameSound.Ouverture);
            StartRound();
        }

        public void Close()
        {
            if (_reveal != null)
            {
                StopCoroutine(_reveal);
                _reveal = null;
            }

            // Le chien se relève.
            //
            // Le dressage le laisse dans la dernière pose demandée — c'est tout son
            // intérêt, il tient l'ordre tant qu'on ne lui en donne pas d'autre — mais
            // fermer l'écran ne lui en donnait aucun. Un chien à qui on avait dit
            // « couché » restait couché pour le reste de la partie, y compris en marchant.
            _view?.PlayPose(Dogs.DogView.StateToStand, Dogs.DogView.StateStand,
                () => _view?.PlayIdle());

            Audio.GameAudio.Play(Audio.GameSound.Fermeture);
            _root.gameObject.SetActive(false);
            _view = null;
            _session = null;
        }

        private void StartRound()
        {
            if (_reveal != null)
            {
                StopCoroutine(_reveal);
            }

            _judgementLabel.text = string.Empty;
            _reveal = StartCoroutine(RevealThenAnswer());
        }

        /// <summary>
        /// Montre la séquence un ordre à la fois, puis ouvre la main à la joueuse.
        ///
        /// Le chien **exécute** chaque ordre pendant la démonstration, puis le reproduit
        /// quand la joueuse répond juste. Il restait au repos du début à la fin, parce que
        /// le contrôleur n'exposait aucune pose : on demandait « assis » à un chien debout,
        /// dans un jeu d'obéissance. Les poses et leurs transitions existaient pourtant
        /// dans le pack depuis le premier jour.
        /// </summary>
        private IEnumerator RevealThenAnswer()
        {
            _roundLabel.text = $"Tour {_session.Round} / {_session.MaxRounds}";
            Perform(DressageCommand.PasBouge);

            for (var i = 0; i < _session.Sequence.Count; i++)
            {
                _sequenceLabel.text = Label(_session.Sequence[i]);
                Perform(_session.Sequence[i]);

                // 1,4 s et non 0,9 : la transition d'un chien qui s'assoit dure près d'une
                // seconde, et l'ordre suivant l'interrompait avant qu'on ait vu la pose.
                // Une démonstration qu'on ne voit pas ne démontre rien.
                yield return new WaitForSeconds(1.4f);
            }

            _sequenceLabel.text = "À toi !";
            SetButtonsInteractable(true);
            _reveal = null;
        }

        /// <summary>
        /// Fait prendre au chien la pose d'un ordre, transition comprise.
        ///
        /// Chaque pose passe par sa transition depuis la station debout, ce qui donne le
        /// mouvement de l'arrière-train qu'on lit comme « il s'assoit » plutôt que comme un
        /// changement de pose. « Pas bougé » n'a pas de pose propre, et c'est voulu : ne
        /// rien faire **est** l'ordre.
        /// </summary>
        private void Perform(DressageCommand command)
        {
            if (_view == null)
            {
                return;
            }

            switch (command)
            {
                case DressageCommand.Assis:
                    _view.PlayPose(Dogs.DogView.StateToSit, Dogs.DogView.StateSit);
                    break;

                case DressageCommand.Couche:
                    _view.PlayPose(Dogs.DogView.StateToLie, Dogs.DogView.StateLie);
                    break;

                default:
                    _view.PlayPose(Dogs.DogView.StateToStand, Dogs.DogView.StateStand);
                    break;
            }
        }

        private void Answer(DressageCommand command)
        {
            if (_session == null || _session.Finished || _view == null)
            {
                return;
            }

            var before = _session.RoundsCompleted;
            var judgement = _session.Answer(command);

            if (judgement == null)
            {
                return;
            }

            ShowJudgement(judgement.Value);

            // Le chien fait ce qu'on vient de lui demander quand la réponse est bonne, et
            // se contente de rester debout quand elle est mauvaise. C'est le retour le plus
            // clair possible : on voit son ordre exécuté, ou on ne le voit pas.
            if (judgement == DressageJudgement.Correct)
            {
                Perform(command);
            }
            else
            {
                _view.PlayPose(Dogs.DogView.StateToStand, Dogs.DogView.StateStand);
            }

            if (_session.Finished)
            {
                Finish();
                return;
            }

            if (_session.RoundsCompleted > before)
            {
                // Le tour vient de se conclure (avec ou sans faute tolérée) : la séquence
                // suivante, plus longue, se relance après un instant pour laisser lire le
                // jugement plutôt que d'enchaîner à la volée.
                SetButtonsInteractable(false);
                StartCoroutine(NextRoundAfterDelay());
            }
        }

        private IEnumerator NextRoundAfterDelay()
        {
            yield return new WaitForSeconds(0.8f);
            StartRound();
        }

        private void Finish()
        {
            SetButtonsInteractable(false);

            // Le tour le plus loin jamais atteint, pas seulement ceux de cette séance :
            // AdvanceDressageLevel refuse déjà de faire redescendre un chien qui avait été
            // plus loin lors d'une visite précédente.
            _view.Instance.AdvanceDressageLevel(_startingRound + _session.RoundsCompleted);

            // La réussite doit compter comme n'importe quel autre soin, même partielle :
            // un chien qui décroche au troisième tour sur huit a quand même appris quelque
            // chose. N'invente pas de seconde monnaie : ReportDressage passe par la bourse
            // et les tâches de séjour existantes (voir PensionRunner).
            if (_session.RoundsCompleted > 0)
            {
                runner.ReportDressage(_view, _session.Coins);
            }

            _summaryRoot.gameObject.SetActive(true);
            Audio.GameAudio.Play(_session.Complete ? Audio.GameSound.Medaille : Audio.GameSound.Tape);

            _summaryTitle.text = _session.Complete ? "Séance réussie" : "Il a décroché";
            _summaryTitle.color = _session.Complete ? UIKit.Gold : UIKit.Cream;

            var coinsText = _session.Coins > 0
                ? $"{_session.Coins} pièces gagnées"
                : "Aucune pièce cette fois";

            _summaryDetail.text = $"{_session.RoundsCompleted} tour(s) sur {_session.MaxRounds}\n{coinsText}";
        }

        private void ShowJudgement(DressageJudgement judgement)
        {
            _judgementLabel.text = judgement == DressageJudgement.Correct ? "CORRECT" : "RATÉ";
            _judgementLabel.color = judgement == DressageJudgement.Correct ? UIKit.Gold : UIKit.Coral;

            Audio.GameAudio.Play(judgement == DressageJudgement.Correct
                ? Audio.GameSound.AgilityBien
                : Audio.GameSound.AgilityRate);
        }

        private void SetButtonsInteractable(bool value)
        {
            _sitButton.interactable = value;
            _downButton.interactable = value;
            _stayButton.interactable = value;
        }

        private static string Label(DressageCommand command) => command switch
        {
            DressageCommand.Assis => "Assis",
            DressageCommand.Couche => "Couché",
            _ => "Pas bougé"
        };

        // ------------------------------------------------------------- construction

        private void Build()
        {
            var canvas = GetComponentInParent<Canvas>();
            var parent = canvas != null ? canvas.transform : transform;

            // Un bandeau bas, et non un panneau centré.
            //
            // Le dressage est le seul écran du jeu où **le chien est le sujet** : on lui
            // donne un ordre et on regarde s'il l'exécute. Un modal au milieu de l'écran
            // le cachait entièrement, ce qui revient à jouer les yeux fermés. Tout tient
            // donc dans une bande en bas, sous la pièce.
            var content = UIKit.Surface(parent, "Dressage", new Vector2(1180f, 300f),
                UIKit.Teal, UIKit.TealDark);

            _root = content.parent.GetComponent<RectTransform>();
            _root.anchorMin = new Vector2(0.5f, 0f);
            _root.anchorMax = new Vector2(0.5f, 0f);
            _root.pivot = new Vector2(0.5f, 0f);
            _root.anchoredPosition = new Vector2(0f, 24f);

            // Opaque au doigt, comme la fiche : sans ce bloqueur, une tape sur le panneau
            // traverse jusqu'à la caméra et compte comme une sélection dans la pièce.
            var blocker = _root.gameObject.AddComponent<Image>();
            blocker.color = Color.clear;
            blocker.raycastTarget = true;

            // Les libellés d'UIKit sont ancrés au **centre** de leur parent : leur position
            // se compte depuis le milieu du bandeau, pas depuis son bord haut. Le premier
            // jet les posait « à -20 du haut » et les empilait donc tous au milieu, d'où
            // « À toi ! / Dressage / CORRECT / Tour 1/5 » les uns sur les autres.
            var title = UIKit.Label(content, "Dressage", 30, UIKit.Cream, TextAnchor.UpperLeft);
            title.rectTransform.anchoredPosition = new Vector2(-440f, 112f);
            title.rectTransform.sizeDelta = new Vector2(260f, 44f);

            _roundLabel = UIKit.Label(content, string.Empty, 22, UIKit.Cream, TextAnchor.UpperLeft);
            _roundLabel.rectTransform.anchoredPosition = new Vector2(-440f, 72f);
            _roundLabel.rectTransform.sizeDelta = new Vector2(260f, 34f);

            _sequenceLabel = UIKit.Label(content, string.Empty, 56, UIKit.Gold, TextAnchor.MiddleCenter);
            _sequenceLabel.rectTransform.anchoredPosition = new Vector2(0f, 78f);
            _sequenceLabel.rectTransform.sizeDelta = new Vector2(600f, 96f);

            _judgementLabel = UIKit.Label(content, string.Empty, 30, UIKit.Gold, TextAnchor.MiddleCenter);
            _judgementLabel.rectTransform.anchoredPosition = new Vector2(0f, 18f);
            _judgementLabel.rectTransform.sizeDelta = new Vector2(600f, 48f);

            // 200×96 : bien au-delà des 44 points minimums, et trois boutons plus leurs
            // marges tiennent largement dans les 1180 de large du bandeau.
            var buttonSize = new Vector2(200f, 96f);

            _sitButton = UIKit.PillButton(content, Label(DressageCommand.Assis), buttonSize,
                UIKit.Gold, UIKit.GoldDark, UIKit.Ink, () => Answer(DressageCommand.Assis));
            _sitButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(-220f, -78f);

            _downButton = UIKit.PillButton(content, Label(DressageCommand.Couche), buttonSize,
                UIKit.Gold, UIKit.GoldDark, UIKit.Ink, () => Answer(DressageCommand.Couche));
            _downButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -78f);

            _stayButton = UIKit.PillButton(content, Label(DressageCommand.PasBouge), buttonSize,
                UIKit.Gold, UIKit.GoldDark, UIKit.Ink, () => Answer(DressageCommand.PasBouge));
            _stayButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(220f, -78f);

            var quit = UIKit.PillButton(_root, "Fermer", new Vector2(148f, 56f),
                UIKit.Coral, new Color(0.62f, 0.2f, 0.1f), Color.white, Close);

            var quitRect = quit.GetComponent<RectTransform>();
            quitRect.anchorMin = new Vector2(1f, 1f);
            quitRect.anchorMax = new Vector2(1f, 1f);
            quitRect.pivot = new Vector2(1f, 1f);
            quitRect.anchoredPosition = new Vector2(-4f, -4f);

            BuildSummary();
            _root.gameObject.SetActive(false);
        }

        private void BuildSummary()
        {
            var summary = UIKit.Surface(_root, "Bilan", new Vector2(560f, 380f),
                UIKit.TealDark, UIKit.Ink);

            _summaryRoot = summary.parent.GetComponent<RectTransform>();
            _summaryRoot.anchorMin = new Vector2(0.5f, 0.5f);
            _summaryRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _summaryRoot.anchoredPosition = Vector2.zero;

            var blocker = _summaryRoot.gameObject.AddComponent<Image>();
            blocker.color = Color.clear;
            blocker.raycastTarget = true;

            _summaryTitle = UIKit.Label(summary, string.Empty, 48, UIKit.Gold, TextAnchor.MiddleCenter);
            _summaryTitle.rectTransform.anchoredPosition = new Vector2(0f, 120f);
            _summaryTitle.rectTransform.sizeDelta = new Vector2(500f, 70f);

            _summaryDetail = UIKit.Label(summary, string.Empty, 32, UIKit.Cream, TextAnchor.UpperCenter);
            _summaryDetail.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            _summaryDetail.rectTransform.sizeDelta = new Vector2(480f, 160f);

            var back = UIKit.PillButton(summary, "Revenir", new Vector2(360f, 96f),
                UIKit.Gold, UIKit.GoldDark, UIKit.Ink, Close);
            back.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -130f);

            _summaryRoot.gameObject.SetActive(false);
        }
    }
}
