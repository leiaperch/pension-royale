using System.IO;
using PensionRoyale.Dogs;
using PensionRoyale.Interactions;
using PensionRoyale.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Construit la scène du bain (ticket J1-09) et les assets qu'elle demande.
    /// Rejouable : tout est recréé, jamais réutilisé tel quel.
    /// </summary>
    public static class BathSceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Bain.unity";
        private const string SpotPrefabPath = "Assets/_Project/Prefabs/DirtSpot.prefab";
        private const string SpotMaterialPath = "Assets/_Project/Settings/M_Dirt.mat";
        private const string ShakeControllerPath = "Assets/_Project/Settings/Dog_Shake.controller";
        private const string DogPrefabPath = "Assets/_Project/Prefabs/Dog.prefab";
        private const string DatabasePath = "Assets/_Project/ScriptableObjects/BreedDatabase.asset";

        [MenuItem("Pension Royale/Construire la scène du bain")]
        public static void Run()
        {
            var spotPrefab = BuildDirtSpotPrefab();
            var shakeController = BuildShakeController();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Chargements après NewScene, sinon les références sont invalidées en silence.
            var dogPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DogPrefabPath);
            var database = AssetDatabase.LoadAssetAtPath<BreedDatabase>(DatabasePath);
            spotPrefab = AssetDatabase.LoadAssetAtPath<DirtSpot>(SpotPrefabPath);
            shakeController = AssetDatabase.LoadAssetAtPath<AnimatorController>(ShakeControllerPath);

            if (dogPrefab == null || database == null || database.Count == 0)
            {
                Debug.LogError("[Bain] Coque de chien ou catalogue manquant. " +
                               "Lancer d'abord la génération des races et la coque.");
                return;
            }

            BuildLighting();

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Sol";
            floor.transform.localScale = new Vector3(2f, 1f, 2f);

            Place("SM_Prop_Bath_01", new Vector3(0f, 0f, 0f), 0f);
            Place("SM_Prop_BathroomRug_01", new Vector3(0f, 0.01f, -1.6f), 0f);
            Place("SM_Prop_BathroomSink_01", new Vector3(2.8f, 0f, 1.5f), -90f);

            // Habillage : le coin toilettage se lit avant même qu'on ait frotté.
            Place("SM_Prop_TowelRack_01", new Vector3(-1.9f, 0f, 0.9f), 90f);
            Place("SM_Prop_Bucket_01", new Vector3(1.35f, 0f, -1.1f), 25f);
            Place("SM_Item_Soap_01", new Vector3(-0.72f, 0.62f, -0.55f), 15f);

            // La brosse tenue par la joueuse. Détachée de son prefab d'origine pour que
            // le contrôleur puisse la piloter librement.
            var brush = Place("SM_Item_Brush_01", new Vector3(0f, 1.2f, -0.6f), 0f);

            if (brush != null)
            {
                brush.name = "Brosse";
                brush.transform.localScale = Vector3.one * 1.4f;
            }

            var cameraObject = new GameObject("Camera bain");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.42f, 0.73f, 0.87f);
            camera.fieldOfView = 42f;

            // Cadrage sur le chien, pas sur la baignoire : trois quarts, légèrement en
            // plongée, assez près pour que les taches soient atteignables au doigt.
            camera.transform.position = new Vector3(0.75f, 1.55f, -2.15f);
            camera.transform.LookAt(new Vector3(0f, 0.85f, 0.05f));
            cameraObject.AddComponent<AudioListener>();

            // Le chien est posé dans la baignoire, immobile : c'est un moment de soin,
            // pas une poursuite.
            var dogObject = (GameObject)PrefabUtility.InstantiatePrefab(dogPrefab);
            dogObject.name = "Chien au bain";
            dogObject.transform.position = new Vector3(0f, 0.42f, 0.05f);
            dogObject.transform.rotation = Quaternion.Euler(0f, 200f, 0f);

            var view = dogObject.GetComponent<DogView>();

            var waterObject = new GameObject("Eclaboussures");
            waterObject.transform.SetParent(dogObject.transform, false);
            waterObject.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            var water = BuildWater(waterObject);

            var audio = dogObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;

            var controllerObject = new GameObject("Bain");
            var bath = controllerObject.AddComponent<BathController>();
            var so = new SerializedObject(bath);
            so.FindProperty("dog").objectReferenceValue = view;
            so.FindProperty("bathCamera").objectReferenceValue = camera;
            so.FindProperty("dirtSpotPrefab").objectReferenceValue = spotPrefab;
            so.FindProperty("waterBurst").objectReferenceValue = water;
            so.FindProperty("audioSource").objectReferenceValue = audio;
            so.FindProperty("shakeController").objectReferenceValue = shakeController;
            so.FindProperty("brush").objectReferenceValue = brush != null ? brush.transform : null;
            so.ApplyModifiedPropertiesWithoutUndo();

            var starterObject = new GameObject("Démarreur de bain");
            var starter = starterObject.AddComponent<BathSceneStarter>();
            var starterSo = new SerializedObject(starter);
            starterSo.FindProperty("bath").objectReferenceValue = bath;
            starterSo.FindProperty("dog").objectReferenceValue = view;
            starterSo.FindProperty("breeds").objectReferenceValue = database;
            starterSo.ApplyModifiedPropertiesWithoutUndo();

            // Sans EventSystem, aucun bouton ne réagit au doigt : la scène du bain était
            // un cul-de-sac justement parce que ni l'un ni l'autre n'existait ici.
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

            var uiObject = new GameObject("Interface du bain");
            uiObject.transform.SetParent(canvasObject.transform, false);
            var bathUi = uiObject.AddComponent<BathUI>();
            var uiSo = new SerializedObject(bathUi);
            uiSo.FindProperty("bath").objectReferenceValue = bath;
            uiSo.FindProperty("starter").objectReferenceValue = starter;
            uiSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[Bain] Scène enregistrée : {ScenePath}. Appuyer sur Play et frotter le chien.");
        }

        private static ParticleSystem BuildWater(GameObject host)
        {
            var particles = host.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.duration = 1.2f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = 0.7f;
            main.startSpeed = 2.4f;
            main.startSize = 0.045f;
            main.startColor = new Color(0.55f, 0.82f, 0.95f, 0.9f);
            main.gravityModifier = 1.6f;
            main.maxParticles = 300;

            var emission = particles.emission;
            emission.rateOverTime = 0f;

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.32f;

            var renderer = host.GetComponent<ParticleSystemRenderer>();
            renderer.material = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
            renderer.renderMode = ParticleSystemRenderMode.Billboard;

            particles.Stop();
            return particles;
        }

        private static DirtSpot BuildDirtSpotPrefab()
        {
            Directory.CreateDirectory("Assets/_Project/Prefabs");

            var material = AssetDatabase.LoadAssetAtPath<Material>(SpotMaterialPath);

            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                material = new Material(shader) { name = "M_Dirt" };
                AssetDatabase.CreateAsset(material, SpotMaterialPath);
            }

            // Opaque volontairement : la transparence URP se configure par mots-clés et
            // se casse silencieusement. La tache s'efface en rétrécissant.
            material.SetFloat("_Surface", 0f);
            material.SetColor("_BaseColor", new Color(0.36f, 0.26f, 0.15f, 1f));
            material.SetColor("_Color", new Color(0.36f, 0.26f, 0.15f, 1f));
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);

            var shapes = BuildSplatMeshes();

            var go = new GameObject("DirtSpot");
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            filter.sharedMesh = shapes[0];
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var spot = go.AddComponent<DirtSpot>();
            var so = new SerializedObject(spot);
            so.FindProperty("quad").objectReferenceValue = renderer;
            so.FindProperty("meshFilter").objectReferenceValue = filter;

            var variants = so.FindProperty("shapeVariants");
            variants.arraySize = shapes.Length;

            for (var i = 0; i < shapes.Length; i++)
            {
                variants.GetArrayElementAtIndex(i).objectReferenceValue = shapes[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            var saved = PrefabUtility.SaveAsPrefabAsset(go, SpotPrefabPath);
            Object.DestroyImmediate(go);

            return saved.GetComponent<DirtSpot>();
        }

        /// <summary>
        /// Fabrique des taches irrégulières en maillage plat. Un éventail de triangles
        /// autour d'un centre, avec un rayon qui varie d'un sommet à l'autre : ça donne
        /// une silhouette organique à facettes, exactement le vocabulaire Synty, et sans
        /// aucune texture ni transparence à configurer.
        /// </summary>
        private static Mesh[] BuildSplatMeshes()
        {
            const string path = "Assets/_Project/Settings/SplatShapes.asset";
            AssetDatabase.DeleteAsset(path);

            var shapes = new Mesh[5];

            for (var s = 0; s < shapes.Length; s++)
            {
                var random = new System.Random(1234 + s * 91);
                var points = 9 + s % 3;

                var vertices = new Vector3[points + 1];
                var normals = new Vector3[points + 1];
                var uvs = new Vector2[points + 1];

                vertices[0] = Vector3.zero;
                normals[0] = Vector3.back;
                uvs[0] = new Vector2(0.5f, 0.5f);

                for (var i = 0; i < points; i++)
                {
                    var angle = (float)i / points * Mathf.PI * 2f;

                    // Le rayon varie fortement d'un sommet à l'autre : c'est ce qui
                    // empêche la tache de ressembler à un disque régulier.
                    var radius = 0.5f * (0.55f + (float)random.NextDouble() * 0.45f);

                    vertices[i + 1] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
                    normals[i + 1] = Vector3.back;
                    uvs[i + 1] = new Vector2(0.5f + Mathf.Cos(angle) * 0.5f, 0.5f + Mathf.Sin(angle) * 0.5f);
                }

                var triangles = new int[points * 3];

                for (var i = 0; i < points; i++)
                {
                    // Enroulement choisi pour que la face visible soit du côté -Z, la
                    // même convention que le Quad d'Unity.
                    triangles[i * 3] = 0;
                    triangles[i * 3 + 1] = 1 + (i + 1) % points;
                    triangles[i * 3 + 2] = 1 + i;
                }

                var mesh = new Mesh
                {
                    name = $"Splat_{s + 1:00}",
                    vertices = vertices,
                    normals = normals,
                    uv = uvs,
                    triangles = triangles
                };

                mesh.RecalculateBounds();
                shapes[s] = mesh;
            }

            AssetDatabase.CreateAsset(shapes[0], path);

            for (var i = 1; i < shapes.Length; i++)
            {
                AssetDatabase.AddObjectToAsset(shapes[i], path);
            }

            AssetDatabase.SaveAssets();
            return shapes;
        }

        private static AnimatorController BuildShakeController()
        {
            AssetDatabase.DeleteAsset(ShakeControllerPath);

            AnimationClip clip = null;

            foreach (var guid in AssetDatabase.FindAssets("_POLYGON_Dog_Action_Standing_Shake t:Model"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);

                if (Path.GetFileNameWithoutExtension(path) != "_POLYGON_Dog_Action_Standing_Shake")
                {
                    continue;
                }

                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (asset is AnimationClip candidate && !candidate.name.StartsWith("__preview__"))
                    {
                        clip = candidate;
                        break;
                    }
                }
            }

            if (clip == null)
            {
                Debug.LogWarning("[Bain] Animation de secouage introuvable.");
                return null;
            }

            var controller = AnimatorController.CreateAnimatorControllerAtPathWithClip(ShakeControllerPath, clip);
            var state = controller.layers[0].stateMachine.defaultState;
            var loop = state.AddTransition(state);
            loop.hasExitTime = true;
            loop.exitTime = 1f;
            loop.duration = 0.1f;

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void BuildLighting()
        {
            var sunObject = new GameObject("Soleil");
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1f;
            sun.shadows = LightShadows.Soft;
            sunObject.transform.rotation = Quaternion.Euler(40f, 150f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.34f, 0.40f, 0.46f);
            RenderSettings.ambientEquatorColor = new Color(0.28f, 0.29f, 0.27f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.16f, 0.14f);
        }

        private static GameObject Place(string prefabName, Vector3 position, float rotationY)
        {
            foreach (var guid in AssetDatabase.FindAssets($"{prefabName} t:Prefab"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);

                if (Path.GetFileNameWithoutExtension(path) != prefabName ||
                    !path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                instance.transform.position = position;
                instance.transform.rotation = Quaternion.Euler(0f, rotationY, 0f);
                return instance;
            }

            Debug.LogWarning($"[Bain] Prefab introuvable : {prefabName}");
            return null;
        }
    }
}
