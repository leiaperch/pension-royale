using UnityEditor.SceneManagement;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Enchaine les sondes qui repondent aux defauts signales, en une seule ouverture de
    /// projet : la ligne de commande en coute une par appel, et l ouverture domine tout.
    ///
    /// La scene est ouverte **ici**. Ni NavigationProbe ni GardenPlayProbe ne l ouvrent :
    /// ecrites du temps ou l editeur etait toujours ouvert dessus, elles travaillent sur la
    /// scene courante. En ligne de commande cette scene est vide, et elles annoncent alors
    /// qu il n y a aucun agres -- un diagnostic alarmant sur une scene qui n existe pas.
    /// </summary>
    public static class RunDiagnostics
    {
        public static void Execute()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Pension.unity");

            NavigationProbe.Execute();
            GardenPlayProbe.Execute();
        }
    }
}
