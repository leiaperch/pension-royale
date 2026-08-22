using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Sort l'inventaire de la scene **deja ouverte**, sans en ouvrir aucune autre.
    ///
    /// Volontairement inoffensif : la personne est peut-etre en train de travailler
    /// dedans, et ouvrir une scene temoin lui ferait perdre sa vue et son travail non
    /// sauvegarde. Le temoin se releve plus tard, editeur ferme.
    /// </summary>
    public static class DumpActiveScene
    {
        public static void Execute()
        {
            Directory.CreateDirectory("Captures");

            var lines = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                // En culture invariante : la machine est en francais, et le point decimal
                // y devient une virgule -- qui est aussi le separateur des coordonnees.
                // Un releve qu'on ne peut pas relire ne sert a rien.
                .Select(t => string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{0}|{1:0.000}|{2:0.000}|{3:0.000}|{4:0.0}|{5:0.000}",
                    Chain(t), t.position.x, t.position.y, t.position.z,
                    t.eulerAngles.y, t.localScale.x))
                .OrderBy(l => l, System.StringComparer.Ordinal)
                .ToArray();

            File.WriteAllLines("Captures/inventaire_actuel.txt", lines, Encoding.UTF8);
            Debug.Log($"[Inventaire] {lines.Length} objets releves dans la scene ouverte.");
        }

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
