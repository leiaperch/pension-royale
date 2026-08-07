using System.Reflection;
using NUnit.Framework;
using PensionRoyale.Dogs;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>
    /// Garde-fou sur la vue en données de la table des traits.
    ///
    /// Le bug d'origine, mesuré en jeu le 2026-08-07 : la table portait ses quinze traits
    /// mais en exposait zéro. Le générateur crée la table vide puis la remplit ; quelque
    /// chose avait lu la vue entre les deux, et le cache vide restait valable pour toute
    /// la session de l'éditeur — un ScriptableObject ne meurt pas entre deux parties.
    /// Conséquence invisible : aucun trait ne s'appliquait, aucun chien n'avait de passé,
    /// et la console recevait un avertissement par chien et par image.
    /// </summary>
    public class TraitTableTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        private static void SetTraits(TraitTable table, DogTrait[] traits)
        {
            typeof(TraitTable).GetField("traits", Hidden).SetValue(table, traits);
        }

        private static DogTrait MakeTrait(string id)
        {
            var trait = ScriptableObject.CreateInstance<DogTrait>();

            typeof(DogTrait).GetField("data", Hidden).SetValue(trait,
                new TraitData(id, $"il est {id}", new string[0], new string[0],
                    new NeedModifier[0], TraitEffect.None));

            return trait;
        }

        [Test]
        public void Une_table_remplie_apres_coup_expose_ses_traits()
        {
            var table = ScriptableObject.CreateInstance<TraitTable>();
            SetTraits(table, new DogTrait[0]);

            Assert.AreEqual(0, table.Data.Count, "Une table vide n'expose rien.");

            SetTraits(table, new[] { MakeTrait("craintif"), MakeTrait("gourmand") });

            Assert.AreEqual(2, table.Data.Count,
                "La vue doit suivre la table. C'est exactement le bug mesuré : quinze " +
                "traits en base, zéro exposés, pour toute la session.");
        }

        [Test]
        public void Une_entree_vide_est_ignoree_sans_bloquer_les_autres()
        {
            var table = ScriptableObject.CreateInstance<TraitTable>();
            SetTraits(table, new[] { MakeTrait("craintif"), null, MakeTrait("bavard") });

            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning,
                new System.Text.RegularExpressions.Regex("Entrée vide"));

            Assert.AreEqual(2, table.Data.Count);
        }

        [Test]
        public void La_vue_est_gardee_tant_que_la_table_ne_bouge_pas()
        {
            var table = ScriptableObject.CreateInstance<TraitTable>();
            SetTraits(table, new[] { MakeTrait("craintif") });

            Assert.AreSame(table.Data, table.Data,
                "Deux lectures de suite doivent rendre la même liste : la table est " +
                "relue à chaque image par la boucle de jeu.");
        }
    }
}
