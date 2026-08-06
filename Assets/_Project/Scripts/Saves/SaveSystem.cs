using System;
using System.IO;
using UnityEngine;

namespace PensionRoyale.Saves
{
    /// <summary>
    /// Lecture et écriture des sauvegardes. Ticket J1-19.
    ///
    /// **Écriture atomique** : on écrit dans un fichier temporaire, puis on le substitue
    /// au fichier existant. Si l'application est tuée en plein bain, on perd au pire la
    /// dernière action, jamais la partie entière. Écrire directement dans le fichier
    /// final laisserait un JSON tronqué, illisible, et une partie perdue.
    /// </summary>
    public static class SaveSystem
    {
        public const string DefaultFileName = "pension.json";
        private const string TempSuffix = ".tmp";
        private const string BackupSuffix = ".bak";

        public static string DefaultPath => Path.Combine(Application.persistentDataPath, DefaultFileName);

        /// <summary>
        /// Écrit la sauvegarde. Renvoie false et journalise en cas d'échec, sans lever :
        /// une écriture ratée ne doit pas interrompre la partie en cours.
        /// </summary>
        public static bool Save(SaveGame save, string path, DateTime nowUtc)
        {
            if (save == null || string.IsNullOrEmpty(path))
            {
                Debug.LogError("[Save] Sauvegarde ou chemin nul.");
                return false;
            }

            save.Version = SaveGame.CurrentVersion;
            save.SavedAtUtc = nowUtc;

            var temp = path + TempSuffix;
            var backup = path + BackupSuffix;

            try
            {
                var directory = Path.GetDirectoryName(path);

                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(temp, JsonUtility.ToJson(save, true));

                if (File.Exists(path))
                {
                    // File.Replace conserve une copie de secours et remplace en une
                    // opération : à aucun moment le fichier final n'est partiel.
                    File.Replace(temp, path, backup);
                }
                else
                {
                    File.Move(temp, path);
                }

                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Save] Échec de l'écriture dans {path} : {exception.Message}");

                // Le temporaire raté ne doit pas traîner et faire croire à une sauvegarde.
                TryDelete(temp);
                return false;
            }
        }

        /// <summary>
        /// Charge une sauvegarde, en la migrant si besoin. Renvoie null si le fichier
        /// n'existe pas, et une partie neuve si le contenu est illisible.
        /// </summary>
        public static SaveGame Load(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return null;
            }

            try
            {
                var json = File.ReadAllText(path);

                if (string.IsNullOrWhiteSpace(json))
                {
                    Debug.LogWarning($"[Save] Fichier vide : {path}");
                    return RestoreBackup(path);
                }

                var save = JsonUtility.FromJson<SaveGame>(json);

                if (save == null)
                {
                    Debug.LogWarning($"[Save] Contenu illisible : {path}");
                    return RestoreBackup(path);
                }

                if (SaveMigrator.Migrate(save))
                {
                    Debug.Log($"[Save] Sauvegarde migrée en version {save.Version}.");
                }

                return save;
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Save] Échec de lecture de {path} : {exception.Message}");
                return RestoreBackup(path);
            }
        }

        public static bool Exists(string path) => !string.IsNullOrEmpty(path) && File.Exists(path);

        public static void Delete(string path)
        {
            TryDelete(path);
            TryDelete(path + TempSuffix);
            TryDelete(path + BackupSuffix);
        }

        /// <summary>
        /// Dernier recours : la copie laissée par File.Replace lors de la dernière
        /// écriture réussie. Mieux vaut une partie d'il y a une minute que rien.
        /// </summary>
        private static SaveGame RestoreBackup(string path)
        {
            var backup = path + BackupSuffix;

            if (!File.Exists(backup))
            {
                return null;
            }

            try
            {
                var save = JsonUtility.FromJson<SaveGame>(File.ReadAllText(backup));

                if (save != null)
                {
                    Debug.LogWarning("[Save] Fichier principal inutilisable, copie de secours chargée.");
                    SaveMigrator.Migrate(save);
                }

                return save;
            }
            catch
            {
                return null;
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[Save] Impossible de supprimer {path} : {exception.Message}");
            }
        }
    }
}
