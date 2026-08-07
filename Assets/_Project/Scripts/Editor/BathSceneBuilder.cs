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
    ///
    /// La scène est une **vraie salle de bain fermée** de 5 × 5 m, pas une baignoire posée
    /// sur un plan gris : sol, quatre murs, plafond, plinthes, et un chien assis *dans* la
    /// baignoire. Toutes les positions viennent de mesures faites sur les prefabs, jamais
    /// d'une estimation ; les constantes ci-dessous portent la mesure d'origine.
    /// </summary>
    public static class BathSceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Bain.unity";
        private const string SpotPrefabPath = "Assets/_Project/Prefabs/DirtSpot.prefab";
        private const string SpotMaterialPath = "Assets/_Project/Settings/M_Dirt.mat";
        private const string ShakeControllerPath = "Assets/_Project/Settings/Dog_Shake.controller";
        private const string DogPrefabPath = "Assets/_Project/Prefabs/Dog.prefab";
        private const string DatabasePath = "Assets/_Project/ScriptableObjects/BreedDatabase.asset";

        // --- Géométrie de la pièce -------------------------------------------------
        // Le kit Synty est modulaire par pas de 2,50 m : 2 × 2 dalles font une pièce de
        // 5 × 5 m de côté intérieur, soit x et z dans [-2,50 ; 2,50].
        private const float HalfRoom = 2.5f;
        private const float Module = 2.5f;

        // Mesuré sur SM_Bld_House_InteriorWall_01 : le panneau occupe localement
        // x ∈ [-2,50 ; 0] et z ∈ [0 ; 0,20]. Son pivot est donc sur le bord droit *et* sur
        // la face intérieure, et l'épaisseur part vers +Z local. Les deux décalages qui
        // suivent découlent de là.
        private const float PanelHalfWidth = 1.25f;

        // Mesuré sur SM_Bld_Base_Wall_Trim_01 : matière de z = 0,111 à z = 0,152 en local.
        // La plinthe est prévue pour se poser sur la face d'un mur du kit « Base », qui est
        // centré sur son pivot (±0,113). D'où ce recul de 0,111 quand on la colle sur un mur
        // du kit « House », dont la face est *sur* le pivot.
        private const float TrimStandoff = 0.111f;

        // 4 cm de plinthe qui rentrent dans la pièce : tout meuble plaqué contre un mur doit
        // être avancé d'autant, sinon il la traverse.
        private const float TrimClearance = 0.05f;

        // --- Géométrie de la baignoire ---------------------------------------------
        // Mesuré par balayage des sommets de SM_Prop_Bath_01 (paliers tournés vers le haut) :
        //   fond du bassin      y = 0,120, emprise x ∈ [-0,95 ; 0,95], z ∈ [-0,27 ; 0,38]
        //   surface de l'eau    y = 0,563 (maillage SM_Prop_Bath_01_Water,
        //                       x ∈ [-1,137 ; 1,137], z ∈ [-0,454 ; 0,561])
        //   dessus du rebord    y = 0,740, emprise x ∈ [-1,25 ; 1,25]
        //   robinet             jusqu'à y = 1,204, côté z négatif
        // Ces quatre paliers servent de repères de pose ; ils sont rappelés à chaque endroit
        // où ils décident d'une valeur.

        // La baignoire est tournée à 180° pour que le robinet (côté -Z du prefab) parte
        // contre le mur nord et que le grand côté ouvert regarde la caméra.
        private const float BathZ = 1.80f;

        // Enveloppe de la plus grande race, mesurée en pose de liaison à son échelle réelle
        // (SK_Animal_Dog_Husky_01 × 1,15) : 0,40 large × 1,23 haut × 2,05 long, bas du
        // maillage à y = -0,056. Le chien est donc **plus long que le bassin n'est large** :
        // il ne peut tenir qu'aligné sur le grand axe de la baignoire.

        // Pattes posées sur le fond du bassin : 0,12 (fond mesuré) + 0,056 (le maillage
        // descend sous son pivot), arrondi à 0,18 pour ne rien traverser. Le plus petit
        // chien (× 0,75) monte alors à 0,95, soit 21 cm au-dessus du rebord ; le plus grand
        // à 1,35, soit 61 cm. Les deux dépassent, aucun ne traverse.
        private const float DogY = 0.18f;

        // 105° plutôt que 90° : le chien reste aligné sur le grand axe (sinon il ne rentre
        // pas) mais tourne un peu le museau vers la caméra. Vérifié par projection des
        // bounds : l'emprise devient x ∈ [-1,13 ; 0,96], à comparer aux x ∈ [-1,14 ; 1,14]
        // du bassin au niveau de l'eau.
        private const float DogRotation = 105f;

        // L'emprise tournée n'est pas centrée sur le pivot (la queue part plus loin que le
        // museau) : on recentre de 0,09 m vers +X pour laisser autant de marge des deux côtés.
        private const float DogX = 0.09f;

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

            var room = new GameObject("Salle de bain").transform;

            BuildShell(room);
            BuildFurniture(room);
            BuildLighting(room);

            var camera = BuildCamera();
            var dogObject = (GameObject)PrefabUtility.InstantiatePrefab(dogPrefab);
            dogObject.name = "Chien au bain";
            // z = 1,75 : centre du bassin au niveau de l'eau, qui va de 1,239 à 2,254 une
            // fois la baignoire posée à z = 1,80 et retournée.
            dogObject.transform.position = new Vector3(DogX, DogY, 1.75f);
            dogObject.transform.rotation = Quaternion.Euler(0f, DogRotation, 0f);

            var view = dogObject.GetComponent<DogView>();
            PreviewBreed(dogObject, database);

            var waterObject = new GameObject("Eclaboussures");
            waterObject.transform.SetParent(dogObject.transform, false);
            waterObject.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            var water = BuildWater(waterObject);

            var audio = dogObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;

            // La brosse tenue par la joueuse. Le contrôleur la colle au doigt dès la
            // première image ; sa pose ici ne sert donc qu'à l'aperçu de l'éditeur, et elle
            // est décalée au-dessus du tabouret pour ne pas couper le chien en deux.
            var brush = Place("SM_Item_Brush_01", new Vector3(1.30f, 0.90f, 0.85f), 0f, room);

            if (brush != null)
            {
                brush.name = "Brosse";
                brush.transform.localScale = Vector3.one * 1.4f;
            }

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

        /// <summary>
        /// Habille la coque pour l'aperçu de l'éditeur.
        ///
        /// La coque SK_Dog_ALL_01 porte les 118 maillages du pack, tous allumés tant que
        /// personne n'a appelé <see cref="DogView.Bind"/> : en mode édition la baignoire
        /// contient donc un chien couvert de masques à gaz, de sacs à dos et d'armures, et
        /// on ne peut rien juger du cadrage. Même contournement que
        /// <c>PensionSceneBuilder.PlacePerson</c> pour les humains.
        ///
        /// Sans effet sur le jeu : <c>DogView.IndexParts()</c> éteint tout au réveil, puis
        /// <c>Bind()</c> rallume la seule race demandée.
        /// </summary>
        private static void PreviewBreed(GameObject dogObject, BreedDatabase database)
        {
            // « husky » est la race par défaut de BathSceneStarter : l'aperçu montre donc
            // ce qu'on verra en appuyant sur Play sans passer par la pension.
            if (!database.TryGet("husky", out var breed))
            {
                breed = database.All[0];
            }

            foreach (var part in dogObject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                part.gameObject.SetActive(part.gameObject.name == breed.MeshObjectName);
            }

            dogObject.transform.localScale = Vector3.one * breed.GetScale();
        }

        // ---------------------------------------------------------------------------
        // La coquille : sol, murs, plafond, plinthes.
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Ferme la pièce. Les quatre côtés sont pleins : la caméra ne doit jamais attraper
        /// le vide, c'est le premier reproche fait à l'ancienne scène.
        ///
        /// Le mur sud est celui qui est **derrière la caméra** ; c'est donc lui qui porte la
        /// porte, là où une ouverture ne peut rien laisser voir de l'extérieur.
        /// </summary>
        private static void BuildShell(Transform room)
        {
            var shell = new GameObject("Coquille").transform;
            shell.SetParent(room, false);

            // Dalles de sol et de plafond : pivot dans un coin, la dalle s'étend vers
            // -X et -Z. Quatre pivots aux coins « hauts » couvrent donc exactement
            // [-2,5 ; 2,5]². Le plafond porte déjà son y = 2,90 dans son maillage.
            foreach (var pivot in new[]
            {
                new Vector2(0f, 0f), new Vector2(Module, 0f),
                new Vector2(0f, Module), new Vector2(Module, Module)
            })
            {
                Place("SM_Bld_House_Interior_Floor_01",
                    new Vector3(pivot.x, 0f, pivot.y), 0f, shell);
                Place("SM_Bld_House_Interior_Ceiling_01",
                    new Vector3(pivot.x, 0f, pivot.y), 0f, shell);
            }

            // Un panneau par demi-côté. La rotation dit de quel côté part l'épaisseur :
            // toujours vers l'extérieur, pour que la face intérieure tombe pile sur
            // ±2,50 et que les quatre faces se rejoignent dans les angles.
            foreach (var x in new[] { -PanelHalfWidth, PanelHalfWidth })
            {
                PlacePanel("SM_Bld_House_InteriorWall_01",
                    new Vector3(x, 0f, HalfRoom), 0f, shell);
                PlaceTrim(new Vector3(x, 0f, HalfRoom), 0f, shell);
                PlaceTrim(new Vector3(x, 0f, -HalfRoom), 180f, shell);
            }

            // Mur sud : un panneau plein à gauche, le panneau à porte à droite.
            PlacePanel("SM_Bld_House_InteriorWall_01",
                new Vector3(-PanelHalfWidth, 0f, -HalfRoom), 180f, shell);

            var doorPanel = PlacePanel("SM_Bld_House_InteriorWall_Door_01",
                new Vector3(PanelHalfWidth, 0f, -HalfRoom), 180f, shell);

            if (doorPanel != null)
            {
                // Le battant partage le repère local du panneau (mesuré : son ouverture est
                // en x ∈ [-1,91 ; -0,63], celle du panneau aussi). Même transform, donc.
                // Porte fermée : une porte ouverte rendrait le néant visible.
                Place("SM_Bld_House_Door_01", doorPanel.transform.position,
                    doorPanel.transform.eulerAngles.y, shell);
            }

            foreach (var z in new[] { -PanelHalfWidth, PanelHalfWidth })
            {
                PlacePanel("SM_Bld_House_InteriorWall_01",
                    new Vector3(-HalfRoom, 0f, z), 270f, shell);
                PlacePanel("SM_Bld_House_InteriorWall_01",
                    new Vector3(HalfRoom, 0f, z), 90f, shell);
                PlaceTrim(new Vector3(-HalfRoom, 0f, z), 270f, shell);
                PlaceTrim(new Vector3(HalfRoom, 0f, z), 90f, shell);
            }
        }

        // ---------------------------------------------------------------------------
        // Le mobilier.
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Meuble les quatre murs. Une salle de bain à quatre objets a l'air d'un décor de
        /// test : ce qui remplit le cadre ici, ce sont les petits objets posés (bouteilles,
        /// savons, serviettes, canard), pas les gros meubles.
        ///
        /// Tous les meubles plaqués contre un mur sont avancés de <see cref="TrimClearance"/>
        /// pour ne pas traverser la plinthe.
        /// </summary>
        private static void BuildFurniture(Transform room)
        {
            var props = new GameObject("Mobilier").transform;
            props.SetParent(room, false);

            // --- La baignoire, contre le mur nord, robinet côté mur. -----------------
            // Profondeur mesurée 1,299, donc demi-profondeur 0,649 : à z = 1,80 elle occupe
            // z ∈ [1,15 ; 2,45] et laisse 5 cm entre le robinet et le mur.
            Place("SM_Prop_Bath_01", new Vector3(0f, 0f, BathZ), 180f, props);

            // Le canard flotte dans l'eau, côté queue du chien. Contrôlé : à cet endroit
            // l'axe du corps passe à z ≈ 2,00, le canard est donc à 60 cm de lui.
            // Tourné à 95° pour que sa longueur (0,49) coure le long du bassin : en travers
            // il sortirait par la paroi avant, qui n'est qu'à 16 cm.
            // y = 0,545, soit 2 cm sous la surface mesurée à 0,563 : il s'y enfonce un peu.
            Place("SM_Prop_Toy_Duck_01", new Vector3(-0.85f, 0.545f, 1.40f), 95f, props);

            // --- Mur est : le coin toilette. ----------------------------------------
            // Lavabo : pivot au centre du volume (mesuré, min y = -0,614), donc il faut le
            // remonter d'une demi-hauteur pour qu'il pose au sol. Demi-profondeur 0,304.
            Place("SM_Prop_BathroomSink_01",
                new Vector3(HalfRoom - 0.304f - TrimClearance, 0.614f, 0.55f), -90f, props);

            // Miroir et applique plaqués sur la face du mur : leur matière part de z = 0
            // vers +Z local, une rotation de -90° l'envoie vers -X, donc vers l'intérieur.
            // Bas du miroir à 1,85 - 0,60 = 1,25, juste au-dessus du lavabo (1,23).
            Place("SM_Prop_Mirror_01", new Vector3(HalfRoom, 1.85f, 0.55f), -90f, props);
            Place("SM_Prop_WallLight_01", new Vector3(HalfRoom, 2.40f, 0.55f), -90f, props);

            // Étagère haute dans l'angle sud-est. Demi-profondeur 0,231.
            var shelfX = HalfRoom - 0.231f - TrimClearance;
            Place("SM_Prop_Shelf_01_Combined", new Vector3(shelfX, 0f, -1.55f), -90f, props);

            // Serviettes pliées sur le dessus, à 1,845 : c'est le sommet mesuré de l'étagère.
            Place("SM_Prop_Laundry_Pile_01", new Vector3(shelfX, 1.845f, -1.55f), 12f, props);

            // Panier à linge entre la baignoire (qui s'arrête à x = 1,255) et le mur est.
            Place("SM_Prop_LaundryBin_01",
                new Vector3(HalfRoom - 0.332f - TrimClearance, 0f, 1.85f), -90f, props);

            Place("SM_Prop_Laundry_Pile_01", new Vector3(1.78f, 0f, 1.25f), -35f, props);

            // --- Mur ouest : toilettes et rangement. --------------------------------
            // Demi-profondeur des toilettes : 0,432.
            Place("SM_Prop_Toilet_01",
                new Vector3(-HalfRoom + 0.432f + TrimClearance, 0f, -0.35f), 90f, props);
            Place("SM_Prop_ToiletBrush_01", new Vector3(-2.18f, 0f, 0.18f), 0f, props);
            // Dérouleur : pivot au centre en profondeur (±0,091), il faut donc l'avancer
            // d'autant, sinon la moitié du rouleau part dans le mur.
            Place("SM_Item_ToiletRoll_Mounted_01",
                new Vector3(-HalfRoom + 0.091f, 0.80f, -1.05f), 90f, props);

            // Le meuble haut ferme l'angle sud-ouest. Sa matière va de z = -0,222 à 0,271 :
            // c'est le +0,271 qui touche le mur une fois tourné.
            Place("SM_Prop_Cabinet_01",
                new Vector3(-HalfRoom + 0.271f + TrimClearance, 0f, -1.85f), 90f, props);

            Place("SM_Prop_PotPlant_03", new Vector3(-2.05f, 0f, 2.05f), 0f, props);
            Place("SM_Prop_RubbishBin_Small_01", new Vector3(-2.20f, 0f, 0.62f), 20f, props);

            // --- Mur nord, au-dessus de la baignoire. -------------------------------
            // Étagère murale : pivot au niveau du plateau (mesuré, max y = 0), matière vers
            // +Z local, donc rotation 180° pour qu'elle rentre dans la pièce depuis le mur
            // nord. Elle occupe alors x ∈ [-1,55 ; 0,05] et z ∈ [2,06 ; 2,50].
            var shelfY = 1.70f;
            Place("SM_Gen_Prop_Shelf_01", new Vector3(-0.75f, shelfY, HalfRoom), 180f, props);

            // Flacons posés sur le plateau. Leur pivot est sous le flacon (min y = 0).
            Place("SM_Gen_Prop_Bottle_01", new Vector3(-1.28f, shelfY, 2.30f), 15f, props);
            Place("SM_Gen_Prop_Bottle_03", new Vector3(-1.02f, shelfY, 2.26f), -25f, props);
            Place("SM_Gen_Prop_Bottle_02", new Vector3(-0.42f, shelfY, 2.31f), 40f, props);

            // Porte-serviettes : pivot au centre du volume, demi-épaisseur 0,074, donc
            // z = 2,50 - 0,074 - 0,006 = 2,42 les colle au mur sans le traverser (à 2,45 le
            // contrôle de traversée les rejetait de 2 cm). Écartés des x de l'étagère.
            Place("SM_Prop_TowelRack_01", new Vector3(-2.05f, 1.45f, 2.42f), 180f, props);
            Place("SM_Prop_TowelRack_01", new Vector3(1.90f, 1.45f, 2.42f), 180f, props);

            // --- Le sol devant la baignoire, ce que la caméra a en premier plan. -----
            // Le tapis s'arrête à z = 1,16, la baignoire commence à 1,15 : ils se touchent
            // sans se chevaucher.
            Place("SM_Prop_BathroomRug_01", new Vector3(0f, 0f, 0.68f), 0f, props);

            // Seau : pivot au centre (min y = -0,278), il faut le remonter pour qu'il pose.
            Place("SM_Prop_Bucket_01", new Vector3(-1.55f, 0.278f, 0.95f), 25f, props);

            // Tabouret : dessus mesuré à 0,695, c'est là que se posent les savons.
            Place("SM_Prop_Stool_01", new Vector3(1.45f, 0f, 0.80f), -15f, props);
            Place("SM_Item_Soap_02", new Vector3(1.52f, 0.695f, 0.86f), 30f, props);
            Place("SM_Item_Soap_01", new Vector3(1.38f, 0.695f, 0.74f), -20f, props);

            // Interrupteur près de la porte, sur le mur sud (matière vers +Z local, donc
            // rotation 0 pour rentrer dans la pièce).
            Place("SM_Prop_Lightswitch_01", new Vector3(2.15f, 1.30f, -HalfRoom), 0f, props);

            // Plafonnier : pivot en haut de la suspension (mesuré, matière de -0,678 à -0,10),
            // il se pose donc au plafond et pend jusqu'à 2,22.
            Place("SM_Prop_CeilingLight_01", new Vector3(0f, 2.9f, 1.70f), 0f, props);
        }

        // ---------------------------------------------------------------------------
        // Lumière et caméra.
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Éclaire une pièce **fermée**. Le piège documenté dans PensionSceneBuilder vaut
        /// double ici : la maison-poupée y est ouverte sur le ciel, alors qu'ici un plafond
        /// bloque tout. Un soleil directionnel avec ombres n'éclairerait donc rien du tout.
        ///
        /// La lumière vient donc des luminaires de la pièce (points), plus un directionnel
        /// **sans ombres** en appoint, qui sert uniquement à donner du relief aux faces
        /// tournées vers la caméra.
        /// </summary>
        private static void BuildLighting(Transform room)
        {
            var lights = new GameObject("Lumières").transform;
            lights.SetParent(room, false);

            // L'ampoule dans le plafonnier : 2,30 est juste sous l'abat-jour, qui descend
            // à 2,22. Intensité ramenée de 3,2 à 2,4 après capture : à 3,2 elle brûlait une
            // tache blanche sur le mur du fond, qui n'est qu'à 80 cm derrière elle.
            MakePoint(lights, "Plafonnier", new Vector3(0f, 2.30f, 1.55f),
                new Color(1f, 0.94f, 0.84f), 2.4f, 9f, true);

            // L'applique au-dessus du miroir, tirée de 20 cm du mur pour ne pas s'éclairer
            // elle-même.
            MakePoint(lights, "Applique du miroir", new Vector3(HalfRoom - 0.2f, 2.38f, 0.55f),
                new Color(1f, 0.90f, 0.76f), 1.3f, 4.5f, false);

            // Une lumière chaude rapprochée sur la baignoire : sans elle le chien, qui est
            // au fond de la pièce et à moitié dans une cuve, reste dans son ombre propre.
            MakePoint(lights, "Lumière du bain", new Vector3(0.2f, 1.75f, 1.35f),
                new Color(1f, 0.95f, 0.88f), 1.6f, 4.5f, false);

            var fillObject = new GameObject("Appoint");
            fillObject.transform.SetParent(lights, false);
            var fill = fillObject.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.88f, 0.92f, 1f);
            fill.intensity = 0.3f;

            // Ombres coupées : elles seraient toutes bloquées par le plafond, et la pièce
            // deviendrait uniformément noire.
            fill.shadows = LightShadows.None;

            // Orienté depuis le coin de la caméra (sud-est) vers le fond : c'est ce qui
            // décolle le chien du mur du fond.
            fillObject.transform.rotation = Quaternion.Euler(30f, -27f, 0f);

            // Ambiant d'intérieur : plus chaud et plus serré que dehors. Sans ça, tout ce
            // que les points n'atteignent pas (les angles, le dessous de la baignoire)
            // devient un trou noir.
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
        /// Cadrage de photo d'intérieur : trois quarts depuis l'angle sud-est, à hauteur
        /// d'homme, légèrement plongeant.
        ///
        /// Chiffres vérifiés à 45° de champ vertical et en 16/9, depuis (1,55 ; 1,80 ; -1,55)
        /// visant (-0,05 ; 1,05 ; 1,60) :
        ///  - lacet -26,9°, demi-champ horizontal 36,4° : le bord gauche touche le mur ouest
        ///    à z = 0,5 et le bord droit le mur nord à x = 2,2, donc **aucun bord ne sort de
        ///    la pièce** et le vide n'est jamais visible ;
        ///  - tangage -11,9°, demi-champ vertical 22,5° : le haut du cadre coupe le mur du
        ///    fond à 2,57 m (sous les 2,90 du plafond) et attrape le bas du plafonnier ;
        ///  - le bas du cadre tombe sur le sol à 2,6 m devant la caméra, juste devant le tapis ;
        ///  - le chien est à 3,8 m, où le cadre fait 3,16 m de haut : il en occupe un bon
        ///    tiers, assez pour être frotté au doigt.
        /// </summary>
        private static Camera BuildCamera()
        {
            var cameraObject = new GameObject("Camera bain");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();

            // La pièce est fermée, donc cette couleur ne devrait jamais se voir. Elle reste
            // volontairement sombre et neutre : un ciel bleu derrière une fuite de géométrie
            // se remarque immédiatement, un gris chaud non.
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.11f, 0.10f);
            camera.fieldOfView = 45f;

            camera.transform.position = new Vector3(1.55f, 1.80f, -1.55f);
            camera.transform.LookAt(new Vector3(-0.05f, 1.05f, 1.60f));
            cameraObject.AddComponent<AudioListener>();
            return camera;
        }

        // ---------------------------------------------------------------------------
        // Assets et helpers de pose.
        // ---------------------------------------------------------------------------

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

        /// <summary>
        /// Pose un panneau du kit modulaire **par le centre de sa face intérieure**.
        ///
        /// Le pivot Synty est sur le bord droit du panneau (la matière va de x = -2,50 à 0
        /// en local) : poser un mur depuis son centre le décale d'un demi-panneau. Même
        /// contournement que <c>PensionSceneBuilder.PlaceWall</c>, décalage d'un demi-panneau
        /// dans la direction locale +X.
        ///
        /// <paramref name="face"/> est le point visé sur la face intérieure ; l'épaisseur de
        /// 20 cm part de l'autre côté, donc hors de la pièce.
        /// </summary>
        private static GameObject PlacePanel(string prefabName, Vector3 face, float rotationY,
            Transform parent)
        {
            var rotation = Quaternion.Euler(0f, rotationY, 0f);
            return Place(prefabName, face + rotation * new Vector3(PanelHalfWidth, 0f, 0f),
                rotationY, parent);
        }

        /// <summary>
        /// Pose une plinthe au pied d'un mur, du côté intérieur.
        ///
        /// Deux pivots à corriger, pas un seul. Comme les panneaux, la plinthe a son pivot
        /// sur le bord droit, d'où le même demi-module. Mais sa matière part aussi de
        /// z = 0,111 à 0,152 en local : elle est dessinée pour se poser sur la face d'un mur
        /// du kit « Base », lequel est centré sur son pivot (±0,113). Nos murs, eux, ont leur
        /// face **sur** le pivot. On retourne donc la plinthe de 180° (pour que son +Z local
        /// rentre dans la pièce) et on recule son pivot de 0,111 derrière la face du mur :
        /// la plinthe affleure alors exactement le mur et déborde de ses 4 cm dans la pièce.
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

            Debug.LogWarning($"[Bain] Prefab introuvable : {prefabName}");
            return null;
        }
    }
}
