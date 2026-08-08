using System.Collections;
using PensionRoyale.Agility;
using UnityEngine;
using UnityEngine.UI;

namespace PensionRoyale.UI
{
    /// <summary>
    /// L'écran du parcours : le décompte, le jugement de chaque tape, le score, et le
    /// bilan de fin.
    ///
    /// Un jeu de rythme se juge à son retour immédiat. Sans le mot qui apparaît à
    /// l'instant où l'on tape, la joueuse ne sait pas si elle a été trop tôt ou trop tard,
    /// et n'a donc aucun moyen de s'améliorer : le jeu devient une loterie. C'est la
    /// pièce la moins facultative de tout le mini-jeu.
    /// </summary>
    public class AgilityUI : MonoBehaviour
    {
        [SerializeField] private AgilityController course;
        [SerializeField] private AgilitySceneStarter starter;

        private Text _score;
        private Text _combo;
        private Text _judgement;
        private Text _countdown;
        private RectTransform _summary;
        private RectTransform _summaryRoot;
        private Text _summaryTitle;
        private Text _summaryDetail;
        private Coroutine _fade;

        private void Awake() => Build();

        private void OnEnable()
        {
            if (course == null)
            {
                return;
            }

            course.Judged += OnJudged;
            course.Finished += OnFinished;
            course.Counting += OnCounting;
        }

        private void OnDisable()
        {
            if (course == null)
            {
                return;
            }

            course.Judged -= OnJudged;
            course.Finished -= OnFinished;
            course.Counting -= OnCounting;
        }

        private void Update()
        {
            if (course == null || course.Run == null)
            {
                return;
            }

            _score.text = course.Run.Score.ToString();

            // L'enchaînement ne s'affiche qu'à partir de deux : « x1 » en permanence est
            // un chiffre qui ne dit rien et qui occupe le coin de l'écran.
            _combo.text = course.Run.Combo >= 2 ? $"×{course.Run.Combo}" : string.Empty;
        }

        private void OnCounting(int seconds)
        {
            _countdown.text = seconds > 0 ? seconds.ToString() : "Go !";
            _countdown.color = seconds > 0 ? UIKit.Cream : UIKit.Gold;

            if (seconds == 0)
            {
                StartCoroutine(HideCountdown());
            }
        }

        private void OnJudged(AgilityJudgement judgement)
        {
            _judgement.text = judgement switch
            {
                AgilityJudgement.Parfait => "PARFAIT",
                AgilityJudgement.Bien => "BIEN",
                _ => "RATÉ"
            };

            Audio.GameAudio.Play(judgement switch
            {
                AgilityJudgement.Parfait => Audio.GameSound.AgilityParfait,
                AgilityJudgement.Bien => Audio.GameSound.AgilityBien,
                _ => Audio.GameSound.AgilityRate
            });

            _judgement.color = judgement switch
            {
                AgilityJudgement.Parfait => UIKit.Gold,
                AgilityJudgement.Bien => UIKit.TealLight,
                _ => UIKit.Coral
            };

            if (_fade != null)
            {
                StopCoroutine(_fade);
            }

            _fade = StartCoroutine(FadeJudgement());
        }

        private void OnFinished()
        {
            var run = course.Run;

            _summaryRoot.gameObject.SetActive(true);
            Audio.GameAudio.Play(Audio.GameSound.Medaille);

            _summaryTitle.text = run.Medal switch
            {
                AgilityMedal.Or => "Médaille d'or",
                AgilityMedal.Argent => "Médaille d'argent",
                AgilityMedal.Bronze => "Médaille de bronze",
                _ => "Sans médaille"
            };

            _summaryTitle.color = run.Medal == AgilityMedal.Aucune ? UIKit.Cream : UIKit.Gold;

            var tickets = run.Tickets == 0
                ? "Aucun ticket de concours"
                : run.Tickets == 1
                    ? "1 ticket de concours"
                    : $"{run.Tickets} tickets de concours";

            _summaryDetail.text = $"{run.Score} points sur {run.MaxScore}\n" +
                                  $"{run.Perfects} parfaits, {run.Misses} ratés\n\n{tickets}";
        }

        private IEnumerator FadeJudgement()
        {
            var color = _judgement.color;

            for (var t = 0f; t < 0.7f; t += Time.deltaTime)
            {
                color.a = 1f - t / 0.7f;
                _judgement.color = color;
                yield return null;
            }

            _judgement.text = string.Empty;
        }

        private IEnumerator HideCountdown()
        {
            yield return new WaitForSeconds(0.6f);
            _countdown.text = string.Empty;
        }

        /// <summary>
        /// Monte l'écran en code, comme le reste du projet : rien n'est posé à la main
        /// dans une scène que le constructeur refait à chaque passe.
        /// </summary>
        private void Build()
        {
            var canvas = GetComponent<Canvas>();

            if (canvas == null)
            {
                Debug.LogError($"[{name}] AgilityUI attend un Canvas.", this);
                return;
            }

            _score = UIKit.Label(transform, "0", 64, UIKit.Cream, TextAnchor.UpperLeft);
            var scoreRect = _score.rectTransform;
            scoreRect.anchorMin = new Vector2(0f, 1f);
            scoreRect.anchorMax = new Vector2(0f, 1f);
            scoreRect.pivot = new Vector2(0f, 1f);
            scoreRect.anchoredPosition = new Vector2(40f, -40f);
            scoreRect.sizeDelta = new Vector2(400f, 90f);

            _combo = UIKit.Label(transform, string.Empty, 44, UIKit.Gold, TextAnchor.UpperLeft);
            var comboRect = _combo.rectTransform;
            comboRect.anchorMin = new Vector2(0f, 1f);
            comboRect.anchorMax = new Vector2(0f, 1f);
            comboRect.pivot = new Vector2(0f, 1f);
            comboRect.anchoredPosition = new Vector2(40f, -130f);
            comboRect.sizeDelta = new Vector2(400f, 70f);

            // Le jugement est au centre haut, pas sous le pouce : c'est là que l'œil est
            // pendant la course, puisque c'est là qu'arrive l'obstacle.
            _judgement = UIKit.Label(transform, string.Empty, 90, UIKit.Gold, TextAnchor.MiddleCenter);
            var judgementRect = _judgement.rectTransform;
            judgementRect.anchorMin = new Vector2(0.5f, 0.72f);
            judgementRect.anchorMax = new Vector2(0.5f, 0.72f);
            judgementRect.anchoredPosition = Vector2.zero;
            judgementRect.sizeDelta = new Vector2(900f, 130f);

            _countdown = UIKit.Label(transform, string.Empty, 160, UIKit.Cream, TextAnchor.MiddleCenter);
            var countdownRect = _countdown.rectTransform;
            countdownRect.anchorMin = new Vector2(0.5f, 0.5f);
            countdownRect.anchorMax = new Vector2(0.5f, 0.5f);
            countdownRect.anchoredPosition = Vector2.zero;
            countdownRect.sizeDelta = new Vector2(900f, 220f);

            // En turquoise : l'or est réservé à l'action principale d'un écran, et
            // abandonner n'est pas ce qu'on vient faire ici.
            var quit = UIKit.PillButton(transform, "Abandonner", new Vector2(300f, 96f),
                UIKit.Teal, UIKit.TealDark, UIKit.Cream, () =>
                {
                    if (starter != null)
                    {
                        starter.AbortAndReturn();
                    }
                });

            var quitRect = quit.GetComponent<RectTransform>();
            quitRect.anchorMin = new Vector2(1f, 1f);
            quitRect.anchorMax = new Vector2(1f, 1f);
            quitRect.pivot = new Vector2(1f, 1f);
            quitRect.anchoredPosition = new Vector2(-40f, -40f);

            BuildSummary();
        }

        private void BuildSummary()
        {
            // Surface rend son rectangle **intérieur** : c'est le parent qu'on place, et
            // c'est lui qu'on montre ou qu'on cache.
            _summary = UIKit.Surface(transform, "Bilan", new Vector2(780f, 640f),
                UIKit.TealDark, UIKit.Ink);

            _summaryRoot = _summary.parent.GetComponent<RectTransform>();
            _summaryRoot.anchorMin = new Vector2(0.5f, 0.5f);
            _summaryRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _summaryRoot.anchoredPosition = Vector2.zero;

            // Le bilan intercepte le doigt. UIKit pose toutes ses images en
            // raycastTarget = false, donc sans cette cible-là une tape destinée au bouton
            // « Revenir » traverserait le panneau et compterait comme une tape de course.
            var blocker = _summaryRoot.gameObject.AddComponent<Image>();
            blocker.color = Color.clear;
            blocker.raycastTarget = true;

            _summaryTitle = UIKit.Label(_summary, string.Empty, 64, UIKit.Gold,
                TextAnchor.MiddleCenter);
            _summaryTitle.rectTransform.anchoredPosition = new Vector2(0f, 210f);
            _summaryTitle.rectTransform.sizeDelta = new Vector2(700f, 100f);

            _summaryDetail = UIKit.Label(_summary, string.Empty, 40, UIKit.Cream,
                TextAnchor.UpperCenter);
            _summaryDetail.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            _summaryDetail.rectTransform.sizeDelta = new Vector2(660f, 300f);

            var back = UIKit.PillButton(_summary, "Revenir à la pension", new Vector2(540f, 110f),
                UIKit.Gold, UIKit.GoldDark, UIKit.Ink, () =>
                {
                    if (starter != null)
                    {
                        starter.ReturnToPension();
                    }
                });

            back.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -215f);

            _summaryRoot.gameObject.SetActive(false);
        }
    }
}
