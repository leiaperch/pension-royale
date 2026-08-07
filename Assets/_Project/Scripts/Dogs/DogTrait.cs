using UnityEngine;

namespace PensionRoyale.Dogs
{
    /// <summary>
    /// Enveloppe ScriptableObject, pour éditer les traits dans l'inspecteur.
    ///
    /// **Dans son propre fichier, et il doit y rester.** Elle vivait dans `TraitData.cs`,
    /// à côté de la structure qu'elle enveloppe, ce qui se lisait bien mais viole la règle
    /// d'Unity : un `ScriptableObject` doit être déclaré dans un fichier qui porte son nom,
    /// sinon la liaison entre l'asset et sa classe peut se perdre à la réimportation.
    ///
    /// C'est arrivé, et le symptôme ne désignait rien : les quinze assets de trait se sont
    /// retrouvés avec `m_Script: {fileID: 0}`, donc chargés en `null`. La table paraissait
    /// pleine, sa vue en données sortait vide, aucun chien n'avait de caractère, et rien
    /// n'indiquait pourquoi. Il a fallu lire le YAML des assets pour le voir.
    /// </summary>
    [CreateAssetMenu(fileName = "Trait_", menuName = "Pension Royale/Trait", order = 3)]
    public class DogTrait : ScriptableObject
    {
        [SerializeField] private TraitData data = new TraitData();
        public TraitData Data => data;
    }
}
