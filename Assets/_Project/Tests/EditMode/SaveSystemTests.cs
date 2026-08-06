using System;
using System.IO;
using NUnit.Framework;
using PensionRoyale.Saves;
using UnityEngine;
using UnityEngine.TestTools;

namespace PensionRoyale.Tests
{
    /// <summary>Vérifications du ticket J1-19 : rien ne doit pouvoir corrompre une partie.</summary>
    public class SaveSystemTests
    {
        private string _directory;
        private string _path;
        private static readonly DateTime Now = new DateTime(2026, 8, 6, 10, 0, 0, DateTimeKind.Utc);

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "PensionRoyaleTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "pension.json");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }

        [Test]
        public void Un_aller_retour_conserve_le_contenu()
        {
            var save = new SaveGame { Prestige = 4 };
            save.Wallet.AddCoins(340);

            Assert.IsTrue(SaveSystem.Save(save, _path, Now));

            var loaded = SaveSystem.Load(_path);

            Assert.IsNotNull(loaded);
            Assert.AreEqual(4, loaded.Prestige);
            Assert.AreEqual(540, loaded.Wallet.Coins, "200 de départ plus 340 ajoutés.");
            Assert.AreEqual(Now, loaded.SavedAtUtc);
        }

        [Test]
        public void Une_ecriture_interrompue_ne_detruit_pas_la_partie_precedente()
        {
            var first = new SaveGame { Prestige = 1 };
            SaveSystem.Save(first, _path, Now);

            // On simule une application tuée en plein milieu : le fichier temporaire
            // existe et il est tronqué, mais le renommage n'a jamais eu lieu.
            File.WriteAllText(_path + ".tmp", "{\"version\":1,\"prest");

            var loaded = SaveSystem.Load(_path);

            Assert.IsNotNull(loaded, "La sauvegarde précédente doit rester lisible.");
            Assert.AreEqual(1, loaded.Prestige);
        }

        [Test]
        public void Un_fichier_illisible_bascule_sur_la_copie_de_secours()
        {
            var first = new SaveGame { Prestige = 7 };
            SaveSystem.Save(first, _path, Now);

            // Deuxième écriture : File.Replace crée la copie de secours.
            var second = new SaveGame { Prestige = 8 };
            SaveSystem.Save(second, _path, Now.AddMinutes(1));

            File.WriteAllText(_path, "ceci n'est pas du json");

            LogAssert.ignoreFailingMessages = true;
            var loaded = SaveSystem.Load(_path);
            LogAssert.ignoreFailingMessages = false;

            Assert.IsNotNull(loaded, "La copie de secours doit prendre le relais.");
            Assert.AreEqual(7, loaded.Prestige, "La copie de secours est l'avant-dernière écriture.");
        }

        [Test]
        public void Charger_un_fichier_absent_renvoie_null_sans_planter()
        {
            Assert.IsNull(SaveSystem.Load(Path.Combine(_directory, "inexistant.json")));
            Assert.IsFalse(SaveSystem.Exists(_path));
        }

        [Test]
        public void Une_sauvegarde_sans_version_est_migree()
        {
            // Format d'avant l'ajout du champ de version : il vaut 0 par défaut.
            File.WriteAllText(_path, "{\"prestige\":3}");

            var loaded = SaveSystem.Load(_path);

            Assert.IsNotNull(loaded);
            Assert.AreEqual(SaveGame.CurrentVersion, loaded.Version,
                "Le chargement doit avoir migré la sauvegarde.");
            Assert.AreEqual(3, loaded.Prestige, "La migration ne doit rien perdre.");
        }

        [Test]
        public void Une_sauvegarde_plus_recente_que_le_jeu_est_signalee_mais_chargee()
        {
            File.WriteAllText(_path, "{\"version\":99,\"prestige\":2}");

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("plus récente"));
            var loaded = SaveSystem.Load(_path);

            Assert.IsNotNull(loaded);
            Assert.AreEqual(2, loaded.Prestige);
        }

        [Test]
        public void Sauver_cree_l_arborescence_manquante()
        {
            var nested = Path.Combine(_directory, "a", "b", "pension.json");

            Assert.IsTrue(SaveSystem.Save(new SaveGame(), nested, Now));
            Assert.IsTrue(File.Exists(nested));
        }

        [Test]
        public void Supprimer_efface_aussi_le_temporaire_et_la_copie_de_secours()
        {
            SaveSystem.Save(new SaveGame(), _path, Now);
            SaveSystem.Save(new SaveGame(), _path, Now.AddMinutes(1));
            File.WriteAllText(_path + ".tmp", "residu");

            SaveSystem.Delete(_path);

            Assert.IsFalse(File.Exists(_path));
            Assert.IsFalse(File.Exists(_path + ".tmp"));
            Assert.IsFalse(File.Exists(_path + ".bak"));
        }
    }
}
