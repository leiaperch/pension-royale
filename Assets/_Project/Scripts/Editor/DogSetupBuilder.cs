using System.IO;
using PensionRoyale.Dogs;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Construit la coque de chien et le banc d'essai du ticket J1-04.
    /// Rejouable : le prefab et la scène sont recréés à chaque exécution.
    /// </summary>
    public static class DogSetupBuilder
    {
        private const string PrefabDir = "Assets/_Project/Prefabs";
        private const string ShellPath = PrefabDir + "/Dog.prefab";
        private const string BenchScenePath = "Assets/_Project/Scenes/BancChiens.unity";
        private const string DatabasePath = "Assets/_Project/ScriptableObjects/BreedDatabase.asset";
        private const string ShellSource = "SK_Dog_ALL_01";

        [MenuItem("Pension Royale/Construire la coque de chien")]
        public static GameObject BuildShell()
        {
            Directory.CreateDirectory(PrefabDir);
            AssetDatabase.Refresh();

            var source = FindPrefab(ShellSource);

            if (source == null)
            {
                Debug.LogError($"[DogSetup] Prefab {ShellSource} introuvable.");
                return null;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.name = "Dog";

            var animator = instance.GetComponent<Animator>();

            if (animator == null)
            {
                animator = instance.AddComponent<Animator>();
            }

            animator.applyRootMotion = false;

            // Sans ça le chien est une statue. La coque porte 118 maillages sous un seul
            // squelette et n'en allume qu'un ; l'animator calcule sa visibilité sur des
            // renderers presque tous éteints, décide qu'il est hors champ, et cesse
            // d'écrire les transforms — il évalue dans le vide. Mesuré : la queue parcourt
            // 36° en 0,4 s en AlwaysAnimate, et 0° en CullUpdateTransforms.
            // Le coût est nul à cette échelle, il y a moins de dix chiens à l'écran.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Un seul contrôleur, sept états, aucune transition dessinée : c'est
            // CrossFade qui fond, et les clips bouclent d'eux-mêmes. L'ordre suit
            // DogView.StateOrder, dont dépend la recherche de durée par état.
            var controller = BuildDogController(
                (DogView.StateIdle, "_POLYGON_Dog_Action_Standing_TailWag"),
                (DogView.StateWalk, "_POLYGON_Dog_Locomotion_Walking"),
                (DogView.StateRun, "_POLYGON_Dog_Locomotion_Running"),
                (DogView.StateEat, "_POLYGON_Dog_Action_Standing_Eat"),
                (DogView.StateReaction, "_POLYGON_Dog_Action_Sitting_TailWag"),
                (DogView.StatePlay, "_POLYGON_Dog_Action_Standing_ShakeToy"),
                (DogView.StateShake, "_POLYGON_Dog_Action_Standing_Shake"),

                // Le saut, choisi sur mesure et non sur son nom. « Jump_Running » avait
                // tout du bon candidat — un chien qui franchit en courant — mais la sonde
                // dit l'inverse : sa racine ne monte **jamais** (0,0 cm) et son corps
                // traverse 6,45 m vers l'avant dans sa propre coque avant de revenir d'un
                // bond au bouclage. Le chien ne sautait pas, il glissait à travers l'agrès
                // pendant qu'un code le soulevait de terre.
                //
                // « Jump_Standing » saute pour de bon : racine à +1,30 m, pattes à +1,06 m,
                // et 21 cm de déplacement au sol, c'est-à-dire sur place. Voir JumpClipProbe.
                (DogView.StateJump, "_POLYGON_Dog_Locomotion_Jump_Standing"),

                // Les poses du dressage et leurs transitions. Le pack les avait toutes
                // depuis le début ; le contrôleur n'en exposait aucune, si bien qu'on
                // demandait « assis » à un chien qui restait debout.
                //
                // « Couché » n'a pas de clip propre : ce sont les poses de sommeil qui
                // font un chien allongé, tête levée pour celle-ci — un chien qui obéit
                // n'a pas les yeux fermés.
                (DogView.StateSit, "_POLYGON_Dog_Sitting"),
                (DogView.StateLie, "_POLYGON_Dog_Sleep_HeadUp_Idle"),
                (DogView.StateStand, "_POLYGON_Dog_Locomotion_Standing"),
                (DogView.StateBeg, "_POLYGON_Dog_Action_Sitting_Beg"),

                (DogView.StateToSit, "_POLYGON_Dog_Transition_Stand_ToSit"),
                (DogView.StateToLie, "_POLYGON_Dog_Transition_Sit_ToSleep"),
                (DogView.StateToStand, "_POLYGON_Dog_Transition_Sit_ToStand"),

                // Les petites actions. Le pack en contient une vingtaine et le contrôleur
                // n'en exposait aucune : un chien au repos remuait la queue et rien
                // d'autre, ce qui se lit comme une figurine plutôt que comme un animal.
                (DogView.StateDrink, "_POLYGON_Dog_Action_Standing_Drink"),
                (DogView.StateYawn, "_POLYGON_Dog_Action_Standing_Yawn"),
                (DogView.StateScratch, "_POLYGON_Dog_Action_Sitting_Scratch"),
                (DogView.StateSniff, "_POLYGON_Dog_Action_Standing_Sniff"),
                (DogView.StateBark, "_POLYGON_Dog_Action_Standing_Bark"),
                (DogView.StateDig, "_POLYGON_Dog_Action_Standing_Dig"),
                (DogView.StateSleep, "_POLYGON_Dog_Sleep_Idle"),

                // Le petit saut, pour ce qui se franchit bas : +35 cm de racine contre 130
                // pour l'autre. Sans lui, le chien survolait le cerceau, dont le trou est
                // à 87 cm — l'élévation venant du clip, on ne peut que choisir le bon.
                (DogView.StateHop, "_POLYGON_Dog_Locomotion_Jump_Walking"));

            if (controller != null)
            {
                animator.runtimeAnimatorController = controller;
            }

            var view = instance.GetComponent<DogView>();

            if (view == null)
            {
                view = instance.AddComponent<DogView>();
            }

            // Plus de jauges flottantes au-dessus des chiens : quatre barres jaunes
            // par chien encombrent la scène et se lisent mal de loin. Les besoins sont
            // dans la fiche, où ils ont la place d'être présentés correctement.
            var oldGauges = instance.GetComponent<DogNeedGauges>();

            if (oldGauges != null)
            {
                Object.DestroyImmediate(oldGauges);
            }

            if (instance.GetComponent<PensionRoyale.Interactions.DogAgent>() == null)
            {
                instance.AddComponent<PensionRoyale.Interactions.DogAgent>();
            }

            if (instance.GetComponent<PensionRoyale.Interactions.DogWander>() == null)
            {
                instance.AddComponent<PensionRoyale.Interactions.DogWander>();
            }

            // Le franchissement d'agrès, qui pilote la position sans passer par l'agent :
            // celui-ci évite les obstacles, donc il contournerait la haie qu'on veut lui
            // faire sauter.
            if (instance.GetComponent<PensionRoyale.Interactions.ObstacleCrossing>() == null)
            {
                instance.AddComponent<PensionRoyale.Interactions.ObstacleCrossing>();
            }

            // La variété de repos : sans elle, un chien qui n'a rien à faire rejoue le
            // même remuement de queue indéfiniment.
            if (instance.GetComponent<PensionRoyale.Interactions.DogIdleFlavour>() == null)
            {
                instance.AddComponent<PensionRoyale.Interactions.DogIdleFlavour>();
            }

            // Volume de sélection au doigt. Volontairement plus généreux que le chien :
            // sur téléphone, viser un shiba au pixel près est impossible.
            var collider = instance.GetComponent<CapsuleCollider>();

            if (collider == null)
            {
                collider = instance.AddComponent<CapsuleCollider>();
            }

            collider.direction = 2;
            collider.height = 1.6f;
            collider.radius = 0.45f;
            collider.center = new Vector3(0f, 0.5f, -0.15f);

            var so = new SerializedObject(view);
            so.FindProperty("animator").objectReferenceValue = animator;
            so.ApplyModifiedPropertiesWithoutUndo();

            var saved = PrefabUtility.SaveAsPrefabAsset(instance, ShellPath);
            Object.DestroyImmediate(instance);

            var meshCount = saved.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length;
            Debug.Log($"[DogSetup] Coque enregistrée : {ShellPath} ({meshCount} maillages indexables).");
            return saved;
        }

        [MenuItem("Pension Royale/Construire le banc d'essai chiens")]
        public static void BuildBench()
        {
            // La coque est toujours reconstruite, jamais réutilisée telle quelle :
            // sinon un composant ajouté à BuildShell n'arrive jamais sur un prefab déjà
            // généré, et on cherche longtemps pourquoi rien ne s'affiche.
            var shell = BuildShell();

            if (shell == null)
            {
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Le catalogue est chargé APRÈS la création de la scène, et par chemin.
            // Chargé avant, la référence survit au contrôle de nullité mais est invalidée
            // par NewScene : l'affectation écrit alors un null silencieux, et le banc
            // d'essai démarre sans catalogue sans qu'aucune erreur ne le signale.
            var database = AssetDatabase.LoadAssetAtPath<BreedDatabase>(DatabasePath);

            if (database == null || database.Count == 0)
            {
                Debug.LogError($"[DogSetup] Catalogue introuvable ou vide à {DatabasePath}. " +
                               "Lancer d'abord « Générer les races du jalon 1 ».");
                return;
            }

            var sunObject = new GameObject("Soleil");
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1f;
            sun.shadows = LightShadows.Soft;
            sunObject.transform.rotation = Quaternion.Euler(45f, 140f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.38f, 0.44f);
            RenderSettings.ambientEquatorColor = new Color(0.27f, 0.28f, 0.25f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.16f, 0.13f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Sol";
            floor.transform.localScale = new Vector3(4f, 1f, 4f);
            floor.transform.position = new Vector3(0f, 0f, 4f);

            var cameraObject = new GameObject("Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.42f, 0.73f, 0.87f);
            camera.transform.position = new Vector3(0f, 4.5f, -6.5f);
            camera.transform.rotation = Quaternion.Euler(22f, 0f, 0f);
            cameraObject.AddComponent<AudioListener>();

            var settings = GetOrCreateNeedSettings();

            var serviceObject = new GameObject("Service des besoins");
            var service = serviceObject.AddComponent<NeedService>();
            var serviceSo = new SerializedObject(service);
            serviceSo.FindProperty("settings").objectReferenceValue = settings;
            serviceSo.FindProperty("breeds").objectReferenceValue = database;
            serviceSo.ApplyModifiedPropertiesWithoutUndo();

            var poolObject = new GameObject("Pool de chiens");
            var pool = poolObject.AddComponent<DogPool>();
            var poolSo = new SerializedObject(pool);
            poolSo.FindProperty("shellPrefab").objectReferenceValue = shell.GetComponent<DogView>();
            poolSo.FindProperty("prewarmCount").intValue = 8;
            poolSo.FindProperty("needService").objectReferenceValue = service;
            poolSo.ApplyModifiedPropertiesWithoutUndo();

            var benchObject = new GameObject("Banc d'essai");
            var bench = benchObject.AddComponent<DogBenchSpawner>();
            var benchSo = new SerializedObject(bench);
            benchSo.FindProperty("pool").objectReferenceValue = pool;
            benchSo.FindProperty("breeds").objectReferenceValue = database;
            benchSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, BenchScenePath);

            Debug.Log($"[DogSetup] Banc d'essai enregistré : {BenchScenePath}. " +
                      "Appuyer sur Play et regarder les Stats pour le critère de performance.");
        }

        /// <summary>
        /// Charge les réglages des besoins, ou les crée à leurs valeurs par défaut.
        /// Chargement par chemin, comme le catalogue, et après la création de la scène.
        /// </summary>
        private static NeedSettings GetOrCreateNeedSettings()
        {
            const string path = "Assets/_Project/ScriptableObjects/NeedSettings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<NeedSettings>(path);

            if (settings != null)
            {
                return settings;
            }

            settings = ScriptableObject.CreateInstance<NeedSettings>();
            AssetDatabase.CreateAsset(settings, path);
            AssetDatabase.SaveAssets();
            Debug.Log($"[DogSetup] Réglages des besoins créés : {path}");
            return settings;
        }

        /// <summary>
        /// **Un seul** contrôleur, un état par animation, et aucune transition écrite.
        ///
        /// Il y en avait sept, à un état chacun, et on passait de l'un à l'autre en
        /// remplaçant le contrôleur de l'animator. Ça ne peut pas fondre : un
        /// remplacement pose la nouvelle pose à l'image suivante, d'un coup. D'où « sans
        /// transitions ».
        ///
        /// Et chaque état bouclait par une transition **vers lui-même**, sortie à 1,
        /// fondu de 0,15 s. Sur un clip qui boucle déjà tout seul, ça relance l'état à
        /// chaque tour en le mélangeant avec lui-même : un à-coup par cycle, soit toutes
        /// les 0,47 s au galop. D'où « saccadé ».
        ///
        /// Les deux disparaissent avec un contrôleur unique : les clips bouclent seuls, et
        /// <c>Animator.CrossFade</c> fond d'un état à l'autre sans qu'aucune transition
        /// n'ait besoin d'être dessinée.
        /// </summary>
        private static AnimatorController BuildDogController(
            params (string state, string clipFile)[] animations)
        {
            const string path = "Assets/_Project/Settings/Dog_Animations.controller";
            AssetDatabase.DeleteAsset(path);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine = controller.layers[0].stateMachine;

            foreach (var (stateName, clipFile) in animations)
            {
                var clip = FindClip(clipFile);

                if (clip == null)
                {
                    Debug.LogWarning($"[DogSetup] Animation introuvable : {clipFile}");
                    continue;
                }

                var state = machine.AddState(stateName);
                state.motion = clip;

                // Le repos est l'état par défaut : c'est celui qu'un chien qu'on vient de
                // sortir du pool doit jouer, avant même qu'on lui demande quoi que ce soit.
                if (stateName == DogView.StateIdle)
                {
                    machine.defaultState = state;
                }
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static AnimationClip FindClip(string clipFile)
        {
            // La copie sur place l'emporte quand elle existe. Le clip d'origine fait
            // avancer le corps d'un mètre par cycle de marche avant de le ramener d'un
            // bond au bouclage : c'est le « rechargement » qu'on voyait, et aucun réglage
            // d'import ne l'enlève — la translation est portée par un os du squelette.
            // Voir BakeLocomotion.
            var inPlace = AssetDatabase.LoadAssetAtPath<AnimationClip>(
                BakeLocomotion.CopyPath(clipFile));

            if (inPlace != null)
            {
                return inPlace;
            }

            foreach (var guid in AssetDatabase.FindAssets($"{clipFile} t:Model"))
            {
                var modelPath = AssetDatabase.GUIDToAssetPath(guid);

                if (Path.GetFileNameWithoutExtension(modelPath) != clipFile)
                {
                    continue;
                }

                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(modelPath))
                {
                    if (asset is AnimationClip candidate && !candidate.name.StartsWith("__preview__"))
                    {
                        return candidate;
                    }
                }
            }

            return null;
        }

        private static GameObject FindPrefab(string assetName)
        {
            foreach (var guid in AssetDatabase.FindAssets($"{assetName} t:Prefab"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);

                if (Path.GetFileNameWithoutExtension(path) == assetName &&
                    path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
                {
                    return AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }
            }

            return null;
        }

        private static T FindAsset<T>(string assetName) where T : Object
        {
            foreach (var guid in AssetDatabase.FindAssets($"{assetName} t:{typeof(T).Name}"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);

                if (Path.GetFileNameWithoutExtension(path) == assetName)
                {
                    return AssetDatabase.LoadAssetAtPath<T>(path);
                }
            }

            return null;
        }
    }
}
