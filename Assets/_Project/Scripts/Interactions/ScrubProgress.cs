using UnityEngine;

namespace PensionRoyale.Interactions
{
    /// <summary>
    /// Avancement du frottage, indépendamment de toute représentation. Ticket J1-09.
    ///
    /// Calcul pur, sans MonoBehaviour ni référence de scène : c'est ce qui permet de
    /// vérifier par test qu'interrompre un bain conserve bien ce qui a déjà été gagné.
    /// </summary>
    public sealed class ScrubProgress
    {
        private readonly float[] _spots;

        /// <summary>Propreté du chien avant le bain, à laquelle on ne redescend jamais.</summary>
        public float StartCleanliness { get; }

        public ScrubProgress(int spotCount, float startCleanliness)
        {
            // Zéro tache reste zéro tache. Forcer une case ici fabriquait une tache
            // fantôme qu'aucun frottement ne pouvait atteindre, puisque la scène n'en
            // avait posé aucune : le ratio restait bloqué à zéro, le bain ne se terminait
            // jamais, et comme rien d'autre ne ramène à la pension, la joueuse y restait
            // enfermée. Un bain sans tache est simplement un bain déjà propre.
            _spots = new float[Mathf.Max(0, spotCount)];
            StartCleanliness = Mathf.Clamp01(startCleanliness);
        }

        public int Count => _spots.Length;

        /// <summary>Part des taches effacées, de 0 à 1.</summary>
        public float ScrubbedRatio
        {
            get
            {
                if (_spots.Length == 0)
                {
                    return 1f;
                }

                var total = 0f;

                for (var i = 0; i < _spots.Length; i++)
                {
                    total += _spots[i];
                }

                return total / _spots.Length;
            }
        }

        /// <summary>
        /// Propreté résultante. Part de la valeur de départ et monte proportionnellement
        /// aux taches effacées : la jauge avance pendant qu'on frotte, elle ne saute pas
        /// à la fin.
        /// </summary>
        public float Cleanliness
        {
            get
            {
                var dirt = 1f - StartCleanliness;
                return 1f - dirt * (1f - ScrubbedRatio);
            }
        }

        public bool IsClean => ScrubbedRatio >= 0.999f;

        public float GetSpot(int index) => _spots[index];

        /// <summary>
        /// Frotte une tache. Renvoie le gain de propreté effectivement obtenu, ce qui
        /// permet à l'appelant de ne réagir que quand quelque chose a bougé.
        /// </summary>
        public float Scrub(int index, float amount)
        {
            if (index < 0 || index >= _spots.Length || amount <= 0f)
            {
                return 0f;
            }

            var before = Cleanliness;
            _spots[index] = Mathf.Clamp01(_spots[index] + amount);
            return Cleanliness - before;
        }
    }
}
