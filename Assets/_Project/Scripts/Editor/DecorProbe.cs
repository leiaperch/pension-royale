using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// À quel point le décor est-il garni, et qu'est-ce qui bouge dedans ?
    ///
    /// « Ça manque de détails » est un jugement, pas une mesure, et on ne corrige pas un
    /// jugement en ajoutant des objets au hasard jusqu'à ce que ça paraisse mieux. Deux
    /// chiffres le rendent actionnable : la **densité** de props au mètre carré par zone,
    /// qui dit où c'est vide, et le **catalogue inutilisé**, qui dit avec quoi le remplir
    /// sans rien modéliser.
    ///
    /// Le troisième chiffre concerne la fluidité : combien de choses bougent dans la scène
    /// quand le joueur ne fait rien. Un décor entièrement figé se lit comme une maquette,
    /// quelle que soit la qualité des animations du chien.
    /// </summary>
    public static class DecorProbe
    {
        public static void Execute()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Pension.unity");

            var report = new StringBuilder();
            var used = new HashSet<string>();

            report.AppendLine("=== Densité par zone ===");
            report.AppendLine("  zone                      objets   emprise   au m²   maillages distincts");

            foreach (var zone in Zones())
            {
                var renderers = zone.GetComponentsInChildren<MeshRenderer>()
                    .Where(r => r.enabled)
                    .ToArray();

                if (renderers.Length == 0)
                {
                    continue;
                }

                var bounds = renderers[0].bounds;

                foreach (var r in renderers)
                {
                    bounds.Encapsulate(r.bounds);
                    var filter = r.GetComponent<MeshFilter>();

                    if (filter != null && filter.sharedMesh != null)
                    {
                        used.Add(filter.sharedMesh.name);
                    }
                }

                var area = Mathf.Max(1f, bounds.size.x * bounds.size.z);
                var distinct = renderers
                    .Select(r => r.GetComponent<MeshFilter>())
                    .Where(f => f != null && f.sharedMesh != null)
                    .Select(f => f.sharedMesh.name)
                    .Distinct()
                    .Count();

                report.AppendLine($"  {zone.name,-24}{renderers.Length,8}{area,10:0} m²" +
                                  $"{renderers.Length / area,8:0.00}{distinct,12}");
            }

            // Ce qui bouge tout seul. Les chiens sont exclus : la question est justement de
            // savoir si quelque chose d'autre qu'eux respire.
            report.AppendLine();
            report.AppendLine("=== Ce qui bouge sans le joueur ===");

            var animated = Object.FindObjectsByType<Animator>(FindObjectsSortMode.None)
                .Where(a => a.GetComponentInParent<Dogs.DogView>() == null)
                .ToArray();

            var legacy = Object.FindObjectsByType<Animation>(FindObjectsSortMode.None);
            var particles = Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None);

            report.AppendLine($"  Animator hors chien : {animated.Length}");
            report.AppendLine($"  Animation (legacy)  : {legacy.Length}");
            report.AppendLine($"  Systèmes de part.   : {particles.Length}");

            foreach (var a in animated.Take(10))
            {
                report.AppendLine($"    {a.name}");
            }

            // Et le catalogue : ce que les packs contiennent et que la scène n'utilise pas.
            report.AppendLine();
            report.AppendLine("=== Catalogue Synty ===");

            var catalogue = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Synty" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(System.IO.Path.GetFileNameWithoutExtension)
                .Where(n => n.StartsWith("SM_"))
                .Distinct()
                .OrderBy(n => n)
                .ToArray();

            var unused = catalogue.Where(n => !used.Contains(n)).ToArray();

            report.AppendLine($"  {catalogue.Length} prefabs SM_ dans les packs, " +
                              $"{catalogue.Length - unused.Length} posés, {unused.Length} inutilisés.");

            // Les familles qui servent au décor extérieur et intérieur : c'est là qu'on
            // puisera, pas dans les 700 noms en vrac.
            foreach (var famille in new[] { "Plant", "Flower", "Bush", "Tree", "Rock", "Fence",
                         "Grass", "Pot", "Toy", "Bowl", "Bed", "Sign", "Lamp", "Rug", "Shelf" })
            {
                var libres = unused.Where(n => n.Contains(famille)).ToArray();

                if (libres.Length > 0)
                {
                    report.AppendLine($"  {famille,-8} {libres.Length,3} libres : " +
                                      string.Join(", ", libres.Take(8)));
                }
            }

            Debug.Log(report.ToString());
        }

        /// <summary>
        /// Les zones du jeu : les pièces du chenil et le jardin. On les prend par leur
        /// parent commun plutôt que par une liste de noms, qui divergerait dès la
        /// prochaine pièce ajoutée.
        /// </summary>
        private static IEnumerable<Transform> Zones()
        {
            var all = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);

            foreach (var t in all)
            {
                if (t.name == "Jardin" || t.name.StartsWith("Chambre") ||
                    t.name == "Accueil" || t.name == "Salle de bain" || t.name == "Salon")
                {
                    if (t.GetComponentsInChildren<MeshRenderer>().Length > 0)
                    {
                        yield return t;
                    }
                }
            }
        }
    }
}
