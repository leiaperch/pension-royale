using System.Collections.Generic;
using UnityEngine;

namespace PensionRoyale.Agility
{
    /// <summary>
    /// Le tracé du parcours : une ligne brisée, et de quoi la parcourir au mètre.
    ///
    /// Les règles du jeu ne connaissent que des distances — c'est ce qui rend les fenêtres
    /// de tir indépendantes de l'allure et de la cadence d'images. Il faut donc quelqu'un
    /// pour traduire « à 23,40 m du départ » en un point et une direction, et c'est ici.
    ///
    /// Une ligne brisée plutôt qu'une courbe : les virages du parcours sont larges, la
    /// différence ne se verrait pas, et une courbe demanderait de réintégrer sa longueur à
    /// chaque changement de tracé. Ce qu'on gagne en simplicité, on le rend en confiance :
    /// la longueur affichée est exactement celle qu'on parcourt.
    /// </summary>
    public class AgilityTrack : MonoBehaviour
    {
        [SerializeField, Tooltip("Les points du tracé, dans l'ordre. Au moins deux.")]
        private Transform[] waypoints;

        /// <summary>Distance cumulée à chaque point, calculée une fois.</summary>
        private float[] _cumulative;

        public float Length
        {
            get
            {
                Build();
                return _cumulative != null && _cumulative.Length > 0
                    ? _cumulative[_cumulative.Length - 1]
                    : 0f;
            }
        }

        public bool IsUsable
        {
            get
            {
                Build();
                return waypoints != null && waypoints.Length >= 2;
            }
        }

        private void Awake() => Build();

        /// <summary>Pose les points du tracé. Appelé par le constructeur de scène.</summary>
        public void SetWaypoints(IReadOnlyList<Transform> points)
        {
            waypoints = new Transform[points.Count];

            for (var i = 0; i < points.Count; i++)
            {
                waypoints[i] = points[i];
            }

            _cumulative = null;
            Build();
        }

        /// <summary>Le point du monde à cette distance du départ.</summary>
        public Vector3 PositionAt(float distance)
        {
            Sample(distance, out var position, out _);
            return position;
        }

        /// <summary>La direction du tracé à cette distance, normalisée et horizontale.</summary>
        public Vector3 DirectionAt(float distance)
        {
            Sample(distance, out _, out var direction);
            return direction;
        }

        /// <summary>
        /// Position et direction d'un coup, ce dont le pilote a besoin à chaque image.
        /// Hors du tracé, on prolonge le premier ou le dernier segment plutôt que de
        /// s'arrêter net : un chien qui franchit la ligne d'arrivée continue de courir, et
        /// se figer pile dessus se lirait comme un bogue.
        /// </summary>
        public void Sample(float distance, out Vector3 position, out Vector3 direction)
        {
            Build();

            if (waypoints == null || waypoints.Length == 0)
            {
                position = transform.position;
                direction = Vector3.forward;
                return;
            }

            if (waypoints.Length == 1)
            {
                position = waypoints[0].position;
                direction = waypoints[0].forward;
                return;
            }

            if (distance <= 0f)
            {
                direction = Flat(waypoints[1].position - waypoints[0].position);
                position = waypoints[0].position + direction * distance;
                return;
            }

            var last = waypoints.Length - 1;

            if (distance >= _cumulative[last])
            {
                direction = Flat(waypoints[last].position - waypoints[last - 1].position);
                position = waypoints[last].position + direction * (distance - _cumulative[last]);
                return;
            }

            for (var i = 1; i < waypoints.Length; i++)
            {
                if (distance > _cumulative[i])
                {
                    continue;
                }

                var span = _cumulative[i] - _cumulative[i - 1];
                var t = span > 0.0001f ? (distance - _cumulative[i - 1]) / span : 0f;

                position = Vector3.Lerp(waypoints[i - 1].position, waypoints[i].position, t);
                direction = Flat(waypoints[i].position - waypoints[i - 1].position);
                return;
            }

            position = waypoints[last].position;
            direction = Flat(waypoints[last].position - waypoints[last - 1].position);
        }

        /// <summary>
        /// La distance, le long du tracé, du point le plus proche d'un point du monde.
        /// Sert à placer les obstacles : on les pose où ils sont beaux, et le tracé dit
        /// ensuite à quelle distance ils tombent.
        /// </summary>
        public float DistanceOf(Vector3 worldPoint)
        {
            Build();

            if (waypoints == null || waypoints.Length < 2)
            {
                return 0f;
            }

            var best = 0f;
            var bestSquared = float.MaxValue;

            for (var i = 1; i < waypoints.Length; i++)
            {
                var from = waypoints[i - 1].position;
                var to = waypoints[i].position;
                var segment = to - from;
                var lengthSquared = segment.sqrMagnitude;

                if (lengthSquared < 0.0001f)
                {
                    continue;
                }

                var t = Mathf.Clamp01(Vector3.Dot(worldPoint - from, segment) / lengthSquared);
                var projected = from + segment * t;
                var squared = (projected - worldPoint).sqrMagnitude;

                if (squared < bestSquared)
                {
                    bestSquared = squared;
                    best = _cumulative[i - 1] + Mathf.Sqrt(lengthSquared) * t;
                }
            }

            return best;
        }

        private void Build()
        {
            if (_cumulative != null || waypoints == null || waypoints.Length == 0)
            {
                return;
            }

            _cumulative = new float[waypoints.Length];

            for (var i = 1; i < waypoints.Length; i++)
            {
                var step = waypoints[i] != null && waypoints[i - 1] != null
                    ? Vector3.Distance(waypoints[i - 1].position, waypoints[i].position)
                    : 0f;

                _cumulative[i] = _cumulative[i - 1] + step;
            }
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }
    }
}
