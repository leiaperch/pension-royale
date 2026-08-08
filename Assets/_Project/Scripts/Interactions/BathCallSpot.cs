using UnityEngine;

namespace PensionRoyale.Interactions
{
    /// <summary>
    /// La douche de la salle de bain, sur laquelle on appelle un chien à laver.
    ///
    /// Elle répare un angle mort de la navigation. La salle de bain est une pièce **sans
    /// occupant** : aucun chien n'y vit, donc rien ne s'y sélectionne, donc l'étagère
    /// d'outils n'y apparaît pas et la fiche du chien non plus. On pouvait y entrer et
    /// n'avoir strictement rien à y faire — il fallait ressortir, retrouver la chambre du
    /// chien, ouvrir sa fiche et appuyer sur « Laver ». La pièce dédiée au bain était le
    /// seul endroit d'où l'on ne pouvait pas en donner un.
    ///
    /// Le geste est le même qu'au jardin, et c'est voulu : deux tapes sur un objet
    /// appellent un chien dessus. Une seule tape serait dangereuse ici, puisqu'elle
    /// changerait de scène.
    /// </summary>
    public class BathCallSpot : MonoBehaviour
    {
    }
}
