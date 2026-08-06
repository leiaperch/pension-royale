using System.Collections.Generic;
using System.IO;
using PensionRoyale;
using PensionRoyale.Dogs;
using PensionRoyale.Menu;
using PensionRoyale.Rooms;
using PensionRoyale.Interactions;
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
            floor.transform.localScale = new Vector3((totalWidth + roomSize * 2f) / 10f, 1f, (roomSize + 5f) / 10f);
            floor.transform.position = new Vector3(0f, 0f, roomSize * 0.5f - 2.5f);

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
                MakeBowl("SM_Prop_Bowl_Blue_01", "SM_Prop_Bowl_Food_01", FixtureKind.Gamelle,
                    rooms[i].RoomId, centre + new Vector3(-1.5f, 0f, -0.6f), room.transform);

                MakeBowl("SM_Prop_Bowl_Green_01", "SM_Prop_Bowl_Water_01", FixtureKind.Ecuelle,
                    rooms[i].RoomId, centre + new Vector3(-0.8f, 0f, -1f), room.transform);
                Place("SM_Prop_Basket_01", centre + new Vector3(-1.7f, 0f, 1.6f), 30f, room.transform);
                Place("SM_Prop_BathroomRug_01", centre + new Vector3(0.1f, 0.01f, 0.2f), i * 25f, room.transform);

                // Jouets qui traînent, un par chambre, différents.
                var toys = new[] { "SM_Prop_Ball_01", "SM_Prop_Toy_Duck_01", "SM_Prop_Bone_01", "SM_Prop_Toy_RubberBone_01" };
                Place(toys[i % toys.Length], centre + new Vector3(0.9f, 0f, -1.3f), i * 40f, room.transform);

                var extras = new[] { "SM_Prop_Ball_02", "SM_Prop_Stick_01", "SM_Prop_Toy_Chicken_01", "SM_Prop_Disc_Red_01" };
                Place(extras[i % extras.Length], centre + new Vector3(-1.9f, 0f, 0.5f), i * 70f, room.transform);

                // Rien d'extérieur ici : un buisson dans une chambre, c'est du remplissage
                // qui se voit. Le mobilier alterne d'une chambre à l'autre.
                var furniture = new[] { "SM_Prop_BedsideTable_01", "SM_Prop_Bookshelf_01",
                                        "SM_Prop_Lamp_01", "SM_Prop_Chair_01" };
                Place(furniture[i % furniture.Length], centre + new Vector3(1.9f, 0f, 2.1f), 180f, room.transform);

                var anchor = new GameObject("Ancrage").transform;
                anchor.SetParent(room.transform, false);
                anchor.position = centre + new Vector3(0.1f, 0f, -0.4f);
                anchor.rotation = Quaternion.Euler(0f, 180f, 0f);
                anchors.Add(anchor);
            }

            // Le couloir devant les chambres, là où circule la joueuse.
            // ----------------------------------------------------------------
            // La maison complète. Trois zones lisibles depuis la vue d'ensemble :
            // l'accueil à gauche où les gens arrivent, les chambres au centre, la
            // salle de bain à droite. Le jardin est **dehors**, devant la façade.
            // ----------------------------------------------------------------
            var corridorZ = -3.2f;

            // Couloir de service : uniquement du matériel de toilettage.
            Place("SM_Prop_TowelRack_01", new Vector3(left + 3f, 0f, corridorZ), 0f, building);
            Place("SM_Prop_FoodBag_01", new Vector3(left + 5.2f, 0f, corridorZ + 0.2f), -15f, building);
            Place("SM_Prop_Carrier_01", new Vector3(left + 7.4f, 0f, corridorZ), 40f, building);
            Place("SM_Prop_Shelf_01_Combined", new Vector3(left + 9.6f, 0f, corridorZ - 0.3f), 0f, building);

            // --- L'accueil, à gauche : c'est par là qu'on entre. ---
            var lobby = new GameObject("Accueil").transform;
            lobby.SetParent(building, false);
            var lobbyX = left - roomSize * 0.5f;

            for (var d = 0; d < panelsPerRoom; d++)
            {
                PlaceWall(lobby, left - roomSize, panel * (d + 0.5f), 90f);
            }

            for (var i = 0; i < panelsPerRoom; i++)
            {
                PlaceWall(lobby, left - roomSize + panel * (i + 0.5f), roomSize, 0f);
            }

            Place("SM_Prop_Desk_01", new Vector3(lobbyX, 0f, roomSize * 0.6f), 180f, lobby);
            Place("SM_Prop_DeskChair_01", new Vector3(lobbyX, 0f, roomSize * 0.6f - 1.1f), 0f, lobby);
            Place("SM_Prop_Chair_01", new Vector3(lobbyX - 1.6f, 0f, 0.8f), 20f, lobby);
            Place("SM_Prop_Chair_01", new Vector3(lobbyX + 1.2f, 0f, 0.4f), -25f, lobby);
            Place("SM_Prop_Plant_01", new Vector3(lobbyX + 1.9f, 0f, roomSize - 1f), 0f, lobby);

            var visitorAnchor = new GameObject("Point d'arrivée").transform;
            visitorAnchor.SetParent(lobby, false);
            visitorAnchor.position = new Vector3(lobbyX, 0f, corridorZ + 0.6f);

            // --- La salle de bain, à droite. ---
            var bathroom = new GameObject("Salle de bain").transform;
            bathroom.SetParent(building, false);
            var bathX = left + totalWidth + roomSize * 0.5f;

            for (var d = 0; d < panelsPerRoom; d++)
            {
                PlaceWall(bathroom, left + totalWidth + roomSize, panel * (d + 0.5f), 90f);
            }

            for (var i = 0; i < panelsPerRoom; i++)
            {
                PlaceWall(bathroom, left + totalWidth + panel * (i + 0.5f), roomSize, 0f);
            }

            Place("SM_Prop_Bath_01", new Vector3(bathX, 0f, roomSize * 0.55f), 0f, bathroom);
            Place("SM_Prop_BathroomSink_01", new Vector3(bathX + 1.8f, 0f, roomSize - 1f), -90f, bathroom);
            Place("SM_Prop_BathroomRug_01", new Vector3(bathX, 0.01f, 0.8f), 0f, bathroom);
            Place("SM_Prop_Bucket_01", new Vector3(bathX - 1.9f, 0f, 1.2f), 25f, bathroom);
            Place("SM_Prop_Brush_Round_01", new Vector3(bathX - 1.6f, 0f, 2.2f), 0f, bathroom);

            // --- Le jardin, DEVANT la maison et à ciel ouvert. ---
            var garden = new GameObject("Jardin").transform;
            garden.SetParent(building, false);
            var gardenZ = -11f;

            var lawn = GameObject.CreatePrimitive(PrimitiveType.Plane);
            lawn.name = "Pelouse";
            lawn.transform.SetParent(garden, false);
            lawn.transform.localScale = new Vector3((totalWidth + roomSize * 2f) / 10f, 1f, 1.1f);
            lawn.transform.position = new Vector3(0f, -0.02f, gardenZ + 1f);

            var lawnMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_Pelouse" };
            lawnMaterial.SetColor("_BaseColor", new Color(0.42f, 0.62f, 0.33f));
            lawn.GetComponent<Renderer>().sharedMaterial = lawnMaterial;

            // Le parcours d'agility a enfin sa place : dehors, sur l'herbe.
            Place("SM_Prop_Obstacle_Jump_01", new Vector3(-5f, 0f, gardenZ), 0f, garden);
            Place("SM_Prop_Obstacle_Poles_01", new Vector3(-1f, 0f, gardenZ - 0.4f), 0f, garden);
            Place("SM_Prop_Obstacle_TubeJump_01", new Vector3(3.4f, 0f, gardenZ), 0f, garden);
            Place("SM_Prop_Obstacle_Ramp_01", new Vector3(7f, 0f, gardenZ - 0.3f), 0f, garden);
            Place("SM_Prop_Ball_Thrower_01", new Vector3(-8f, 0f, gardenZ + 1.6f), 20f, garden);

            // Clôture du jardin, pour que les chiens ne sortent pas.
            for (var x = -12f; x <= 12f; x += 2f)
            {
                Place("SM_Env_Fence_White_Straight_01", new Vector3(x, 0f, gardenZ - 3f), 0f, garden);
            }

            Place("SM_Env_Tree_01", new Vector3(-12.5f, 0f, gardenZ - 1f), 0f, garden);
            Place("SM_Env_Tree_02", new Vector3(12.5f, 0f, gardenZ - 1.5f), 90f, garden);
            Place("SM_Env_FlowerPatch_01", new Vector3(-9.5f, 0f, gardenZ - 2.4f), 0f, garden);
            Place("SM_Env_Bush_03", new Vector3(9.5f, 0f, gardenZ - 2.2f), 0f, garden);
            Place("SM_Prop_Streetlamp_01", new Vector3(0f, 0f, gardenZ - 2.8f), 0f, garden);

            // Caméra tactile.
            var cameraObject = new GameObject("Camera pension");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.42f, 0.73f, 0.87f);
            camera.fieldOfView = 45f;
            camera.transform.position = new Vector3(0f, 17f, -18f);
            camera.transform.LookAt(new Vector3(0f, 0f, -1f));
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

            BuildToolShelf(camera, rig, runner);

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

        private static GameObject Place(string prefabName, Vector3 position, float rotationY, Transform parent)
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
                return instance;
            }

            // Un prefab manquant doit se voir : sinon l'accueil est vide et on cherche
            // longtemps pourquoi, alors qu'il suffisait de lire un nom mal orthographié.
            Debug.LogWarning($"[Pension] Prefab introuvable : {prefabName}");
            return null;
        }

        /// <summary>
        /// Pose une gamelle utilisable : le récipient, plus son contenu, qui n'apparaît
        /// qu'une fois remplie.
        ///
        /// Le pack sépare les deux, et c'est une bonne nouvelle : « SM_Prop_Bowl_Food_01 »
        /// n'est pas une gamelle mais **le tas de croquettes**, large de vingt centimètres
        /// et haut de deux. Posé seul, il est invisible à la distance de la caméra, ce qui
        /// donnait des chambres sans gamelle. Le récipient, c'est « Bowl_Blue » ou
        /// « Bowl_Green ».
        /// </summary>
        private static void MakeBowl(string bowlPrefab, string contentPrefab, FixtureKind kind,
            string roomId, Vector3 position, Transform parent)
        {
            var instance = Place(bowlPrefab, position, 0f, parent);

            if (instance == null)
            {
                return;
            }

            var box = instance.GetComponent<BoxCollider>();

            if (box == null)
            {
                box = instance.AddComponent<BoxCollider>();
            }

            // Volume généreux : viser une gamelle au doigt sur un téléphone est
            // impossible si le collider colle au maillage.
            box.size = new Vector3(0.7f, 0.5f, 0.7f);
            box.center = new Vector3(0f, 0.2f, 0f);

            var content = Place(contentPrefab, position, 0f, instance.transform);

            if (content != null)
            {
                content.name = "Contenu";
                content.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            }

            var fixture = instance.AddComponent<RoomFixture>();
            fixture.Configure(kind, roomId, content);
        }

        /// <summary>
        /// L'étagère d'outils : de vrais objets 3D accrochés devant la caméra, qu'on
        /// détache pour s'en servir. Elle ne se montre qu'une fois dans un box.
        /// </summary>
        private static void BuildToolShelf(Camera camera, CameraRig rig, PensionRunner runner)
        {
            var shelf = new GameObject("Étagère d'outils");
            shelf.transform.SetParent(camera.transform, false);

            // Devant la caméra et en bas de l'écran, assez près pour être gros au doigt.
            shelf.transform.localPosition = new Vector3(0f, -1.35f, 3.4f);
            shelf.transform.localRotation = Quaternion.Euler(-15f, 0f, 0f);

            var tools = new[]
            {
                (kind: ToolKind.Croquettes, prefab: "SM_Prop_FoodBag_01", scale: 1.6f),
                (kind: ToolKind.Eau,        prefab: "SM_Prop_Can_01",     scale: 1.8f),
                (kind: ToolKind.Brosse,     prefab: "SM_Prop_Brush_Round_01", scale: 2.4f),
                (kind: ToolKind.Balle,      prefab: "SM_Prop_Ball_01",    scale: 2.4f)
            };

            var slots = new List<WorldToolTray.ToolSlot>();
            var x = -(tools.Length - 1) * 0.5f * 0.62f;

            foreach (var tool in tools)
            {
                var holder = new GameObject(tool.kind.ToString());
                holder.transform.SetParent(shelf.transform, false);
                holder.transform.localPosition = new Vector3(x, 0f, 0f);
                holder.transform.localScale = Vector3.one * tool.scale;
                x += 0.62f;

                var prop = Place(tool.prefab, Vector3.zero, 0f, holder.transform);

                if (prop != null)
                {
                    prop.transform.localPosition = Vector3.zero;
                }

                // Le volume de préhension est porté par le support, pas par le maillage :
                // les objets du pack n'ont pas tous un collider, et un sac de croquettes
                // sans collider ne se prend pas.
                var box = holder.AddComponent<BoxCollider>();
                box.size = Vector3.one * 0.34f;
                box.center = new Vector3(0f, 0.12f, 0f);

                slots.Add(new WorldToolTray.ToolSlot { kind = tool.kind, prop = holder.transform });
            }

            var tray = shelf.AddComponent<WorldToolTray>();
            var so = new SerializedObject(tray);
            so.FindProperty("runner").objectReferenceValue = runner;
            so.FindProperty("cameraRig").objectReferenceValue = rig;
            so.FindProperty("worldCamera").objectReferenceValue = camera;

            var array = so.FindProperty("slots");
            array.arraySize = slots.Count;

            for (var i = 0; i < slots.Count; i++)
            {
                var element = array.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("kind").enumValueIndex = (int)slots[i].kind;
                element.FindPropertyRelative("prop").objectReferenceValue = slots[i].prop;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
