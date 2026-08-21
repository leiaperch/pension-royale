using System.Collections.Generic;
using NUnit.Framework;
using PensionRoyale.Breeding;
using PensionRoyale.Dogs;
using UnityEditor;
using UnityEngine;

namespace PensionRoyale.Tests
{
    /// <summary>
    /// Ticket « le tempérament vit sur la race, pas sur l'individu » : vérifie que le
    /// caractère est bien passé sur <see cref="DogInstance"/>, avec la race comme simple
    /// valeur de départ, et que l'héritage de portée (<see cref="PuppyFactory.Inherit"/>)
    /// est désormais réellement transmis au chiot.
    /// </summary>
    public class DogTemperamentTests
    {
        private readonly List<UnityEngine.Object> _assets = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _assets)
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }

            _assets.Clear();
        }

        private BreedDefinition Breed(string id)
        {
            var breed = ScriptableObject.CreateInstance<BreedDefinition>();
            _assets.Add(breed);

            var so = new SerializedObject(breed);
            so.FindProperty("breedId").stringValue = id;
            so.FindProperty("displayName").stringValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
            return breed;
        }

        /// <summary>Un couple valide, comme dans <c>BreedingTests</c> : un de chaque sexe.</summary>
        private (DogInstance mother, DogInstance father) Couple(BreedDefinition breed)
        {
            DogInstance female = null;
            DogInstance male = null;

            for (var i = 0; i < 200 && (female == null || male == null); i++)
            {
                var dog = new DogInstance(breed, $"Chien {i}", 0, DogStatus.Resident);

                if (dog.Sex == DogSex.Femelle)
                {
                    female ??= dog;
                }
                else
                {
                    male ??= dog;
                }
            }

            Assert.IsNotNull(female, "Aucune femelle tirée en 200 essais.");
            Assert.IsNotNull(male, "Aucun mâle tiré en 200 essais.");
            return (female, male);
        }

        [Test]
        public void Deux_chiens_de_meme_race_peuvent_avoir_un_caractere_different()
        {
            var breed = Breed("husky");

            var minEnergy = float.MaxValue;
            var maxEnergy = float.MinValue;

            for (var i = 0; i < 30; i++)
            {
                var dog = new DogInstance(breed, $"Chien {i}", 0, DogStatus.Guest);
                var energy = dog.GetTemperament(breed).energy;

                minEnergy = Mathf.Min(minEnergy, energy);
                maxEnergy = Mathf.Max(maxEnergy, energy);
            }

            Assert.Greater(maxEnergy - minEnergy, 0.01f,
                "Trente chiens de la même race ne devraient pas tous avoir exactement le " +
                "même tempérament : le caractère doit varier d'un individu à l'autre.");
        }

        [Test]
        public void Un_chiot_herite_du_temperament_que_calcule_Inherit()
        {
            var breed = Breed("husky");
            var (mother, father) = Couple(breed);

            const int seed = 1234;
            const int index = 0;

            var motherTemperament = mother.GetTemperament(breed);
            var fatherTemperament = father.GetTemperament(breed);
            var expected = PuppyFactory.Inherit(motherTemperament, fatherTemperament, seed, index);

            var puppy = PuppyFactory.Create(mother, father, breed, seed, index, "Chiot");
            var actual = puppy.GetTemperament(breed);

            Assert.AreEqual(expected.energy, actual.energy, 0.0001f,
                "Le chiot doit porter le tempérament calculé par PuppyFactory.Inherit, pas celui de la race.");
            Assert.AreEqual(expected.sociability, actual.sociability, 0.0001f);
            Assert.AreEqual(expected.dominance, actual.dominance, 0.0001f);
        }

        [Test]
        public void Une_sauvegarde_sans_le_champ_retombe_sur_le_temperament_de_la_race()
        {
            var breed = Breed("husky");

            // Format d'avant l'ajout du tempérament individuel : ni « temperament » ni
            // « hasTemperament » n'apparaissent dans le JSON.
            var json = "{\"id\":\"legacy\",\"breedId\":\"husky\",\"displayName\":\"Ancien\"}";
            var loaded = JsonUtility.FromJson<DogInstance>(json);

            Assert.IsNotNull(loaded, "Un ancien format doit rester lisible.");

            var t = loaded.GetTemperament(breed);

            Assert.AreEqual(breed.Temperament.energy, t.energy, 0.0001f);
            Assert.AreEqual(breed.Temperament.sociability, t.sociability, 0.0001f);
            Assert.AreEqual(breed.Temperament.dominance, t.dominance, 0.0001f);
        }
    }
}
