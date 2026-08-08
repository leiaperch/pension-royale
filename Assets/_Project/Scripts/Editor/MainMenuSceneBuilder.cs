using System.Linq;
using PensionRoyale.Menu;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Construit la scène d'écran titre. Rejouable : la scène est recréée de zéro.
    ///
    /// La composition est écrite à la main, pas dispersée au hasard : la maison au fond,
    /// une barrière blanche qui ferme le jardin (c'est une pension, les chiens ne doivent
    /// pas sortir), le panneau à gauche, et trois chiens placés en triangle pour que la
    /// caméra en trouve toujours un dans le cadre pendant son orbite.
    /// </summary>
    public static class MainMenuSceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainMenu.unity";

        [MenuItem("Pension Royale/Construire l'écran titre")]
        public static void Run()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildLighting();
            BuildPostProcessing();
            var pivot = new GameObject("Pivot").transform;
            pivot.position = new Vector3(0f, 0.5f, 4f);

            BuildGround();
            BuildPension();
            BuildYard();
            BuildDogs();
            BuildSky();
            BuildCamera(pivot);
            BuildUi();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);

            var scenes = EditorBuildSettings.scenes.ToList();

            if (scenes.All(s => s.path != ScenePath))
            {
                scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }

            Debug.Log("[MainMenu] Scène construite et enregistrée.");
        }

        /// <summary>
        /// Aligne la vue de scène sur la caméra du menu, pour juger le cadrage réel
        /// sans passer en mode Play.
        /// </summary>
        [MenuItem("Pension Royale/Voir par la caméra du menu")]
        public static void AlignSceneView()
        {
            var camera = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>();
            var view = UnityEditor.SceneView.lastActiveSceneView;

            if (camera == null || view == null)
            {
                Debug.LogWarning("[MainMenu] Caméra ou vue de scène introuvable.");
                return;
            }

            // On reproduit la caméra elle-même, sans dépendre d'un objet « Pivot » qui
            // n'existe pas dans toutes les scènes : le point visé est simplement devant
            // la caméra, et la taille de vue découle du champ de vision.
            const float focusDistance = 4f;
            var target = camera.transform.position + camera.transform.forward * focusDistance;
            var halfHeight = focusDistance * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);

            view.in2DMode = false;
            view.cameraSettings.fieldOfView = camera.fieldOfView;
            view.LookAt(target, camera.transform.rotation, halfHeight);
            view.Repaint();
        }

        // ------------------------------------------------------------------ décor

        private static void BuildGround()
        {
            var ground = Place("SM_Generic_Ground_Flat_01", new Vector3(0f, 0f, 0f), 0f, 4f);

            if (ground == null)
            {
                // Filet de sécurité si le nom du prefab change côté Synty.
                var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
                plane.name = "Sol";
                plane.transform.localScale = new Vector3(8f, 1f, 8f);
            }
        }

        // Mesuré, pas supposé : la maison fait 13,87 × 13,87 et sa façade tombe à
        // z = -0,56. Tout le jardin se déploie donc devant, de z = 0 à z = 14.
        private const float HouseFrontZ = -0.5f;
        private const float YardFrontZ = 14f;
        private const float YardHalfWidth = 11f;

        private static void BuildPension()
        {
            Place("SM_Bld_House_Preset_03", new Vector3(0f, 0f, -7.5f), 180f);
            Place("SM_Env_Driveway_PathBoth_01", new Vector3(0f, 0.02f, 5f), 0f);
            Place("SM_Bld_Shop_Sign_01", new Vector3(-6.5f, 0f, 12.5f), 205f);
        }

        private static void BuildYard()
        {
            // Barrière blanche : le jardin est clos, c'est ce qui fait lire « pension ».
            // Le portail est laissé au centre, dans l'axe de l'allée.
            for (var x = -10f; x <= 10f; x += 2f)
            {
                if (Mathf.Abs(x) < 1.5f)
                {
                    continue;
                }

                Place("SM_Env_Fence_White_Straight_01", new Vector3(x, 0f, YardFrontZ), 0f);
            }

            Place("SM_Env_Fence_White_Gate_01", new Vector3(0f, 0f, YardFrontZ), 0f);

            for (var z = HouseFrontZ; z <= YardFrontZ - 1f; z += 2f)
            {
                Place("SM_Env_Fence_White_Straight_01", new Vector3(-YardHalfWidth, 0f, z), 90f);
                Place("SM_Env_Fence_White_Straight_01", new Vector3(YardHalfWidth, 0f, z), 90f);
            }

            // Arbres derrière et sur les côtés de la maison, pour donner de la profondeur
            // sans masquer la façade.
            Place("SM_Env_Tree_01", new Vector3(-11.5f, 0f, -9f), 20f, 1.15f);
            Place("SM_Env_Tree_03", new Vector3(11.5f, 0f, -10f), 140f, 1.05f);
            Place("SM_Env_Tree_02", new Vector3(9.5f, 0f, 9f), 70f, 0.9f);

            Place("SM_Env_Hedge_01", new Vector3(-4.5f, 0f, 0.6f), 0f);
            Place("SM_Env_Hedge_01", new Vector3(4.5f, 0f, 0.6f), 0f);
            Place("SM_Env_FlowerPatch_01", new Vector3(-6.5f, 0f, 3f), 0f);
            Place("SM_Env_FlowerPatch_02", new Vector3(6.5f, 0f, 2.2f), 35f);
            Place("SM_Env_Bush_02", new Vector3(-9f, 0f, 11f), 0f);
            Place("SM_Env_Bush_03", new Vector3(8.5f, 0f, 12.5f), 0f);

            Place("SM_Prop_ParkBench_01", new Vector3(-8f, 0f, 6f), 75f);
            Place("SM_Prop_Streetlamp_01", new Vector3(9.8f, 0f, 13.5f), 0f);
        }

        private static void BuildDogs()
        {
            // Trois postures différentes : assis qui remue la queue, debout qui renifle,
            // couché qui dort. Un menu où les trois chiens font la même chose au même
            // moment se voit tout de suite.
            // Ramenés vers la caméra, et c'est tout l'enjeu du menu.
            //
            // Mesuré au cadrage réel du téléphone : à 14 et 17 m, ils faisaient 84 à 108
            // pixels de haut sur 1080, soit un dixième de l'écran. Ils étaient bien dans le
            // champ — la sonde le disait — mais un chien haut d'un dixième d'écran ne se
            // voit pas davantage qu'un chien absent, et le GDD en fait le sujet du menu,
            // pas l'architecture.
            SpawnDog("SK_Dog_GoldenRetrieve_01", new Vector3(-1.2f, 0f, 9.6f), 150f,
                BuildLoopingController("_POLYGON_Dog_Action_Sitting_TailWag", "Golden", 0f));

            SpawnDog("SK_Dog_Husky_01", new Vector3(2.4f, 0f, 11f), 170f,
                BuildLoopingController("_POLYGON_Dog_Action_Standing_Sniff", "Husky", 0.35f));

            SpawnDog("SK_Dog_Shiba_01", new Vector3(-3.6f, 0f, 12.2f), 30f,
                BuildLoopingController("_POLYGON_Dog_Sleep_Idle", "Shiba", 0.7f));
        }

        /// <summary>
        /// Contrôleur à un seul état, bouclé par une transition de l'état vers lui-même.
        /// Passer par la transition plutôt que par le drapeau de boucle de la clip permet
        /// de faire tourner n'importe quelle animation du pack, y compris celles que
        /// Synty n'a pas marquées comme bouclables.
        /// </summary>
        private static AnimatorController BuildLoopingController(string clipFile, string label, float cycleOffset)
        {
            var clip = FindClip(clipFile);

            if (clip == null)
            {
                Debug.LogWarning($"[MainMenu] Animation introuvable : {clipFile}");
                return null;
            }

            var path = $"Assets/_Project/Settings/Menu_{label}.controller";
            AssetDatabase.DeleteAsset(path);

            var controller = AnimatorController.CreateAnimatorControllerAtPathWithClip(path, clip);
            var state = controller.layers[0].stateMachine.defaultState;

            // Décalage de phase pour que les trois chiens ne soient pas synchrones.
            state.cycleOffset = cycleOffset;

            // Aucune transition vers soi-même : les clips bouclent déjà d'eux-mêmes, et
            // en ajouter une relance l'état à chaque tour en le mélangeant avec lui-même.
            // C'est un à-coup par cycle — toutes les 0,70 s sur le golden — et c'est
            // exactement ce qui se voyait sur les chiens du menu.

            EditorUtility.SetDirty(controller);
            return controller;
        }

        /// <summary>
        /// Les clips du pack sont des sous-assets de FBX. Il faut écarter la clip
        /// « __preview__ » que Unity génère pour l'aperçu de l'inspecteur.
        /// </summary>
        private static AnimationClip FindClip(string fbxName)
        {
            foreach (var guid in AssetDatabase.FindAssets($"{fbxName} t:Model"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);

                if (System.IO.Path.GetFileNameWithoutExtension(path) != fbxName)
                {
                    continue;
                }

                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    {
                        return clip;
                    }
                }
            }

            return null;
        }

        private static void SpawnDog(string prefabName, Vector3 position, float rotationY, AnimatorController controller)
        {
            // Les clips Synty portent du root motion : dès qu'un contrôleur est assigné,
            // l'éditeur écrit la position de la racine et le chien décolle du sol.
            // On garde donc la position sur un ancrage parent, que l'animation ne touche pas.
            var anchor = new GameObject($"Ancrage {prefabName}");
            anchor.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotationY, 0f));

            var dog = Place(prefabName, Vector3.zero, 0f, 1f, anchor.transform);

            if (dog == null)
            {
                return;
            }

            dog.transform.localPosition = Vector3.zero;
            dog.transform.localRotation = Quaternion.identity;

            var animator = dog.GetComponentInChildren<Animator>();

            if (animator == null)
            {
                animator = dog.AddComponent<Animator>();
            }

            if (controller != null)
            {
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
            }
            else
            {
                Debug.LogWarning("[MainMenu] Contrôleur Animation_Dog introuvable, les chiens resteront figés.");
            }
        }

        private static void BuildSky()
        {
            var clouds = new GameObject("Nuages").transform;

            Place("SM_Generic_Cloud_01", new Vector3(-14f, 13f, -16f), 0f, 2.2f, clouds);
            Place("SM_Generic_Cloud_03", new Vector3(12f, 16f, -20f), 40f, 2.6f, clouds);
            Place("SM_Generic_Cloud_02", new Vector3(2f, 18f, 22f), 200f, 2f, clouds);
            Place("SM_Generic_Cloud_05", new Vector3(-18f, 15f, 14f), 120f, 1.8f, clouds);
        }

        // ------------------------------------------------------- lumière et caméra

        private static void BuildLighting()
        {
            var sunObject = new GameObject("Soleil");
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.intensity = 1f;
            sun.shadows = LightShadows.Soft;
            sunObject.transform.rotation = Quaternion.Euler(42f, 138f, 0f);

            // Valeurs volontairement basses. En espace linéaire, un soleil à 1,35 plus un
            // ambiant clair écrase les couleurs vers le blanc : le vert des arbres Synty
            // vire au beige et la scène perd toute sa saturation.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.30f, 0.37f, 0.44f);
            RenderSettings.ambientEquatorColor = new Color(0.26f, 0.27f, 0.24f);
            RenderSettings.ambientGroundColor = new Color(0.17f, 0.15f, 0.12f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.62f, 0.78f, 0.88f);
            RenderSettings.fogStartDistance = 55f;
            RenderSettings.fogEndDistance = 150f;
        }

        /// <summary>
        /// Volume global avec un tone mapping neutre. Sans lui, tout ce qui dépasse 1
        /// est tranché net au blanc au lieu de rouler doucement, et les aplats saturés
        /// de Synty en font vite les frais.
        /// </summary>
        private static void BuildPostProcessing()
        {
            const string profilePath = "Assets/_Project/Settings/MenuVolumeProfile.asset";

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);

            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }

            if (!profile.TryGet<Tonemapping>(out var tonemapping))
            {
                tonemapping = profile.Add<Tonemapping>(true);
            }

            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = TonemappingMode.Neutral;

            if (!profile.TryGet<ColorAdjustments>(out var adjustments))
            {
                adjustments = profile.Add<ColorAdjustments>(true);
            }

            adjustments.saturation.overrideState = true;
            adjustments.saturation.value = 10f;
            adjustments.contrast.overrideState = true;
            adjustments.contrast.value = 6f;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var volumeObject = new GameObject("Volume global");
            var volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.sharedProfile = profile;
        }

        private static void BuildCamera(Transform pivot)
        {
            var cameraObject = new GameObject("Camera menu");
            cameraObject.tag = "MainCamera";

            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.42f, 0.73f, 0.87f);
            camera.fieldOfView = 42f;
            // Le décor du menu s'étend à 75 m de la caméra. Voir PensionSceneBuilder.
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 100f;

            cameraObject.AddComponent<AudioListener>();
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            var drift = cameraObject.AddComponent<MenuCameraDrift>();
            var so = new SerializedObject(drift);
            so.FindProperty("pivot").objectReferenceValue = pivot;
            so.ApplyModifiedPropertiesWithoutUndo();

            // MenuCameraDrift ne place la caméra qu'à l'exécution. Sans ça, la scène
            // s'ouvre avec la caméra à l'origine et le cadrage est impossible à juger
            // dans l'éditeur.
            // Cadrage vu en capture, et non estimé.
            //
            // À 8,5 m la caméra était collée au mur : la maison mangeait toute la moitié
            // haute du cadre, débordait des deux côtés, et la moitié basse n'était qu'une
            // étendue d'herbe vide. Aucun chien à l'écran, alors qu'ils sont le sujet.
            //
            // À 15 m et de biais, on voit la pension entière, son jardin, et ce qui vit
            // devant. L'angle décale la maison vers la droite pour laisser la colonne de
            // gauche aux boutons, qui s'y tiennent déjà.
            // Doit rester cohérent avec les valeurs par défaut de MenuCameraDrift.
            const float startAngle = -26f;
            const float radius = 15f;
            const float height = 5.2f;
            const float lookAtHeight = 1.2f;

            var radians = startAngle * Mathf.Deg2Rad;
            cameraObject.transform.position = pivot.position + new Vector3(
                Mathf.Sin(radians) * radius,
                height,
                Mathf.Cos(radians) * radius);
            cameraObject.transform.LookAt(pivot.position + Vector3.up * lookAtHeight);
        }

        // -------------------------------------------------------------------- UI

        private static void BuildUi()
        {
            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();

                // InputSystemUIInputModule et surtout pas StandaloneInputModule :
                // le projet est en New Input System seul (GDD §7.3), et l'ancien module
                // lit UnityEngine.Input, ce qui lève une InvalidOperationException
                // dès la première frame.
                es.AddComponent<InputSystemUIInputModule>();
            }

            var canvasObject = new GameObject("Canvas menu");
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObject.AddComponent<GraphicRaycaster>();

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            // Toute l'interface est calée à gauche : la moitié droite du cadre reste
            // libre pour les chiens, qui sont le sujet du menu.
            const float column = -520f;

            MakeLabel(canvasObject.transform, "Pension", new Vector2(column, 300f), 64, font,
                new Color(0.18f, 0.71f, 0.77f));
            MakeLabel(canvasObject.transform, "ROYALE", new Vector2(column, 208f), 110, font,
                new Color(1f, 0.79f, 0.24f));

            var resume = MakeButton(canvasObject.transform, "Reprendre", new Vector2(column, 40f),
                rounded, font, new Color(1f, 0.79f, 0.24f), new Color(0.18f, 0.13f, 0.05f));
            var fresh = MakeButton(canvasObject.transform, "Nouvelle pension", new Vector2(column, -60f),
                rounded, font, new Color(0.18f, 0.71f, 0.77f), Color.white);
            var dex = MakeButton(canvasObject.transform, "Le Dex des races", new Vector2(column, -160f),
                rounded, font, new Color(0.18f, 0.71f, 0.77f), Color.white);

            // Le Dex n'existe pas (ticket J3-08). Éteint plutôt que menteur : il annonce
            // ce qui vient sans faire croire qu'on peut l'ouvrir.
            dex.button.interactable = false;
            dex.label.color = new Color(1f, 1f, 1f, 0.45f);

            var actions = canvasObject.AddComponent<MainMenuActions>();
            var so = new SerializedObject(actions);
            so.FindProperty("newGame").objectReferenceValue = fresh.button;
            so.FindProperty("newGameLabel").objectReferenceValue = fresh.label;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Les écouteurs sont **persistants** : posés à la construction, ils survivent à
            // l'enregistrement de la scène. Un onClick branché en code à l'exécution
            // supposerait un composant qui retrouve les boutons par leur nom, ce qui casse
            // au premier renommage.
            UnityEventTools.AddPersistentListener(resume.button.onClick, actions.Resume);
            UnityEventTools.AddPersistentListener(fresh.button.onClick, actions.NewGame);

            // Toucher « Reprendre » annule une demande d'effacement en attente.
            UnityEventTools.AddPersistentListener(resume.button.onClick, actions.CancelConfirmation);
        }

        private static void MakeLabel(Transform parent, string content, Vector2 position, int size, Font font, Color color)
        {
            var go = new GameObject($"Titre {content}");
            go.transform.SetParent(parent, false);

            var text = go.AddComponent<Text>();
            text.text = content;
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = Color.white;
            outline.effectDistance = new Vector2(4f, -4f);

            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(760f, size + 30f);
            rect.anchoredPosition = position;
        }

        /// <summary>
        /// Un bouton du menu. Rend le <see cref="Button"/> et son libellé : sans eux,
        /// l'appelant ne peut rien y brancher, et c'est exactement ce qui s'est passé —
        /// trois boutons montés avec soin et jamais reliés à quoi que ce soit.
        /// </summary>
        private static (Button button, Text label) MakeButton(Transform parent, string label,
            Vector2 position, Sprite sprite, Font font, Color fill, Color textColor)
        {
            var go = new GameObject($"Bouton {label}");
            go.transform.SetParent(parent, false);

            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = fill;

            var button = go.AddComponent<Button>();
            button.targetGraphic = image;

            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(520f, 84f);
            rect.anchoredPosition = position;

            var textObject = new GameObject("Libellé");
            textObject.transform.SetParent(go.transform, false);

            var text = textObject.AddComponent<Text>();
            text.text = label;
            text.font = font;
            text.fontSize = 34;
            text.fontStyle = FontStyle.Bold;
            text.color = textColor;
            text.alignment = TextAnchor.MiddleCenter;

            var textRect = textObject.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            return (button, text);
        }

        // ---------------------------------------------------------------- helpers

        private static GameObject Place(string prefabName, Vector3 position, float rotationY,
            float scale = 1f, Transform parent = null)
        {
            var prefab = Find<GameObject>(prefabName);

            if (prefab == null)
            {
                Debug.LogWarning($"[MainMenu] Prefab introuvable : {prefabName}");
                return null;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetParent(parent, false);
            instance.transform.position = position;
            instance.transform.rotation = Quaternion.Euler(0f, rotationY, 0f);
            instance.transform.localScale = Vector3.one * scale;
            return instance;
        }

        /// <summary>
        /// Recherche un asset par son nom exact.
        ///
        /// Piège : « t:GameObject » remonte aussi bien les .prefab que les .fbx, et Synty
        /// nomme les deux à l'identique. Instancier le FBX donne un objet dont les
        /// matériaux ne sont pas extraits, donc tout gris. On force donc le .prefab.
        /// </summary>
        private static T Find<T>(string assetName) where T : Object
        {
            var wantsPrefab = typeof(T) == typeof(GameObject);
            var filter = wantsPrefab ? "t:Prefab" : $"t:{typeof(T).Name}";

            foreach (var guid in AssetDatabase.FindAssets($"{assetName} {filter}"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);

                if (System.IO.Path.GetFileNameWithoutExtension(path) != assetName)
                {
                    continue;
                }

                if (wantsPrefab && !path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                return AssetDatabase.LoadAssetAtPath<T>(path);
            }

            return null;
        }
    }
}
