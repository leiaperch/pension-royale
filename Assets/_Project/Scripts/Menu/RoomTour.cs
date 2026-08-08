using System;
using UnityEngine;

namespace PensionRoyale.Menu
{
    /// <summary>
    /// Fait circuler la caméra de pièce en pièce.
    ///
    /// C'est le cadrage de la référence, et il change tout : on n'est pas au-dessus d'un
    /// bâtiment ouvert comme une maison de poupée, on est **dans** une pièce fermée, tout
    /// près du chien, qui occupe un bon tiers de l'image. Survoler quatre chambres à la
    /// fois rend chaque chien minuscule et chaque geste imprécis, et c'est précisément ce
    /// qu'on reprochait à la vue précédente.
    ///
    /// Le prix à payer est qu'on ne voit plus tout d'un coup. C'est assumé : la référence
    /// oblige elle aussi à visiter chaque enclos, et c'est ce qui donne du poids au fait
    /// de s'occuper d'un chien plutôt que de cocher une liste.
    /// </summary>
    public class RoomTour : MonoBehaviour
    {
        [SerializeField] private CameraRig rig;

        [SerializeField, Tooltip("Un point de vue par pièce, dans l'ordre de visite : " +
                                 "accueil, chambres, salle de bain, chenil, jardin.")]
        private Transform[] viewpoints;

        [SerializeField, Tooltip("Pièce montrée au démarrage. L'accueil, comme dans la " +
                                 "référence, parce que c'est là qu'on comprend quoi faire.")]
        private int startIndex;

        /// <summary>
        /// Levé après chaque changement de pièce, y compris quand il vient d'ailleurs que
        /// des flèches — l'arrivée d'un chien appelle <see cref="ShowNearest"/>, et
        /// l'affichage doit suivre sans que l'appelant ait à le savoir.
        /// </summary>
        public event Action Changed;

        public int Index { get; private set; }
        public int Count => viewpoints != null ? viewpoints.Length : 0;

        public Transform Current =>
            Count == 0 ? null : viewpoints[Mathf.Clamp(Index, 0, Count - 1)];

        /// <summary>Nom de la pièce affichée, tel qu'il est écrit dans la scène.</summary>
        public string CurrentName
        {
            get
            {
                var current = Current;
                return current != null ? current.name : string.Empty;
            }
        }

        public bool HasNext => Index < Count - 1;
        public bool HasPrevious => Index > 0;

        private void Start() => Show(startIndex);

        public void Next() => Show(Index + 1);

        public void Previous() => Show(Index - 1);

        /// <summary>
        /// Montre une pièce. L'index est ramené dans les bornes plutôt que refusé : il
        /// vient d'un bouton que la joueuse peut marteler aux extrémités, et bloquer
        /// silencieusement vaut mieux que boucler du jardin vers l'accueil sans prévenir.
        /// </summary>
        public void Show(int index)
        {
            if (Count == 0 || rig == null)
            {
                return;
            }

            Index = Mathf.Clamp(index, 0, Count - 1);
            var viewpoint = viewpoints[Index];

            if (viewpoint != null)
            {
                rig.SetRestView(viewpoint.position, viewpoint.rotation);

                // Le jardin a sa musique, et il est le seul cas du jeu où le morceau
                // change sans qu'on change de scène : c'est une pièce de la pension, pas
                // une scène à part. On le reconnaît à son nom de point de vue, faute de
                // mieux — les points de vue n'ont pas d'identité de pièce.
                Audio.GameMusic.Play(viewpoint.name.StartsWith("Jardin")
                    ? Audio.MusicTrack.Jardin
                    : Audio.MusicTrack.Pension);
            }

            // Levé même quand l'index n'a pas bougé : marteler la flèche à l'extrémité
            // doit rafraîchir l'affichage, sinon un bouton resté actif à tort le reste.
            Changed?.Invoke();
        }

        /// <summary>
        /// Amène la caméra sur la pièce qui contient un point donné, par exemple celle
        /// d'un chien qui vient d'arriver. Renvoie faux si aucune pièce ne convient.
        /// </summary>
        public bool ShowNearest(Vector3 worldPoint)
        {
            var best = -1;
            var bestDistance = float.MaxValue;

            for (var i = 0; i < Count; i++)
            {
                if (viewpoints[i] == null)
                {
                    continue;
                }

                // Distance au sol seulement : les points de vue sont en hauteur, et la
                // composante verticale fausserait le classement des pièces proches.
                var delta = viewpoints[i].position - worldPoint;
                delta.y = 0f;

                if (delta.sqrMagnitude < bestDistance)
                {
                    bestDistance = delta.sqrMagnitude;
                    best = i;
                }
            }

            if (best < 0)
            {
                return false;
            }

            Show(best);
            return true;
        }
    }
}
