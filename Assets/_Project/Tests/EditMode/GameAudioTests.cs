using System;
using NUnit.Framework;
using PensionRoyale.Audio;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>
    /// Les sons se chargent-ils tous ?
    ///
    /// C'est le genre de panne qui ne se voit jamais en relisant du code : renommer un
    /// fichier, ou en déplacer un hors du dossier `Resources`, ne casse rien, ne lève
    /// rien, et rend simplement une action muette. Or une action muette ressemble à une
    /// action qui n'a pas marché — la règle du GDD §3.3 est précisément qu'aucune
    /// interaction ne se termine sans retour sonore.
    /// </summary>
    public class GameAudioTests
    {
        [Test]
        public void ChaqueSonAUnFichier()
        {
            foreach (GameSound sound in Enum.GetValues(typeof(GameSound)))
            {
                var clip = Load(sound);

                Assert.IsNotNull(clip,
                    $"Aucun fichier pour « {sound} ». Vérifier la table de GameAudio et " +
                    $"le dossier Resources/{GameAudio.Folder}.");
            }
        }

        /// <summary>
        /// Et durent-ils un temps plausible ? Un fichier vide se charge parfaitement et ne
        /// s'entend pas, ce qui est le même symptôme qu'un fichier absent en moins visible.
        /// </summary>
        [Test]
        public void AucunSonNestVide()
        {
            foreach (GameSound sound in Enum.GetValues(typeof(GameSound)))
            {
                var clip = Load(sound);

                if (clip == null)
                {
                    continue;
                }

                Assert.Greater(clip.length, 0.02f, $"« {sound} » ne dure rien.");

                // Ce sont des retours d'interaction, pas des musiques. Au-delà de cinq
                // secondes, quelque chose s'est glissé dans le mauvais dossier.
                Assert.Less(clip.length, 5f, $"« {sound} » dure {clip.length:0.0} s, " +
                                             "ce n'est plus un effet.");
            }
        }

        /// <summary>
        /// Jouer sans que le service soit installé ne doit rien casser. C'est le cas de
        /// tous les tests et de tous les bancs d'essai, où aucun objet « Sons » n'existe.
        /// </summary>
        [Test]
        public void JouerSansServiceNeLevePasDErreur()
        {
            Assert.DoesNotThrow(() => GameAudio.Play(GameSound.Tape));

            var next = 0f;
            Assert.DoesNotThrow(() =>
                GameAudio.PlayThrottled(GameSound.Brosse, ref next, 0.3f));
        }

        private static AudioClip Load(GameSound sound)
        {
            // Le nom de fichier n'est pas exposé par GameAudio : le test cherche donc au
            // même endroit, par le nom de l'énumération traduit à la main. C'est
            // volontairement une seconde source — un test qui lirait la table qu'il
            // vérifie ne vérifierait rien.
            var file = sound switch
            {
                GameSound.Tape => "ui_tape",
                GameSound.Ouverture => "ui_ouvre",
                GameSound.Fermeture => "ui_ferme",
                GameSound.TacheCochee => "ui_tache_cochee",
                GameSound.Refus => "ui_refus",
                GameSound.Selection => "ui_selection",
                GameSound.Pieces => "pieces",
                GameSound.Gamelle => "gamelle_pose",
                GameSound.Brosse => "brosse",
                GameSound.Reception => "reception_herbe",
                GameSound.AgilityParfait => "agility_parfait",
                GameSound.AgilityBien => "agility_bien",
                GameSound.AgilityRate => "agility_rate",
                GameSound.Medaille => "medaille",
                _ => null
            };

            Assert.IsNotNull(file, $"« {sound} » n'est pas listé dans le test : " +
                                   "un son a été ajouté sans son fichier.");

            return Resources.Load<AudioClip>($"{GameAudio.Folder}/{file}");
        }
    }
}
