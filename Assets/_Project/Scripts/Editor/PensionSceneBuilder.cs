using System.Collections.Generic;
using System.IO;
using PensionRoyale;
using PensionRoyale.Dogs;
using PensionRoyale.Menu;
using PensionRoyale.Rooms;
using PensionRoyale.Shop;
using PensionRoyale.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Construit la scène jouable de la pension : quatre chambres, la caméra tactile, le
    /// pool de chiens, la fiche, et le runner qui relie le tout aux règles.
    /// Rejouable : la scène est recréée de zéro.
    /// </summary>
    public static class PensionSceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Pension.unity";
        private const string DogPrefabPath = "Assets/_Project/Prefabs/Dog.prefab";
        private const string SoDir = "Assets/_Project/ScriptableObjects";

        // Une chambre tous les six mètres, dans l'ordre du catalogue.
        private static readonly Vector3[] RoomPositions =
        {
            new Vector3(-9f, 0f, 0f),
            new Vector3(-3f, 0f, 0f),
            new Vector3(3f, 0f, 0f),
            new Vector3(9f, 0f, 0f)
        };

        [MenuItem("Pension Royale/Construire la scène de la pension")]
        public static void Run()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Chargements après NewScene, sinon les références sont invalidées en silence.
            var dogPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DogPrefabPath);
            var breeds = AssetDatabase.LoadAssetAtPath<BreedDatabase>($"{SoDir}/BreedDatabase.asset");
            var traits = AssetDatabase.LoadAssetAtPath<TraitTable>($"{SoDir}/TraitTable.asset");
            var needs = AssetDatabase.LoadAssetAtPath<NeedSettings>($"{SoDir}/NeedSettings.asset");
            var rooms = LoadAll<RoomDefinition>($"{SoDir}/Rooms");
            var decor = LoadAll<DecorItem>($"{SoDir}/Decor");

            if (dogPrefab == null || breeds == null || needs == null || rooms.Count == 0)
            {
                Debug.LogError("[Pension] Catalogues incomplets. Lancer d'abord les générateurs " +
                               "de races, de traits, de chambres et la coque de chien.");
                return;
            }

            BuildLighting();

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Sol";
            floor.transform.localScale = new Vector3(4f, 1f, 4f);

            // Une chambre visible par définition, avec son ancrage pour le chien.
            var anchors = new List<Transform>();

            for (var i = 0; i < rooms.Count; i++)
            {
                var position = i < RoomPositions.Length
                    ? RoomPositions[i]
                    : new Vector3(-9f + i * 6f, 0f, 0f);

                var room = new GameObject($"Chambre {rooms[i].DisplayName}");
                room.transform.position = position;

                Place("SM_Prop_Bed_01", position + new Vector3(0f, 0f, 1.4f), 180f, room.transform);
                Place("SM_Prop_Bowl_Food_01", position + new Vector3(-1.1f, 0f, -0.6f), 0f, room.transform);
                Place("SM_Prop_Bowl_Water_01", position + new Vector3(-0.4f, 0f, -0.9f), 0f, room.transform);
                Place("SM_Env_Fence_White_Straight_01", position + new Vector3(0f, 0f, -2.4f), 0f, room.transform);

                var anchor = new GameObject("Ancrage").transform;
                anchor.SetParent(room.transform, false);
                anchor.position = position + new Vector3(0.4f, 0f, 0.2f);
                anchor.rotation = Quaternion.Euler(0f, 200f, 0f);
                anchors.Add(anchor);
            }

            // Caméra tactile.
            var cameraObject = new GameObject("Camera pension");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.42f, 0.73f, 0.87f);
            camera.fieldOfView = 45f;
            camera.transform.position = new Vector3(0f, 8f, -9f);
            camera.transform.rotation = Quaternion.Euler(35f, 0f, 0f);
            cameraObject.AddComponent<AudioListener>();
            var rig = cameraObject.AddComponent<CameraRig>();

            var poolObject = new GameObject("Pool de chiens");
            var pool = poolObject.AddComponent<DogPool>();
            var poolSo = new SerializedObject(pool);
            poolSo.FindProperty("shellPrefab").objectReferenceValue = dogPrefab.GetComponent<DogView>();
            poolSo.FindProperty("prewarmCount").intValue = 8;
            poolSo.ApplyModifiedPropertiesWithoutUndo();

            // Interface.
            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }

            var canvasObject = new GameObject("Canvas");
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            var sheetObject = new GameObject("Fiche du chien");
            sheetObject.transform.SetParent(canvasObject.transform, false);
            var sheet = sheetObject.AddComponent<DogSheetUI>();

            // Le runner, qui relie tout.
            var runnerObject = new GameObject("Runner");
            var runner = runnerObject.AddComponent<PensionRunner>();
            var so = new SerializedObject(runner);
            so.FindProperty("breeds").objectReferenceValue = breeds;
            so.FindProperty("traits").objectReferenceValue = traits;
            so.FindProperty("needSettings").objectReferenceValue = needs;
            so.FindProperty("pool").objectReferenceValue = pool;
            so.FindProperty("cameraRig").objectReferenceValue = rig;
            so.FindProperty("saveFileName").stringValue = "pension_dev.json";

            WriteArray(so.FindProperty("roomDefinitions"), rooms.ToArray());
            WriteArray(so.FindProperty("decorItems"), decor.ToArray());
            WriteArray(so.FindProperty("roomAnchors"), anchors.ToArray());
            so.ApplyModifiedPropertiesWithoutUndo();

            var receptionObject = new GameObject("Accueil");
            receptionObject.transform.SetParent(canvasObject.transform, false);
            var reception = receptionObject.AddComponent<ReceptionUI>();
            var receptionSo = new SerializedObject(reception);
            receptionSo.FindProperty("runner").objectReferenceValue = runner;
            receptionSo.ApplyModifiedPropertiesWithoutUndo();

            var sheetSo = new SerializedObject(sheet);
            sheetSo.FindProperty("runner").objectReferenceValue = runner;
            sheetSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);

            Debug.Log($"[Pension] Scène enregistrée : {ScenePath}. " +
                      $"{rooms.Count} chambres, {decor.Count} décorations au catalogue.");
        }

        private static void WriteArray(SerializedProperty property, Object[] values)
        {
            property.arraySize = values.Length;

            for (var i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        private static List<T> LoadAll<T>(string folder) where T : Object
        {
            var result = new List<T>();

            if (!Directory.Exists(folder))
            {
                return result;
            }

            foreach (var guid in AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { folder }))
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));

                if (asset != null)
                {
                    result.Add(asset);
                }
            }

            result.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return result;
        }

        private static void BuildLighting()
        {
            var sunObject = new GameObject("Soleil");
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1f;
            sun.shadows = LightShadows.Soft;
            sunObject.transform.rotation = Quaternion.Euler(42f, 140f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.39f, 0.45f);
            RenderSettings.ambientEquatorColor = new Color(0.27f, 0.28f, 0.26f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.16f, 0.13f);
        }

        private static void Place(string prefabName, Vector3 position, float rotationY, Transform parent)
        {
            foreach (var guid in AssetDatabase.FindAssets($"{prefabName} t:Prefab"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);

                if (Path.GetFileNameWithoutExtension(path) != prefabName ||
                    !path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(path));
                instance.transform.SetParent(parent, false);
                instance.transform.position = position;
                instance.transform.rotation = Quaternion.Euler(0f, rotationY, 0f);
                return;
            }
        }
    }
}
