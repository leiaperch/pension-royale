using System.IO;
using PensionRoyale.Dogs;
using PensionRoyale.Interactions;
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
    /// Construit la scène d'élevage (GDD §4.6), sur le modèle exact de
    /// <see cref="BathSceneBuilder"/> : une **vraie pièce fermée** de 5 × 5 m, pas un
    /// panneau posé sur un fond gris. Rejouable : tout est recréé.
    ///
    /// La pièce est une nurserie : deux coussins de part et d'autre, où se posent les deux
    /// parents qu'on choisit, et le panier de la portée entre les deux. C'est ce qui
    /// justifie une scène plutôt qu'un écran — on choisit un couple **en regardant les
    /// deux chiens**, à la bonne taille, pas deux noms dans une liste.
    ///
    /// Toutes les poses viennent des mesures relevées sur les prefabs (bornes de rendu, à
    /// l'échelle 1, sans rotation) ; chaque constante porte la mesure d'origine. Les
    /// pivots Synty sont sur un bord ou au centre du volume, jamais au sol : ne rien poser
    /// ici sans avoir relu le chiffre.
    /// </summary>
    public static class BreedingSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Elevage.unity";
        private const string DogPrefabPath = "Assets/_Project/Prefabs/Dog.prefab";
        private const string DatabasePath = "Assets/_Project/ScriptableObjects/BreedDatabase.asset";

        // Mêmes constantes de coquille que la salle de bain : le kit Synty est modulaire
        // par pas de 2,50 m, deux dalles font une pièce de 5 × 5 m.
        private const float HalfRoom = 2.5f;
        private const float Module = 2.5f;
        private const float PanelHalfWidth = 1.25f;

        // Mesuré sur SM_Bld_Base_Wall_Trim_01 : matière de z = 0,111 à 0,152 en local.
        private const float TrimStandoff = 0.111f;

        // 4 cm de plinthe qui rentrent dans la pièce : tout meuble plaqué contre un mur
        // doit être avancé d'autant, sinon il la traverse.
        private const float TrimClearance = 0.05f;

        // --- Les deux coussins ------------------------------------------------------
        // Enveloppe de la plus grande race mesurée en pose de liaison : 0,40 × 1,23 × 2,05.
        // Deux chiens côte à côte tournés vers la caméra occupent donc chacun ~2 m de
        // profondeur et moins d'un mètre de large : à x = ±1,25 ils sont séparés de 2,50 m,
        // et le panier tient entre eux sans que personne ne se marche dessus.
        // 1,55 et non 1,25 : à 1,25 l'emprise des deux chiens, projetée à l'écran, mordait
        // de 38 px sur le panneau des chances qui se tient entre eux (mesuré en jeu). Les
        // écarter de 30 cm rend les 60 px qui manquaient, et un chien de 0,90 de large
        // reste à 50 cm du mur latéral.
        private const float StandX = 1.55f;

        // z = 1,30 et non plus près du fond : un chien mesure 2,05 m de long, il occupe
        // donc z ∈ [0,3 ; 2,3] et laisse 20 cm devant le mur du fond. La pièce ne fait que
        // 5 m de côté, il n'y a pas de marge à gaspiller.
        private const float StandZ = 1.30f;

        [MenuItem("Pension Royale/Construire la scène d'élevage")]
        public static void Run()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Chargements après NewScene, sinon les références sont invalidées en silence.
            var dogPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DogPrefabPath);
            var database = AssetDatabase.LoadAssetAtPath<BreedDatabase>(DatabasePath);

            if (dogPrefab == null || database == null || database.Count == 0)
            {
                Debug.LogError("[Élevage] Coque de chien ou catalogue manquant. " +
                               "Lancer d'abord la génération des races et la coque.");
                return;
            }

            var room = new GameObject("Nurserie").transform;

            BuildShell(room);
            BuildFurniture(room);
            BuildLighting(room);

            var camera = BuildCamera();

            // Les deux places des parents. Elles sont éteintes par le démarreur dès la
            // première image : la coque allume ses 118 maillages tant que Bind n'a pas
            // tourné, et deux chiens couverts d'armures accueilleraient la joueuse.
            var stands = new DogView[2];

            for (var i = 0; i < 2; i++)
            {
                var side = i == 0 ? -1f : 1f;
                var dogObject = (GameObject)PrefabUtility.InstantiatePrefab(dogPrefab);
                dogObject.name = i == 0 ? "Parent gauche" : "Parent droit";
                dogObject.transform.position = new Vector3(side * StandX, 0f, StandZ);

                // Tournés vers la caméra, mais pas de face : 20° vers l'intérieur les fait
                // se regarder l'un l'autre, ce qui se lit comme un couple et non comme deux
                // chiens rangés côte à côte.
                dogObject.transform.rotation = Quaternion.Euler(0f, 180f + side * 20f, 0f);
                stands[i] = dogObject.GetComponent<DogView>();
            }

            var starterObject = new GameObject("Démarreur d'élevage");
            var starter = starterObject.AddComponent<BreedingSceneStarter>();
            var starterSo = new SerializedObject(starter);
            starterSo.FindProperty("breeds").objectReferenceValue = database;

            var standsProperty = starterSo.FindProperty("stands");
            standsProperty.arraySize = stands.Length;

            for (var i = 0; i < stands.Length; i++)
            {
                standsProperty.GetArrayElementAtIndex(i).objectReferenceValue = stands[i];
            }

            starterSo.ApplyModifiedPropertiesWithoutUndo();

            // Sans EventSystem, aucun bouton ne réagit au doigt — et la scène redevient le
            // cul-de-sac que le bain a été.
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

            var uiObject = new GameObject("Station d'élevage");
            uiObject.transform.SetParent(canvasObject.transform, false);
            var ui = uiObject.AddComponent<BreedingUI>();
            var uiSo = new SerializedObject(ui);
            uiSo.FindProperty("starter").objectReferenceValue = starter;
            uiSo.FindProperty("worldCamera").objectReferenceValue = camera;
            uiSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[Élevage] Scène enregistrée : {ScenePath}.");
        }

        // -------------------------------------------------------------- la coquille

        /// <summary>
        /// Ferme la pièce. Les quatre côtés sont pleins : la caméra ne doit jamais attraper
        /// le vide. Le mur sud est celui qui est derrière la caméra, c'est donc lui qui
        /// porte la porte, là où une ouverture ne laisse rien voir de l'extérieur.
        /// </summary>
        private static void BuildShell(Transform room)
        {
            var shell = new GameObject("Coquille").transform;
            shell.SetParent(room, false);

            foreach (var pivot in new[]
            {
                new Vector2(0f, 0f), new Vector2(Module, 0f),
                new Vector2(0f, Module), new Vector2(Module, Module)
            })
            {
                Place("SM_Bld_House_Interior_Floor_01", new Vector3(pivot.x, 0f, pivot.y), 0f, shell);
                Place("SM_Bld_House_Interior_Ceiling_01", new Vector3(pivot.x, 0f, pivot.y), 0f, shell);
            }

            foreach (var x in new[] { -PanelHalfWidth, PanelHalfWidth })
            {
                PlacePanel("SM_Bld_House_InteriorWall_01", new Vector3(x, 0f, HalfRoom), 0f, shell);
                PlaceTrim(new Vector3(x, 0f, HalfRoom), 0f, shell);
                PlaceTrim(new Vector3(x, 0f, -HalfRoom), 180f, shell);
            }

            PlacePanel("SM_Bld_House_InteriorWall_01",
                new Vector3(-PanelHalfWidth, 0f, -HalfRoom), 180f, shell);

            var doorPanel = PlacePanel("SM_Bld_House_InteriorWall_Door_01",
                new Vector3(PanelHalfWidth, 0f, -HalfRoom), 180f, shell);

            if (doorPanel != null)
            {
                // Porte fermée : une porte ouverte rendrait le néant visible.
                Place("SM_Bld_House_Door_01", doorPanel.transform.position,
                    doorPanel.transform.eulerAngles.y, shell);
            }

            foreach (var z in new[] { -PanelHalfWidth, PanelHalfWidth })
            {
                PlacePanel("SM_Bld_House_InteriorWall_01", new Vector3(-HalfRoom, 0f, z), 270f, shell);
                PlacePanel("SM_Bld_House_InteriorWall_01", new Vector3(HalfRoom, 0f, z), 90f, shell);
                PlaceTrim(new Vector3(-HalfRoom, 0f, z), 270f, shell);
                PlaceTrim(new Vector3(HalfRoom, 0f, z), 90f, shell);
            }
        }

        // --------------------------------------------------------------- le mobilier

        /// <summary>
        /// Meuble la nurserie. Ce qui remplit le cadre, ce sont les petits objets posés —
        /// coussins, jouets, gamelles — et non les gros meubles : le pack Town est à
        /// l'échelle d'une maison, et une armoire de 2,11 m écraserait la pièce.
        ///
        /// Toutes les hauteurs viennent des bornes mesurées, rappelées en commentaire à
        /// chaque objet dont le pivot n'est pas au sol.
        /// </summary>
        private static void BuildFurniture(Transform room)
        {
            var props = new GameObject("Mobilier").transform;
            props.SetParent(room, false);

            // La pièce va de -2,50 à +2,50 sur les deux axes. Le premier jet reprenait les
            // z de la pension (0 à 5) : six objets se retrouvaient dans le mur du fond, et
            // les deux chiens le traversaient. Toutes les valeurs ci-dessous sont dans le
            // repère de **cette** pièce, contrôlées par balayage des bornes de rendu.

            // --- L'avant, entre la caméra et les chiens : le panier de la portée. ----
            // Panier mesuré 1,25 × 0,38 × 0,93, pivot au sol et centré : à z = 0,55 il
            // occupe z ∈ [0,09 ; 1,01]. Il est **devant** les deux parents et non derrière :
            // c'est le nid, donc le sujet, et le bas du cadre est la seule place où il ne
            // disparaît pas entre deux chiens de 1,20 m de haut.
            Place("SM_Prop_Basket_01", new Vector3(0f, 0f, 0.55f), 8f, props);

            // Coussin dans le panier : mesuré 0,79 × 0,21 × 0,49 avec un pivot à mi-hauteur
            // (-0,045 à 0,164). Le bord du panier culmine à 0,379 ; posé à 0,16 le coussin
            // s'enfonce dedans au lieu de flotter dessus.
            Place("SM_Prop_Pillow_01", new Vector3(0f, 0.16f, 0.55f), 8f, props);

            // --- Les deux places des parents. ---------------------------------------
            // Un tapis sous chaque chien : c'est ce qui dit « ta place est là » sans aucun
            // texte. Tapis mesuré 2,13 × 1,00, pivot centré, 3 cm d'épaisseur ; tourné à
            // 90° sa longueur court en profondeur, comme le chien.
            Place("SM_Prop_FloorMat_01", new Vector3(-StandX, 0.01f, StandZ), 90f, props);
            Place("SM_Prop_FloorMat_01", new Vector3(StandX, 0.01f, StandZ), 90f, props);

            // Une gamelle au pied de chaque place. Mesurées 0,46 et 0,57 de large, pivot au
            // sol. Repoussées à 2,20 avec les tapis, qui s'arrêtent maintenant à 2,05.
            Place("SM_Prop_PetBowl_01", new Vector3(-2.20f, 0f, 0.75f), 15f, props);
            Place("SM_Prop_PetBowl_02", new Vector3(2.20f, 0f, 0.75f), -15f, props);

            // --- Mur du fond : le rangement de la nurserie. --------------------------
            // Étagère combinée : 1,15 × 1,85 × 0,46, pivot au sol et centré en profondeur,
            // donc demi-profondeur 0,231. Tournée à 180° pour ouvrir vers la pièce.
            var backZ = HalfRoom - 0.231f - TrimClearance;
            Place("SM_Prop_Shelf_01_Combined", new Vector3(-1.70f, 0f, backZ), 180f, props);

            // Le dessus de l'étagère est mesuré à 1,845 : c'est là que se posent les piles.
            Place("SM_Prop_Laundry_Pile_01", new Vector3(-1.70f, 1.845f, backZ), 12f, props);

            // Commode : 0,65 × 0,82 × 0,85, pivot centré en profondeur (±0,426) et **sous
            // le sol de 6,5 cm** (min y = -0,065) : posée à y = 0 elle s'enfonce, d'où le
            // relèvement.
            Place("SM_Prop_Drawers_01",
                new Vector3(1.80f, 0.065f, HalfRoom - 0.426f - TrimClearance), 180f, props);
            Place("SM_Prop_Book_Group_03", new Vector3(1.80f, 0.757f, 2.02f), -15f, props);

            // Horloge : pivot au centre (±0,239) et 5 cm d'épaisseur à partir du pivot,
            // donc posée pile sur la face du mur. À 2,15 elle occupe 1,91 à 2,39, soit
            // entre l'étagère et la commode et sous la coupe du cadre.
            Place("SM_Prop_Clock_01", new Vector3(0.60f, 2.15f, HalfRoom), 180f, props);

            // --- Mur de gauche. -----------------------------------------------------
            // Étagère murale : pivot **sur le dessus du plateau** (matière de -0,351 à 0)
            // et matière vers +Z local. Tournée à 90° elle rentre depuis le mur de gauche,
            // et sa largeur de 1,60 court alors en profondeur : z ∈ [0,50 ; 2,10].
            const float wallShelfY = 1.62f;
            Place("SM_Gen_Prop_Shelf_01", new Vector3(-HalfRoom, wallShelfY, 1.30f), 90f, props);
            Place("SM_Prop_Book_Group_03", new Vector3(-2.28f, wallShelfY, 1.05f), 12f, props);
            Place("SM_Prop_Flowers_01", new Vector3(-2.26f, wallShelfY, 1.60f), -20f, props);

            // Chauffage d'appoint : sa matière part de z = 0 à 0,39 **d'un seul côté** du
            // pivot ; tourné à 90° elle rentre dans la pièce depuis le mur de gauche.
            Place("SM_Prop_Heater_01",
                new Vector3(-HalfRoom + TrimClearance, 0f, -0.40f), 90f, props);

            // --- Mur de droite. -----------------------------------------------------
            // Lampadaire : 1,69 m de haut, pivot au sol, demi-emprise 0,21.
            Place("SM_Prop_LampStanding_01",
                new Vector3(HalfRoom - 0.21f - TrimClearance, 0f, 1.95f), 0f, props);

            // Plantes des deux angles avant, là où le vide se remarque le plus. Deux
            // gabarits différents : la symétrie parfaite se voit autant que le vide.
            Place("SM_Prop_PotPlant_02", new Vector3(2.15f, 0f, 0.30f), 0f, props);
            Place("SM_Prop_PotPlant_04", new Vector3(-2.20f, 0f, 0.25f), 0f, props);

            // Les jouets, qui donnent la vie. Le bas du cadre tombe sur le sol à z = 0,30 :
            // rien de posé au sol ne descend en deçà, il serait hors champ. Balle mesurée
            // 0,10 de diamètre avec un pivot au centre, d'où le rayon en y.
            // Ils tiennent dans le couloir central, entre les deux tapis qui commencent à
            // |x| = 1,05 : posés plus au large ils passeraient sous un chien.
            Place("SM_Prop_Ball_01", new Vector3(-0.80f, 0.05f, 0.45f), 0f, props);
            Place("SM_Prop_Toy_RubberBone_01", new Vector3(0.80f, 0.026f, 0.38f), 35f, props);
            Place("SM_Prop_Cushion_01", new Vector3(0f, 0.045f, 1.95f), 20f, props);

            // Plafonnier : pivot en haut de la suspension (matière de -0,678 à -0,10), il
            // se pose donc au plafond et pend jusqu'à 2,22.
            Place("SM_Prop_CeilingLight_01", new Vector3(0f, 2.9f, 0.90f), 0f, props);

            // Applique : matière vers +Z local à partir du pivot, une rotation de 180°
            // l'envoie vers l'intérieur depuis le mur du fond.
            Place("SM_Prop_WallLight_01", new Vector3(-0.60f, 2.30f, HalfRoom), 180f, props);
        }

        // ---------------------------------------------------------- lumière et caméra

        /// <summary>
        /// Éclaire une pièce **fermée** : un directionnel avec ombres n'éclairerait rien,
        /// le plafond bloque tout. La lumière vient donc des luminaires, plus un appoint
        /// sans ombres qui décolle les chiens du mur du fond.
        /// </summary>
        private static void BuildLighting(Transform room)
        {
            var lights = new GameObject("Lumières").transform;
            lights.SetParent(room, false);

            // L'ampoule dans le plafonnier : 2,30 est juste sous l'abat-jour, qui descend
            // à 2,22.
            MakePoint(lights, "Plafonnier", new Vector3(0f, 2.30f, 0.90f),
                new Color(1f, 0.94f, 0.84f), 2.4f, 9f, true);

            // L'applique, tirée de 25 cm du mur pour ne pas s'éclairer elle-même.
            MakePoint(lights, "Applique", new Vector3(-0.60f, 2.28f, HalfRoom - 0.25f),
                new Color(1f, 0.90f, 0.76f), 1.2f, 4.5f, false);

            // Une lumière rapprochée sur les deux places : sans elle, les chiens sont au
            // fond de la pièce et restent dans leur propre ombre.
            MakePoint(lights, "Lumière des places", new Vector3(0f, 1.70f, 1.30f),
                new Color(1f, 0.95f, 0.88f), 1.6f, 5f, false);

            var fillObject = new GameObject("Appoint");
            fillObject.transform.SetParent(lights, false);
            var fill = fillObject.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.88f, 0.92f, 1f);
            fill.intensity = 0.3f;
            fill.shadows = LightShadows.None;
            fillObject.transform.rotation = Quaternion.Euler(30f, -27f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.44f, 0.46f, 0.50f);
            RenderSettings.ambientEquatorColor = new Color(0.41f, 0.38f, 0.35f);
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.23f, 0.20f);
            RenderSettings.fog = false;
        }

        private static void MakePoint(Transform parent, string name, Vector3 position,
            Color color, float intensity, float range, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        /// <summary>
        /// Cadrage : les deux coussins ensemble, à hauteur d'homme, légèrement plongeant.
        ///
        /// La caméra est **au milieu** et non en trois-quarts comme au bain : ici les deux
        /// chiens comptent autant l'un que l'autre, et un angle les mettrait l'un devant
        /// l'autre. Depuis (0 ; 1,80 ; -1,90) visant (0 ; 0,75 ; 1,60), à 45° de champ
        /// vertical en 16/9 :
        ///  - tangage -16,7°, demi-champ vertical 22,5° : le haut du cadre coupe le mur du
        ///    fond à 2,25 m, sous les 2,90 du plafond, donc aucun vide n'entre dans l'image,
        ///    et le bas tombe sur le sol à z = 0,30 — rien de posé ne descend en deçà ;
        ///  - demi-champ horizontal 36,4° : à la distance des places (3,20 m) le cadre fait
        ///    4,7 m de large pour une pièce de 5 m, les murs latéraux ferment les deux bords ;
        ///  - les chiens sont à 3,20 m, où le cadre fait 2,65 m de haut : un chien de
        ///    1,23 m en occupe presque la moitié, un peu plus que le tiers de la référence,
        ///    ce qui est voulu — c'est sur eux qu'on décide.
        /// </summary>
        private static Camera BuildCamera()
        {
            var cameraObject = new GameObject("Camera élevage");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();

            // La pièce est fermée : cette couleur ne devrait jamais se voir. Elle reste
            // sombre et neutre, une fuite de géométrie sur un ciel bleu se verrait, sur un
            // gris chaud non.
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.11f, 0.10f);
            camera.fieldOfView = 45f;

            camera.transform.position = new Vector3(0f, 1.80f, -1.90f);
            camera.transform.LookAt(new Vector3(0f, 0.75f, 1.60f));
            cameraObject.AddComponent<AudioListener>();
            return camera;
        }

        // ------------------------------------------------------------ aides de pose

        /// <summary>
        /// Pose un panneau du kit modulaire par le centre de sa face intérieure. Le pivot
        /// Synty est sur le bord droit (matière de x = -2,50 à 0 en local) : poser un mur
        /// depuis son centre le décale d'un demi-panneau.
        /// </summary>
        private static GameObject PlacePanel(string prefabName, Vector3 face, float rotationY,
            Transform parent)
        {
            var rotation = Quaternion.Euler(0f, rotationY, 0f);
            return Place(prefabName, face + rotation * new Vector3(PanelHalfWidth, 0f, 0f),
                rotationY, parent);
        }

        /// <summary>
        /// Pose une plinthe au pied d'un mur, côté intérieur. Deux pivots à corriger : le
        /// demi-module comme les panneaux, et le recul de <see cref="TrimStandoff"/>, la
        /// plinthe étant dessinée pour un mur du kit « Base » centré sur son pivot.
        /// </summary>
        private static void PlaceTrim(Vector3 face, float wallRotationY, Transform parent)
        {
            var trimRotationY = wallRotationY + 180f;
            var rotation = Quaternion.Euler(0f, trimRotationY, 0f);
            var inward = rotation * Vector3.forward;

            Place("SM_Bld_Base_Wall_Trim_01",
                face - inward * TrimStandoff + rotation * new Vector3(PanelHalfWidth, 0f, 0f),
                trimRotationY, parent);
        }

        private static GameObject Place(string prefabName, Vector3 position, float rotationY,
            Transform parent)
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

                if (parent != null)
                {
                    instance.transform.SetParent(parent, false);
                }

                instance.transform.position = position;
                instance.transform.rotation = Quaternion.Euler(0f, rotationY, 0f);
                return instance;
            }

            Debug.LogWarning($"[Élevage] Prefab introuvable : {prefabName}");
            return null;
        }
    }
}
