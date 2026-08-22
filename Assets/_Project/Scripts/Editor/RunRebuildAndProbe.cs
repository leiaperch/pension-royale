using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Reconstruit les scenes puis releve le profil des agres qui se montent.
    ///
    /// Existe pour une raison de circonstance : l'editeur est parfois ouvert, et la ligne
    /// de commande ne peut alors pas ouvrir le projet. Le pont d'outillage, lui, parle a
    /// l'editeur deja ouvert -- mais il execute une methode a la fois, d'ou cet
    /// enchainement ecrit une fois pour toutes plutot que retape a chaque passage.
    /// </summary>
    public static class RunRebuildAndProbe
    {
        public static void Execute()
        {
            RebuildNow.Execute();
            CrossHeightProbe.Execute();
        }
    }
}
