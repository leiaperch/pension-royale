using System.IO;
using System.Linq;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Sort la liste de tout ce que contient une scene, avec sa position dans le monde.
    ///
    /// Sert a retrouver ce qu'une personne a deplace a la main. Le diff du fichier de
    /// scene ne le dit pas : les objets sont des instances de prefab, leurs deplacements
    /// sont des surcharges, et Unity renumerote tout en reecrivant le fichier. Comparer
    /// deux inventaires par nom et par position, en revanche, marche toujours.
    /// </summary>
    public static class SceneInventory
    {
        public static void Execute()
        {
            // La scene de la personne est deja relevee ailleurs : on ne fait ici que le
            // temoin, pour ne pas risquer d'ecraser le releve par un doublon.
            Dump("Assets/_Project/Scenes/_Temoin.unity", "Captures/inventaire_temoin.txt");
        }

        private static void Dump(string scenePath, string outPath)
        {
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning($"[Inventaire] {scenePath} absent.");
                return;
            }

            EditorSceneManager.OpenScene(scenePath);
            Directory.CreateDirectory("Captures");

            var lines = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Select(t => string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{0}|{1:0.000}|{2:0.000}|{3:0.000}|{4:0.0}|{5:0.000}",
                    Chain(t), t.position.x, t.position.y, t.position.z,
                    t.eulerAngles.y, t.localScale.x))
                .OrderBy(l => l)
                .ToArray();

            File.WriteAllLines(outPath, lines, Encoding.UTF8);
            Debug.Log($"[Inventaire] {lines.Length} objets dans {scenePath} -> {outPath}");
        }

        /// <summary>Le chemin complet dans la hierarchie : deux niches se distinguent par leur parent.</summary>
        private static string Chain(Transform t)
        {
            var parts = new System.Collections.Generic.List<string>();

            for (var c = t; c != null; c = c.parent)
            {
                parts.Add(c.name);
            }

            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
