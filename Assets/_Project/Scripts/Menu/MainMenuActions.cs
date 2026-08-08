using PensionRoyale.Saves;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PensionRoyale.Menu
{
    /// <summary>
    /// Ce que font les boutons du menu.
    ///
    /// Ils ne faisaient rien. `MakeButton` posait l'image, le libellé et le composant
    /// `Button`, puis s'arrêtait là : **aucun `onClick` n'a jamais été branché**. Les trois
    /// boutons s'enfonçaient sous le doigt sans rien déclencher, sur téléphone comme sur
    /// PC, et sans la moindre trace dans les journaux — il n'y a pas d'erreur à écrire
    /// quand il n'y a rien à faire.
    ///
    /// La leçon vaut d'être retenue : un écran monté par un constructeur **paraît** fini
    /// bien avant de l'être, et une capture d'écran ne distingue pas un bouton branché d'un
    /// bouton mort.
    /// </summary>
    public class MainMenuActions : MonoBehaviour
    {
        [SerializeField, Tooltip("Le bouton « Nouvelle pension », dont le libellé change " +
                                 "pour demander confirmation.")]
        private Button newGame;

        [SerializeField] private Text newGameLabel;

        /// <summary>Vrai une fois qu'on a demandé confirmation d'effacer la partie.</summary>
        private bool _confirming;

        private string _restoreLabel;

        /// <summary>Reprend la partie en cours.</summary>
        public void Resume()
        {
            SceneManager.LoadScene("Pension");
        }

        /// <summary>
        /// Efface la partie et en recommence une.
        ///
        /// En deux temps, et ce n'est pas de la coquetterie : c'est le seul bouton du jeu
        /// qui détruit quelque chose d'irremplaçable, il est à deux centimètres de
        /// « Reprendre », et l'on y accède au démarrage, c'est-à-dire au moment où l'on
        /// tape le plus vite. Une confirmation coûte une tape ; s'en passer coûte une
        /// pension.
        /// </summary>
        public void NewGame()
        {
            if (!_confirming)
            {
                _confirming = true;

                if (newGameLabel != null)
                {
                    _restoreLabel = newGameLabel.text;
                    newGameLabel.text = "Tout effacer ?";
                }

                return;
            }

            SaveSystem.Delete(SaveSystem.DefaultPath);
            SceneManager.LoadScene("Pension");
        }

        /// <summary>
        /// Annule la demande de confirmation dès qu'on touche autre chose. Un bouton resté
        /// sur « Tout effacer ? » pendant qu'on regarde ailleurs est un piège.
        /// </summary>
        public void CancelConfirmation()
        {
            if (!_confirming)
            {
                return;
            }

            _confirming = false;

            if (newGameLabel != null && _restoreLabel != null)
            {
                newGameLabel.text = _restoreLabel;
            }
        }

        /// <summary>
        /// Le Dex n'existe pas encore (ticket J3-08). Le bouton reste visible parce qu'il
        /// annonce ce qui vient, mais il est éteint : un bouton allumé qui ne fait rien est
        /// exactement ce qu'on vient de corriger ailleurs.
        /// </summary>
        public void Dex()
        {
            Debug.Log("[Menu] Le Dex des races n'est pas encore fait.");
        }
    }
}
