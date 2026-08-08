using System.Collections.Generic;
using System.IO;
using PensionRoyale.Agility;
using PensionRoyale.Dogs;
using PensionRoyale.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Construit le terrain de concours (GDD §4.3), sur le modèle des scènes du bain et de
    /// l'élevage : tout est recréé à chaque passe, rien n'est posé à la main.
    ///
    /// Une scène à part, et pas le jardin de la pension. Le parcours a sa caméra qui suit
    /// le chien à hauteur d'homme, son cadrage large et son tempo ; le jardin, lui, est vu
    /// de haut et de loin, à la bonne distance pour surveiller quatre chiens. Les deux
    /// cadrages sont inconciliables, et le jardin garde son parcours en décor — ce qu'il a
    /// toujours été.
    ///
    /// Le tracé n'est pas droit. Un couloir de cinquante mètres se lit d'un coup d'œil et
    /// n'apprend rien à personne : deux virages larges rendent l'obstacle suivant visible
    /// **juste avant** qu'il compte, ce qui est exactement ce qu'un jeu de rythme doit
    /// faire — donner à voir un temps d'avance, pas dix.
    /// </summary>
    public static class AgilitySceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Agility.unity";
        private const string DogPrefabPath = "Assets/_Project/Prefabs/Dog.prefab";
        private const string DatabasePath = "Assets/_Project/ScriptableObjects/BreedDatabase.asset";

        /// <summary>
        /// Les points du tracé. Le chien part au sud, remonte, tourne deux fois, et
        /// franchit la ligne au nord-est. Longueur développée : une soixantaine de mètres,
        /// soit un peu moins de vingt secondes de course à 4 m/s — la durée d'une chanson
        /// de jeu de rythme, et celle au-delà de laquelle un parcours mobile lasse.
        /// </summary>
        private static readonly Vector3[] Waypoints =
        {
            new(0f, 0f, -4f),
            new(0f, 0f, 14f),
            new(6f, 0f, 22f),
            new(18f, 0f, 24f),
            new(26f, 0f, 18f),
            new(30f, 0f, 6f),
            new(30f, 0f, -6f)
        };

        /// <summary>
        /// Les obstacles, en fraction du tracé et par type. Placés en proportion plutôt
        /// qu'en mètres : retoucher un virage ne doit pas déplacer tout le parcours.
        ///
        /// Le slalom est cinq portes rapprochées, et c'est le cœur du jeu : c'est le seul
        /// passage où l'on tape en rythme au lieu de viser un objet isolé.
        /// </summary>
        private static readonly (float at, AgilityObstacleKind kind, string prefab)[] Course =
        {
            (0.10f, AgilityObstacleKind.Haie, "SM_Prop_Obstacle_Jump_01"),
            (0.20f, AgilityObstacleKind.Cerceau, "SM_Prop_Obstacle_TubeJump_01"),
            (0.32f, AgilityObstacleKind.Haie, "SM_Prop_Obstacle_Jump_01"),
            // Un trente-sixième de tracé entre deux portes, et pas un trentième : à 2,2 m
            // d'écart les fenêtres larges se chevauchaient, et une tape destinée à la porte
            // suivante validait la précédente. Mesuré, pas estimé — voir AgilityCourseProbe.
            // À 2,7 m il reste 675 ms entre deux tapes à pleine allure, ce qui fait du
            // slalom le passage le plus rapide du parcours sans le rendre ambigu.
            (0.440f, AgilityObstacleKind.Slalom, "SM_Prop_Obstacle_Pole_Single_01"),
            (0.476f, AgilityObstacleKind.Slalom, "SM_Prop_Obstacle_Pole_Single_01"),
            (0.512f, AgilityObstacleKind.Slalom, "SM_Prop_Obstacle_Pole_Single_01"),
            (0.548f, AgilityObstacleKind.Slalom, "SM_Prop_Obstacle_Pole_Single_01"),
            (0.584f, AgilityObstacleKind.Slalom, "SM_Prop_Obstacle_Pole_Single_01"),
            (0.66f, AgilityObstacleKind.Rampe, "SM_Prop_Obstacle_Ramp_01"),
            (0.76f, AgilityObstacleKind.Bascule, "SM_Prop_Obstacle_SeeSaw_01"),
            (0.86f, AgilityObstacleKind.Cerceau, "SM_Prop_Obstacle_TubeJump_01"),
            (0.94f, AgilityObstacleKind.Haie, "SM_Prop_Obstacle_Jump_01")
        };

        /// <summary>
        /// Écart des piquets de part et d'autre du tracé. Le chien passe de l'autre côté,
        /// il balaie donc le double à chaque porte.
        /// </summary>
        private const float SlalomSpread = 0.55f;

        /// <summary>Le côté du prochain piquet. Ils alternent, c'est tout le principe.</summary>
        private static bool _slalomSide;

        [MenuItem("Pension Royale/Construire le terrain de concours")]
        public static void Run()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var dogPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DogPrefabPath);
            var database = AssetDatabase.LoadAssetAtPath<BreedDatabase>(DatabasePath);

            if (dogPrefab == null || database == null || database.Count == 0)
            {
                Debug.LogError("[Agility] Coque de chien ou catalogue manquant.");
                return;
            }

            BuildLighting();
            BuildGround();

            var trackObject = new GameObject("Tracé");
            var track = trackObject.AddComponent<AgilityTrack>();
            var points = BuildWaypoints(trackObject.transform);
            track.SetWaypoints(points);

            var markers = BuildObstacles(track, points);
            BuildDecor(track);

            var dogObject = (GameObject)PrefabUtility.InstantiatePrefab(dogPrefab);
            dogObject.name = "Concurrent";
            dogObject.transform.position = Waypoints[0];
            var dog = dogObject.GetComponent<DogView>();

            var camera = BuildCamera(dogObject.transform);

            var courseObject = new GameObject("Parcours");
            var controller = courseObject.AddComponent<AgilityController>();
            var controllerSo = new SerializedObject(controller);
            controllerSo.FindProperty("track").objectReferenceValue = track;
            controllerSo.FindProperty("dog").objectReferenceValue = dog;

            var markerArray = controllerSo.FindProperty("obstacles");
            markerArray.arraySize = markers.Count;

            for (var i = 0; i < markers.Count; i++)
            {
                markerArray.GetArrayElementAtIndex(i).objectReferenceValue = markers[i];
            }

            controllerSo.ApplyModifiedPropertiesWithoutUndo();

            var starterObject = new GameObject("Démarreur de parcours");
            var starter = starterObject.AddComponent<AgilitySceneStarter>();
            var starterSo = new SerializedObject(starter);
            starterSo.FindProperty("course").objectReferenceValue = controller;
            starterSo.FindProperty("dog").objectReferenceValue = dog;
            starterSo.FindProperty("breeds").objectReferenceValue = database;
            starterSo.ApplyModifiedPropertiesWithoutUndo();

            BuildInterface(controller, starter);

            EditorSceneManager.MarkSceneDirty(scene);
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath) ?? "Assets");
            EditorSceneManager.SaveScene(scene, ScenePath);

            Debug.Log($"[Agility] Scène enregistrée : {ScenePath}. " +
                      $"Tracé de {track.Length:0.0} m, {markers.Count} obstacles.");
        }

        // ---------------------------------------------------------------- le tracé

        private static List<Transform> BuildWaypoints(Transform parent)
        {
            var points = new List<Transform>();

            for (var i = 0; i < Waypoints.Length; i++)
            {
                var point = new GameObject($"Point {i + 1}").transform;
                point.SetParent(parent, false);
                point.position = Waypoints[i];
                points.Add(point);
            }

            return points;
        }

        /// <summary>
        /// Pose les obstacles sur le tracé, chacun tourné perpendiculairement à celui-ci.
        ///
        /// L'orientation n'est pas cosmétique : une haie posée dans l'axe de la course se
        /// franchit par le côté et ne se lit pas comme un obstacle. On la tourne donc face
        /// au chien, ce qui demande la direction du tracé à cet endroit précis — d'où le
        /// passage par <see cref="AgilityTrack"/> plutôt que par des angles écrits à la main.
        /// </summary>
        private static List<AgilityObstacleMarker> BuildObstacles(AgilityTrack track,
            IReadOnlyList<Transform> points)
        {
            var parent = new GameObject("Obstacles").transform;
            var markers = new List<AgilityObstacleMarker>();
            var length = track.Length;

            foreach (var entry in Course)
            {
                var distance = length * entry.at;
                track.Sample(distance, out var position, out var direction);

                var instance = Place(entry.prefab, position, parent);

                if (instance == null)
                {
                    continue;
                }

                instance.transform.rotation = Quaternion.LookRotation(direction);

                // Les piquets se posent en quinconce, de part et d'autre du tracé : c'est
                // ce qui fait un slalom plutôt qu'une rangée de poteaux. Le décalage est
                // ensuite écrit sur le marqueur, parce que c'est lui qui dit au chien de
                // quel côté passer — sans ça il slalomerait au hasard des piquets.
                var lateral = 0f;

                if (entry.kind == AgilityObstacleKind.Slalom)
                {
                    var side = Vector3.Cross(Vector3.up, direction).normalized;
                    lateral = _slalomSide ? SlalomSpread : -SlalomSpread;
                    _slalomSide = !_slalomSide;
                    instance.transform.position = position + side * lateral;
                }

                var marker = instance.AddComponent<AgilityObstacleMarker>();
                marker.Configure(entry.kind, lateral);
                markers.Add(marker);
            }

            return markers;
        }

        // --------------------------------------------------------------- le terrain

        /// <summary>
        /// La pelouse et ce qui la borde. Le terrain est large : la caméra suit le chien de
        /// biais et attrape facilement le bord du monde, ce qui se lit comme un trou.
        /// </summary>
        private static void BuildGround()
        {
            var ground = new GameObject("Terrain").transform;

            var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Pelouse";
            plane.transform.SetParent(ground, false);
            plane.transform.position = new Vector3(15f, -0.02f, 10f);
            plane.transform.localScale = new Vector3(9f, 1f, 9f);

            var grass = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.40f, 0.62f, 0.30f)
            };

            plane.GetComponent<Renderer>().sharedMaterial = grass;

            Directory.CreateDirectory("Assets/_Project/Materials");
            AssetDatabase.CreateAsset(grass, "Assets/_Project/Materials/Pelouse_Concours.mat");
        }

        /// <summary>
        /// Ce qui borde le parcours : une clôture qui suit le tracé de loin, et de la
        /// verdure. Sans elle, le concurrent court dans une plaine verte infinie.
        /// </summary>
        private static void BuildDecor(AgilityTrack track)
        {
            var decor = new GameObject("Décor").transform;
            var length = track.Length;

            // La clôture est posée à cinq mètres de part et d'autre du tracé, pas sur un
            // rectangle : elle épouse ainsi les virages, ce qui donne un couloir de
            // concours plutôt qu'un champ clos.
            for (var d = 0f; d < length; d += 2f)
            {
                track.Sample(d, out var position, out var direction);
                var side = Vector3.Cross(Vector3.up, direction).normalized;
                var angle = Quaternion.LookRotation(side).eulerAngles.y;

                Place("SM_Env_Fence_White_Straight_01", position + side * 5.5f, decor)
                    ?.transform.SetPositionAndRotation(position + side * 5.5f,
                        Quaternion.Euler(0f, angle, 0f));

                Place("SM_Env_Fence_White_Straight_01", position - side * 5.5f, decor)
                    ?.transform.SetPositionAndRotation(position - side * 5.5f,
                        Quaternion.Euler(0f, angle, 0f));
            }

            track.Sample(0f, out var start, out var startDirection);
            var startSide = Vector3.Cross(Vector3.up, startDirection).normalized;

            Place("SM_Env_Tree_01", start - startSide * 8f, decor);
            Place("SM_Env_Tree_02", start + startSide * 8.5f, decor);
            Place("SM_Prop_ParkBench_01", start - startSide * 6.5f, decor);
            Place("SM_Env_FlowerPatch_01", start + startSide * 6.5f, decor);

            track.Sample(length, out var finish, out var finishDirection);
            var finishSide = Vector3.Cross(Vector3.up, finishDirection).normalized;

            Place("SM_Env_Tree_02", finish - finishSide * 8f, decor);
            Place("SM_Env_Tree_01", finish + finishSide * 8f, decor);
            Place("SM_Prop_Streetlamp_01", finish + finishSide * 5f, decor);
        }

        private static void BuildLighting()
        {
            var sun = new GameObject("Soleil");
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.88f);
            light.intensity = 1.15f;
            light.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48f, 35f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.56f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.32f, 0.24f);
        }

        private static Camera BuildCamera(Transform target)
        {
            var cameraObject = new GameObject("Camera parcours");
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 55f;
            // Voir PensionSceneBuilder : c'est le rapport qui compte, pas les valeurs.
            // Le coin le plus éloigné du terrain est à 82 m ; 110 suffisent largement, et
            // remonter le plan proche de 0,10 à 0,30 vaut à lui seul un tiers de la
            // précision gagnée.
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 110f;
            camera.backgroundColor = new Color(0.55f, 0.74f, 0.88f);
            cameraObject.tag = "MainCamera";

            var follow = cameraObject.AddComponent<AgilityCamera>();
            var so = new SerializedObject(follow);
            so.FindProperty("target").objectReferenceValue = target;
            so.ApplyModifiedPropertiesWithoutUndo();

            return camera;
        }

        private static void BuildInterface(AgilityController controller,
            AgilitySceneStarter starter)
        {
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

            var ui = canvasObject.AddComponent<AgilityUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("course").objectReferenceValue = controller;
            so.FindProperty("starter").objectReferenceValue = starter;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject Place(string prefabName, Vector3 position, Transform parent)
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
                return instance;
            }

            Debug.LogWarning($"[Agility] Prefab introuvable : {prefabName}");
            return null;
        }
    }
}
