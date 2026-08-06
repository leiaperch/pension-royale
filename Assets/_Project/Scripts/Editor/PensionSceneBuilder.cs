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

            // ----------------------------------------------------------------
            // Un vrai intérieur : un couloir, quatre chambres cloisonnées, des
            // murs. Vu du dessus sans toit, comme une maison de poupée : c'est ce
            // qui permet de voir dedans tout en restant dans un bâtiment.
            // ----------------------------------------------------------------
            // Mesuré, pas supposé : un panneau Synty fait 2,50 m de large, 2,90 m de
            // haut, et son **pivot est sur le bord droit**. On place donc par le centre
            // et on compense, sinon tout est décalé d'un demi-panneau.
            const float panel = 2.5f;
            const int panelsPerRoom = 2;          // chambres de 5 m
            const float roomSize = panel * panelsPerRoom;
            var roomCount = rooms.Count;

            var totalWidth = roomCount * roomSize;
            var left = -totalWidth * 0.5f;

            var building = new GameObject("Bâtiment").transform;

            // Sol, chambres plus couloir devant.
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Sol";
            floor.transform.SetParent(building, false);
            floor.transform.localScale = new Vector3(totalWidth / 10f, 1f, (roomSize + 7f) / 10f);
            floor.transform.position = new Vector3(0f, 0f, roomSize * 0.5f - 3.5f);

            var floorMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_SolPension" };
            floorMaterial.SetColor("_BaseColor", new Color(0.80f, 0.69f, 0.53f));
            floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;

            // Mur du fond, continu sur toute la largeur.
            for (var i = 0; i < roomCount * panelsPerRoom; i++)
            {
                PlaceWall(building, left + panel * (i + 0.5f), roomSize, 0f);
            }

            // Cloisons entre chambres, et les deux murs de bout. Pas de façade avant :
            // la pension se regarde comme une maison de poupée, sinon on ne voit rien
            // de ce qu'on fait à l'intérieur.
            for (var i = 0; i <= roomCount; i++)
            {
                for (var d = 0; d < panelsPerRoom; d++)
                {
                    PlaceWall(building, left + roomSize * i, panel * (d + 0.5f), 90f);
                }
            }

            // Aménagement et point d'ancrage du chien, chambre par chambre.
            var anchors = new List<Transform>();

            for (var i = 0; i < roomCount; i++)
            {
                var centre = new Vector3(left + roomSize * (i + 0.5f), 0f, roomSize * 0.5f);

                var room = new GameObject($"Chambre {rooms[i].DisplayName}");
                room.transform.SetParent(building, false);

                // Chaque chambre est meublée différemment : quatre pièces identiques
                // se voient tout de suite et donnent l'impression d'un décor bâclé.
                Place("SM_Prop_Bed_01", centre + new Vector3(1.3f, 0f, 1.5f), 200f + i * 12f, room.transform);
                Place("SM_Prop_Bowl_Food_01", centre + new Vector3(-1.5f, 0f, -0.6f), 0f, room.transform);
                Place("SM_Prop_Bowl_Water_01", centre + new Vector3(-0.8f, 0f, -1f), 0f, room.transform);
                Place("SM_Prop_Basket_01", centre + new Vector3(-1.7f, 0f, 1.6f), 30f, room.transform);
                Place("SM_Prop_BathroomRug_01", centre + new Vector3(0.1f, 0.01f, 0.2f), i * 25f, room.transform);

                // Jouets qui traînent, un par chambre, différents.
                var toys = new[] { "SM_Prop_Ball_01", "SM_Prop_Toy_Duck_01", "SM_Prop_Bone_01", "SM_Prop_Toy_RubberBone_01" };
                Place(toys[i % toys.Length], centre + new Vector3(0.9f, 0f, -1.3f), i * 40f, room.transform);

                var extras = new[] { "SM_Prop_Ball_02", "SM_Prop_Stick_01", "SM_Prop_Toy_Chicken_01", "SM_Prop_Disc_Red_01" };
                Place(extras[i % extras.Length], centre + new Vector3(-1.9f, 0f, 0.5f), i * 70f, room.transform);

                // Un peu de vie contre le mur du fond.
                Place("SM_Env_Bush_02", centre + new Vector3(1.9f, 0f, 2.1f), 0f, room.transform);

                var anchor = new GameObject("Ancrage").transform;
                anchor.SetParent(room.transform, false);
                anchor.position = centre + new Vector3(0.1f, 0f, -0.4f);
                anchor.rotation = Quaternion.Euler(0f, 180f, 0f);
                anchors.Add(anchor);
            }

            // Le couloir devant les chambres, là où circule la joueuse.
            Place("SM_Prop_ParkBench_01", new Vector3(left + 1.8f, 0f, -3f), 0f, building);
            Place("SM_Prop_TowelRack_01", new Vector3(left + 5f, 0f, -3.4f), 0f, building);
            Place("SM_Prop_Bucket_01", new Vector3(left + 6.4f, 0f, -3.1f), 25f, building);
            Place("SM_Prop_FoodBag_01", new Vector3(left + 7.6f, 0f, -3.3f), -15f, building);
            Place("SM_Prop_Carrier_01", new Vector3(left + 9.2f, 0f, -3f), 40f, building);
            Place("SM_Prop_Brush_Round_01", new Vector3(left + 10.4f, 0f, -3.2f), 0f, building);
            Place("SM_Env_FlowerPatch_01", new Vector3(left + totalWidth - 2f, 0f, -3.2f), 0f, building);
            Place("SM_Env_Bush_03", new Vector3(left + totalWidth - 0.6f, 0f, -3f), 0f, building);
            Place("SM_Prop_Streetlamp_01", new Vector3(left - 0.8f, 0f, -3.6f), 0f, building);

            // Un parcours d'agility replié dans le couloir : c'est du décor aujourd'hui,
            // et ce sera le mini-jeu du ticket J2-06 sans racheter quoi que ce soit.
            Place("SM_Prop_Obstacle_Jump_01", new Vector3(left + 2.6f, 0f, -5f), 0f, building);
            Place("SM_Prop_Obstacle_Poles_01", new Vector3(left + 5.4f, 0f, -5.2f), 0f, building);
            Place("SM_Prop_Obstacle_TubeJump_01", new Vector3(left + 8.4f, 0f, -5f), 0f, building);

            // Caméra tactile.
            var cameraObject = new GameObject("Camera pension");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.42f, 0.73f, 0.87f);
            camera.fieldOfView = 45f;
            camera.transform.position = new Vector3(0f, 12.5f, -11f);
            camera.transform.LookAt(new Vector3(0f, 0f, 2.5f));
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
            // Une maison de poupée sans toit s'éclaire **par l'avant et par le haut**.
            // Un soleil rasant venu de l'arrière projette le mur du fond sur toute la
            // pièce et plonge l'intérieur dans le noir.
            var sunObject = new GameObject("Soleil");
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.97f, 0.9f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.45f;
            sunObject.transform.rotation = Quaternion.Euler(62f, -20f, 0f);

            // Ambiant plus généreux que dehors : sans lui, tout ce qui n'est pas frappé
            // directement par le soleil devient illisible entre les cloisons.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.60f, 0.66f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.47f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.33f, 0.30f, 0.26f);
        }

        /// <summary>
        /// Pose un panneau de mur **par son centre**. Le pivot Synty étant sur le bord
        /// droit, on décale d'un demi-panneau dans la direction locale +X.
        /// </summary>
        private static void PlaceWall(Transform parent, float centreX, float centreZ, float rotationY)
        {
            var rotation = Quaternion.Euler(0f, rotationY, 0f);
            var offset = rotation * new Vector3(1.25f, 0f, 0f);
            Place("SM_Bld_House_InteriorWall_01",
                new Vector3(centreX, 0f, centreZ) + offset, rotationY, parent);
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
