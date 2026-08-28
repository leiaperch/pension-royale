using System.Collections.Generic;
using System.Text;
using PensionRoyale.Dogs;
using PensionRoyale.Interactions;
using UnityEngine;

namespace PensionRoyale.Diagnostics
{
    /// <summary>
    /// Surveille, pendant que le jeu tourne, si un chien entre dans un mur.
    ///
    /// Les sondes d'éditeur rejouent des trajets **simulés** : elles ont dit « aucune
    /// traversée » sur quarante trajets tirés, et pourtant on en voit une en jouant. C'est
    /// que le jeu fait des choses que la simulation ne fait pas — franchir un agrès, aller
    /// à une gamelle, se faire replacer par le pool, changer d'échelle en grandissant.
    ///
    /// Celle-ci ne simule rien : elle regarde les vrais chiens de la vraie partie, image
    /// après image, et retient le pire enfoncement avec son coupable. C'est la seule façon
    /// d'attraper un défaut qui ne se produit que dans une situation qu'on n'a pas pensé à
    /// simuler.
    /// </summary>
    public class WallWatch : MonoBehaviour
    {
        /// <summary>Demi-largeur du chien, la même que celle de l'évitement.</summary>
        private const float DogRadius = 0.42f;

        private readonly Dictionary<string, (float depth, string what, Vector3 where)> _worst =
            new Dictionary<string, (float, string, Vector3)>();

        private readonly Collider[] _hits = new Collider[16];

        private void Update()
        {
            foreach (var view in FindObjectsByType<DogView>(FindObjectsSortMode.None))
            {
                if (!view.IsBound)
                {
                    continue;
                }

                // Au milieu du corps, à la hauteur où l'évitement sonde lui-même.
                var centre = view.transform.position +
                             Vector3.up * (0.5f * view.transform.localScale.y);

                var count = Physics.OverlapSphereNonAlloc(centre, DogRadius, _hits);

                for (var i = 0; i < count; i++)
                {
                    var hit = _hits[i];

                    if (hit == null || hit.isTrigger ||
                        hit.bounds.size.y < DogNavigation.MinObstacleHeight ||
                        hit.transform.IsChildOf(view.transform))
                    {
                        continue;
                    }

                    // La profondeur d'enfoncement : la distance du centre au point le plus
                    // proche de la surface, retranchée du rayon. Zéro veut dire qu'on
                    // frôle, et frôler n'est pas traverser.
                    var depth = DogRadius - Vector3.Distance(centre, hit.ClosestPoint(centre));

                    if (depth <= 0.01f)
                    {
                        continue;
                    }

                    var key = view.Instance.DisplayName;

                    if (!_worst.TryGetValue(key, out var previous) || depth > previous.depth)
                    {
                        _worst[key] = (depth, hit.transform.name, view.transform.position);
                    }
                }
            }
        }

        /// <summary>Ce qu'on a vu depuis le début de la partie.</summary>
        public string Describe()
        {
            var report = new StringBuilder();
            report.AppendLine($"[Murs] {_worst.Count} chien(s) ont touché quelque chose.");

            foreach (var entry in _worst)
            {
                report.AppendLine($"  {entry.Key,-12} {entry.Value.depth:0.00} m dans " +
                                  $"« {entry.Value.what} » en {entry.Value.where:0.0}");
            }

            if (_worst.Count == 0)
            {
                report.AppendLine("  aucun contact.");
            }

            // Et la pose de chacun, à l'instant du relevé. « Le chien se bloque en
            // position couchée » ne se voit pas sur une capture prise ailleurs, et le nom
            // de l'état joué le dit sans ambiguïté.
            report.AppendLine("[Poses]");

            foreach (var view in FindObjectsByType<DogView>(FindObjectsSortMode.None))
            {
                if (!view.IsBound)
                {
                    continue;
                }

                var animator = view.GetComponent<Animator>();

                if (animator == null || animator.runtimeAnimatorController == null)
                {
                    continue;
                }

                var clips = animator.GetCurrentAnimatorClipInfo(0);
                var playing = clips.Length > 0 ? clips[0].clip.name : "(aucun)";

                report.AppendLine($"  {view.Instance.DisplayName,-12} {playing}");
            }

            return report.ToString();
        }
    }
}
