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
        public const string ScenePath = "Assets/_Project/Scenes/Pension.unity";
        private const string DogPrefabPath = "Assets/_Project/Prefabs/Dog.prefab";
        private const string HumanPrefabPath = "Assets/_Project/Prefabs/Humain.prefab";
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
            var humanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HumanPrefabPath);
            var breeds = AssetDatabase.LoadAssetAtPath<BreedDatabase>($"{SoDir}/BreedDatabase.asset");
            var traits = AssetDatabase.LoadAssetAtPath<TraitTable>($"{SoDir}/TraitTable.asset");
            var needs = AssetDatabase.LoadAssetAtPath<NeedSettings>($"{SoDir}/NeedSettings.asset");
            var rooms = LoadAll<RoomDefinition>($"{SoDir}/Rooms");
            var decor = LoadAll<DecorItem>($"{SoDir}/Decor");
            var accessories = LoadAll<DogAccessory>($"{SoDir}/Accessoires");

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

            // Le chenil ne tient pas dans la même rangée : six boîtes côte à côte plus
            // l'accueil et la salle de bain font quarante mètres de large, et à cette
            // distance un chien mesure vingt pixels. Il passe donc **derrière**, en enclos
            // grillagés, ce qui le distingue aussi des chambres payantes.
            var pensionRooms = rooms.FindAll(r => r.Kind == RoomKind.Pension);
            var kennelRooms = rooms.FindAll(r => r.Kind == RoomKind.Chenil);
            var roomCount = pensionRooms.Count;

            var totalWidth = roomCount * roomSize;
            var left = -totalWidth * 0.5f;
            // Le chenil démarre 30 cm derrière le mur du fond, et non dessus. À égalité,
            // ses poteaux d'angle tombent pile dans l'épaisseur des cloisons et les
            // traversent : on voit une barrière sortir du mur depuis l'intérieur d'une
            // chambre.
            var kennelZ = roomSize + 0.3f;

            var building = new GameObject("Bâtiment").transform;

            // Un terrain qui déborde largement du bâtiment. Sans lui, le sol de la
            // pension s'arrête net et le reste du cadre est du fond bleu uni : c'est ce
            // qui donnait cette impression de vide, pas le manque de mobilier.
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Terrain";
            ground.transform.SetParent(building, false);
            ground.transform.localScale = Vector3.one * 12f;   // 120 m de côté
            ground.transform.position = new Vector3(0f, -0.05f, 0f);

            var groundMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_Terrain" };
            // Kaki désaturé et non plus vert prairie. Mesuré sur la référence : la palette
            // est faite de bois, de crèmes et de kakis, et aucune couleur vive n'y couvre
            // plus de 3 % de l'image. Un vert à 47 % de saturation qui occupe la moitié du
            // cadre est à lui seul hors sujet.
            groundMaterial.SetColor("_BaseColor", new Color(0.42f, 0.45f, 0.30f));
            ground.GetComponent<Renderer>().sharedMaterial = groundMaterial;

            // Couloir de trois mètres, pas cinq. À cinq, c'est la plus grande surface de
            // l'écran et rien ne s'y passe : le vide venait d'abord de là.
            const float corridorDepth = 3f;
            const float kennelDepth = 5f;

            // ----------------------------------------------------------------
            // Le sol, en dalles du kit et non plus en Plane à aplat beige. Un aplat
            // n'a ni joint, ni matière, ni échelle : c'est lui qui faisait « pas
            // propre » autant que les murs nus.
            //
            // Mesuré : « SM_Bld_House_Interior_Floor_01 » fait 2,50 × 2,50, **pivot
            // dans un coin**, la dalle s'étendant vers -X et -Z (min (-2,50 ; -2,50),
            // max (0 ; 0)). On indexe donc par le coin haut-droit de chaque dalle.
            //
            // Elle reste posée à y = 0, exactement là où était le Plane : tout le
            // mobilier déjà mesuré, salle de bain comprise, ne bouge pas d'un
            // millimètre.
            // ----------------------------------------------------------------
            var floor = new GameObject("Sol").transform;
            floor.SetParent(building, false);

            var floorMaterial = BuildFloorMaterial();
            var bathroomFloor = BuildBathroomFloorMaterial();

            // Les surfaces que la peinture d'une pièce peut colorer, relevées **pendant**
            // la construction : c'est le seul moment où l'on sait à quelle pièce appartient
            // une dalle ou un panneau. Après coup, murs et sol sont mélangés sous
            // « Bâtiment » et il n'y a plus que la géométrie pour le deviner.
            var surfaces = new Dictionary<string, RoomSurfaces>();

            RoomSurfaces SurfacesOf(string id)
            {
                if (!surfaces.TryGetValue(id, out var found))
                {
                    found = new RoomSurfaces();
                    surfaces.Add(id, found);
                }

                return found;
            }

            // L'accueil et la salle de bain n'ont pas de RoomDefinition : ce ne sont pas
            // des chambres qu'on loue. Ils reçoivent quand même un identifiant, pour que
            // leur aménagement soit câblé dès maintenant et non à refaire le jour où ils en
            // auront une.
            const string lobbyId = "accueil";
            const string bathroomId = "salle_de_bain";

            // La salle d'élevage prolonge la rangée d'une travée, à droite de la salle de
            // bain. C'est une salle de la pension comme une autre — on y arrive aux
            // flèches — mais l'accouplement lui-même se passe dans sa propre scène, comme
            // le bain : voir BreedingSceneBuilder.
            const string nurseryId = "elevage";

            // À qui appartient une dalle, d'après l'abscisse de son **centre** et non de son
            // pivot. La salle de bain doit tomber dans son propre lot : son sol est un
            // damier, et le repeindre avec la couleur d'une chambre le ferait sortir du
            // registre « salle d'eau » qui a justement été choisi à la mesure.
            string FloorOwner(float centreX)
            {
                if (centreX < left)
                {
                    return centreX > left - roomSize ? lobbyId : null;
                }

                if (centreX > left + totalWidth)
                {
                    if (centreX < left + totalWidth + roomSize)
                    {
                        return bathroomId;
                    }

                    return centreX < left + totalWidth + roomSize * 2f ? nurseryId : null;
                }

                var index = Mathf.FloorToInt((centreX - left) / roomSize);
                return index >= 0 && index < roomCount ? pensionRooms[index].RoomId : null;
            }

            // Le bâti utile va de l'accueil à la salle de bain, soit x ∈ [-15 ; 15], et du
            // muret de façade au mur du fond, soit z ∈ [-3 ; 5]. Trente mètres tombent
            // juste sur douze dalles ; huit mètres, non.
            var floorLeft = left - roomSize;

            // Deux travées après les chambres, et non une seule : la salle de bain, puis la
            // salle d'élevage. Le sol, la façade et les murs de bout suivent tous cette
            // borne — l'oublier laisserait la nouvelle salle posée sur l'herbe.
            var floorRight = left + totalWidth + roomSize * 2f;

            for (var x = floorLeft + panel; x < floorRight + 0.01f; x += panel)
            {
                // Trois rangées pleines couvrent z ∈ [-2,50 ; 5].
                // La salle de bain occupe la travée à droite des chambres. La dalle porte
                // sur les 2,50 m qui précèdent son pivot : elle lui appartient dès que
                // cette bande recouvre l'emprise de la pièce.
                var bathCentre = left + totalWidth + roomSize * 0.5f;
                var inBathroom = x - panel < bathCentre + roomSize * 0.5f
                                 && x > bathCentre - roomSize * 0.5f;

                for (var z = 0f; z < roomSize + 0.01f; z += panel)
                {
                    var tile = Place("SM_Bld_House_Interior_Floor_01",
                        new Vector3(x, 0f, z), 0f, floor);
                    Paint(tile, inBathroom ? bathroomFloor : floorMaterial);

                    // La rangée z = 0 couvre en réalité [-2,50 ; 0], donc le couloir : la
                    // dalle porte sur les 2,50 m qui **précèdent** son pivot. Seules les
                    // deux rangées suivantes sont dans une pièce, et donc repeignables.
                    if (z < 0.01f)
                    {
                        continue;
                    }

                    var owner = FloorOwner(x - panel * 0.5f);

                    if (owner != null)
                    {
                        AddRenderers(SurfacesOf(owner).Floor, tile);
                    }
                }

                // Reste une bande de 50 cm entre la dernière rangée et le muret de façade.
                // Elle est **derrière** tous les points de vue des pièces, qui regardent
                // vers +Z depuis z = -2,2 : personne ne la verra de près. On la comble donc
                // par une dalle écrasée à 20 % en profondeur (2,50 × 0,20 = 0,50), plutôt
                // que de laisser apparaître l'herbe au pied du muret dans la vue d'ensemble.
                var strip = Place("SM_Bld_House_Interior_Floor_01",
                    new Vector3(x, 0f, -panel), 0f, floor);

                if (strip != null)
                {
                    strip.name = "Bande de façade";
                    strip.transform.localScale = new Vector3(1f, 1f, 0.2f);
                    Paint(strip, floorMaterial);
                }
            }

            // Mur du fond, continu sur toute la largeur. Un panneau sur deux est percé
            // d'une fenêtre : c'est ce que fait la référence, et c'est ce qui donne de la
            // profondeur à une pièce filmée depuis l'intérieur. Voir PlaceWindowWall.
            for (var i = 0; i < roomCount * panelsPerRoom; i++)
            {
                var wallX = left + panel * (i + 0.5f);

                // Le panneau de droite de chaque chambre, jamais celui de gauche : le
                // meuble haut de chaque chambre est posé à centre - 1,70, soit en plein
                // devant le panneau de gauche. Une fenêtre derrière une bibliothèque ne
                // sert à rien.
                var backPanel = i % panelsPerRoom == panelsPerRoom - 1
                    ? PlaceWindowWall(building, wallX, roomSize, 0f)
                    : PlaceWall(building, wallX, roomSize, 0f);

                AddRenderers(SurfacesOf(pensionRooms[i / panelsPerRoom].RoomId).Walls, backPanel);
            }

            // Cloisons entre chambres, et les deux murs de bout.
            for (var i = 0; i <= roomCount; i++)
            {
                // Une cloison se voit des deux côtés : la rattacher à une seule pièce est un
                // choix. On prend celle dans laquelle tombe son **épaisseur**, qui part vers
                // +X monde une fois le panneau tourné à 90° — c'est la bande de mur qui se
                // lit vraiment comme appartenant à la pièce. Conséquence assumée : deux
                // chambres mitoyennes repeintes différemment partagent une cloison de la
                // couleur de celle de droite. La dernière cloison borde la salle de bain.
                var owner = i < roomCount ? pensionRooms[i].RoomId : bathroomId;

                for (var d = 0; d < panelsPerRoom; d++)
                {
                    AddRenderers(SurfacesOf(owner).Walls,
                        PlaceWall(building, left + roomSize * i, panel * (d + 0.5f), 90f));
                }
            }

            // La façade, en muret continu de l'accueil à la salle de bain. Le bâtiment
            // était une coque ouverte posée sur une dalle : il flottait au lieu de se lire
            // comme une maison. Un muret ferme sans masquer, contrairement à un panneau
            // plein qui cacherait le tiers avant de chaque chambre.
            var facadeLeft = left - roomSize;
            var facadeRight = left + totalWidth + roomSize * 2f;

            for (var x = facadeLeft; x < facadeRight - 0.01f; x += panel)
            {
                PlaceHalfWall(building, x, -corridorDepth, 0f);
            }

            // Les murs de bout descendent jusqu'à la façade, sinon la maison reste ouverte
            // sur ses deux côtés et on voit le décor à travers.
            for (var z = 0f; z > -corridorDepth + 0.01f; z -= panel)
            {
                PlaceWall(building, facadeLeft, z, 90f);
                PlaceWall(building, facadeRight, z, 90f);
            }

            // Aménagement et point d'ancrage du chien, chambre par chambre.
            var anchors = new List<Transform>();

            for (var i = 0; i < roomCount; i++)
            {
                var centre = new Vector3(left + roomSize * (i + 0.5f), 0f, roomSize * 0.5f);

                var room = new GameObject($"Chambre {pensionRooms[i].DisplayName}");
                room.transform.SetParent(building, false);

                // La coque et ses luminaires vont sous « Bâtiment », avec les cloisons, et
                // non sous la chambre : la chambre ne contient que du mobilier, et le
                // contrôleur s'appuie sur cette convention pour juger les gabarits (une
                // plinthe de 2,50 m dans un objet « Chambre » lui paraît aberrante).
                DressRoomShell(building, left + roomSize * i, roomSize, panel, panelsPerRoom);

                // L'applique se pose sur le panneau **non percé**, donc celui de gauche, à
                // 2,05 m : le cadre coupe le mur du fond à 2,34 m depuis le point de vue,
                // elle est donc entièrement visible, et elle passe au-dessus du meuble haut
                // qui monte à 1,80.
                Place("SM_Prop_WallLight_01",
                    new Vector3(centre.x - panel * 0.5f, 2.05f, roomSize), 180f, building);

                // Chaque chambre est meublée différemment : quatre pièces identiques
                // se voient tout de suite et donnent l'impression d'un décor bâclé.
                Place("SM_Prop_Bed_01", centre + new Vector3(1.3f, 0f, 1.5f), 200f + i * 12f, room.transform);
                MakeBowl("SM_Prop_Bowl_Blue_01", "SM_Prop_Bowl_Food_01", FixtureKind.Gamelle,
                    pensionRooms[i].RoomId, centre + new Vector3(-1.5f, 0f, -0.6f), room.transform);

                MakeBowl("SM_Prop_Bowl_Green_01", "SM_Prop_Bowl_Water_01", FixtureKind.Ecuelle,
                    pensionRooms[i].RoomId, centre + new Vector3(-0.8f, 0f, -1f), room.transform);
                Place("SM_Prop_Basket_01", centre + new Vector3(0.2f, 0f, 1.45f), 30f, room.transform);
                Place("SM_Prop_BathroomRug_01", centre + new Vector3(0.4f, 0.01f, 0.1f), i * 25f, room.transform);

                // Une chambre de cinq mètres sur cinq avec un panier et deux gamelles se
                // lit comme une pièce vide. Il faut occuper les angles, pas seulement le
                // centre : c'est le bord du cadre qui donne l'impression de vide.
                var backLeft = new[] { "SM_Prop_House_01", "SM_Prop_Bookshelf_01",
                                       "SM_Prop_House_01", "SM_Prop_Cabinet_01" };
                var leftPiece = Place(backLeft[i % backLeft.Length],
                    centre + new Vector3(-1.7f, 0f, 1.35f), 180f, room.transform);

                var backRight = new[] { "SM_Prop_BedsideTable_01", "SM_Prop_Cabinet_01",
                                        "SM_Prop_Bookshelf_02", "SM_Prop_BedsideTable_01" };
                var rightPiece = Place(backRight[i % backRight.Length],
                    centre + new Vector3(2f, 0f, 2f), 180f, room.transform);

                // Le détail d'une pièce tient à ce qui est **posé sur** les meubles, pas au
                // nombre de meubles. La salle de bain le prouve : c'est la seule pièce dont
                // personne ne s'est jamais plaint, et sa densité — 1,70 objet au m² contre
                // 0,67 dans les chambres — vient du savon, de la brosse, de l'horloge et
                // de la pile de linge, pas d'un meuble de plus.
                //
                // Et un objet posé dessus ne coûte rien à la navigation : il occupe
                // exactement l'emprise au sol de son support.
                var onLeft = new[] { "SM_Prop_ToyBlock_01", "SM_Prop_ToyTrain_01",
                                     "SM_Prop_ToyBlock_03", "SM_Prop_ToyBlock_02" };

                // Sauf sur la niche : « poser sur le dessus » n'a de sens que sur un
                // dessus plat. Sur un toit en pente, le cube se retrouve en équilibre sur
                // le faîtage, et ça se lit comme un bug même si c'est exactement ce qu'on
                // a demandé au code de faire.
                if (backLeft[i % backLeft.Length] == "SM_Prop_House_01")
                {
                    Place(onLeft[i % onLeft.Length],
                        centre + new Vector3(-2.15f, 0f, 0.95f), i * 47f, room.transform);
                }
                else
                {
                    PlaceOnTop(leftPiece, onLeft[i % onLeft.Length], room.transform,
                        new Vector3(0.1f, 0f, -0.1f), i * 47f);
                }

                var onRight = new[] { "SM_Prop_Lamp_01", "SM_Prop_FruitBowl_01",
                                      "SM_Prop_Lamp_03", "SM_Prop_Lamp_02" };
                PlaceOnTop(rightPiece, onRight[i % onRight.Length], room.transform,
                    new Vector3(-0.05f, 0f, 0.05f), i * 23f);

                var lamps = new[] { "SM_Prop_LampStanding_01", "SM_Prop_LampStanding_02" };
                Place(lamps[i % lamps.Length], centre + new Vector3(2f, 0f, -1.7f), 0f, room.transform);

                var plants = new[] { "SM_Prop_PotPlant_01", "SM_Prop_PotPlant_02", "SM_Prop_PotPlant_03" };
                Place(plants[i % plants.Length], centre + new Vector3(-2f, 0f, -1.8f), 0f, room.transform);

                // Trois jouets par chambre, tous différents d'une chambre à l'autre :
                // quatre pièces identiques se repèrent immédiatement.
                var toys = new[] { "SM_Prop_Ball_01", "SM_Prop_Toy_Duck_01", "SM_Prop_Bone_01", "SM_Prop_Toy_RubberBone_01" };
                Place(toys[i % toys.Length], centre + new Vector3(0.9f, 0f, -1.3f), i * 40f, room.transform);

                var extras = new[] { "SM_Prop_Ball_02", "SM_Prop_Stick_01", "SM_Prop_Toy_Chicken_01", "SM_Prop_Disc_Red_01" };
                Place(extras[i % extras.Length], centre + new Vector3(-1.9f, 0f, 0.6f), i * 70f, room.transform);

                var extras2 = new[] { "SM_Prop_Disc_Yellow_01", "SM_Prop_Ball_03",
                                      "SM_Prop_Roll_01", "SM_Prop_Toy_Duck_01" };
                Place(extras2[i % extras2.Length], centre + new Vector3(1.5f, 0f, 0.3f), i * 95f, room.transform);

                var anchor = new GameObject("Ancrage").transform;
                anchor.SetParent(room.transform, false);
                anchor.position = centre + new Vector3(0.1f, 0f, -0.4f);
                anchor.rotation = Quaternion.Euler(0f, 180f, 0f);
                anchors.Add(anchor);
            }

            // --- Le chenil, derrière le mur du fond. ---
            // Pas de murs mais du grillage : les résidents sont chez eux, pas en pension,
            // et un enclos ouvert se lit immédiatement comme autre chose qu'une chambre.
            var kennel = new GameObject("Chenil").transform;
            kennel.SetParent(building, false);

            var kennelWidth = kennelRooms.Count * roomSize;
            var kennelLeft = -kennelWidth * 0.5f;

            for (var i = 0; i < kennelRooms.Count; i++)
            {
                var centre = new Vector3(kennelLeft + roomSize * (i + 0.5f), 0f, kennelZ + kennelDepth * 0.5f);

                var run = new GameObject($"Enclos {kennelRooms[i].DisplayName}");
                run.transform.SetParent(kennel, false);

                // Grillage sur les côtés et au fond, ouvert vers la maison.
                //
                // Une section mesure **2,50 m et son pivot est sur le bord gauche**, comme
                // les panneaux de mur. Je les posais tous les deux mètres depuis le centre :
                // elles se chevauchaient et dépassaient de l'enclos des deux côtés. Un
                // enclos de cinq mètres, ce sont exactement deux sections bout à bout.
                var xLeft = centre.x - roomSize * 0.5f;
                var xRight = centre.x + roomSize * 0.5f;

                for (var s = 0; s < panelsPerRoom; s++)
                {
                    var z = kennelZ + panel * s;
                    PlaceFence(run.transform, xLeft, z, 90f);
                    PlaceFence(run.transform, xLeft + panel * s, kennelZ + kennelDepth, 0f);

                    // Le côté droit n'est posé que par le dernier enclos : deux enclos
                    // mitoyens partagent leur séparation, et la poser deux fois empilait
                    // deux barrières exactement au même endroit.
                    if (i == kennelRooms.Count - 1)
                    {
                        PlaceFence(run.transform, xRight, z, 90f);
                    }
                }

                // Poteaux aux angles : sans eux les sections se terminent dans le vide et
                // le coin reste ouvert.
                Place("SM_Env_Fence_White_Post_01", new Vector3(xLeft, 0f, kennelZ), 0f, run.transform);
                Place("SM_Env_Fence_White_Post_01", new Vector3(xRight, 0f, kennelZ), 0f, run.transform);
                Place("SM_Env_Fence_White_Post_01", new Vector3(xLeft, 0f, kennelZ + kennelDepth), 0f, run.transform);
                Place("SM_Env_Fence_White_Post_01", new Vector3(xRight, 0f, kennelZ + kennelDepth), 0f, run.transform);

                Place("SM_Prop_House_01", centre + new Vector3(-1.4f, 0f, 1.1f), 160f, run.transform);
                Place("SM_Prop_Bed_01", centre + new Vector3(1.4f, 0f, 1.3f), 190f, run.transform);

                MakeBowl("SM_Prop_Bowl_Red_01", "SM_Prop_Bowl_Food_01", FixtureKind.Gamelle,
                    kennelRooms[i].RoomId, centre + new Vector3(-1.4f, 0f, -1.2f), run.transform);

                MakeBowl("SM_Prop_Bowl_Metal_01", "SM_Prop_Bowl_Water_01", FixtureKind.Ecuelle,
                    kennelRooms[i].RoomId, centre + new Vector3(-0.7f, 0f, -1.6f), run.transform);

                Place("SM_Prop_Basket_01", centre + new Vector3(1.6f, 0f, -1.4f), 20f, run.transform);
                Place(i % 2 == 0 ? "SM_Prop_Ball_03" : "SM_Prop_Toy_Chicken_01",
                    centre + new Vector3(0.4f, 0f, -0.6f), i * 60f, run.transform);
                // Plus de touffes d'herbe dans le box. Elles étaient là pour dire « c'est
                // dehors », mais le sol du box est celui de la pension : deux touffes de
                // pelouse à taille pleine posées sur du carrelage, ça ne dit pas « enclos
                // extérieur », ça dit « il y a de l'herbe dans les box ».
                //
                // Ce qui distingue un enclos d'une chambre, c'est déjà le grillage, et il
                // y est.
                Place(i % 2 == 0 ? "SM_Prop_Bone_01" : "SM_Prop_Toy_RubberBone_01",
                    centre + new Vector3(-2f, 0f, 0.4f), i * 35f, run.transform);
                // Et non un second panier : l'enclos en a déjà un, et le poser là le
                // faisait chevaucher le couchage à soixante-dix centimètres de distance.
                Place("SM_Prop_Stick_01", centre + new Vector3(2.1f, 0f, -0.3f), 40f, run.transform);

                // L'ancre est au fond de l'enclos : le mur du fond de la pension masque
                // une bande d'un mètre et demi juste devant, et un chien posé là serait
                // coupé en deux à l'écran.
                var kennelAnchor = new GameObject("Ancrage").transform;
                kennelAnchor.SetParent(run.transform, false);
                kennelAnchor.position = centre + new Vector3(0.2f, 0f, 0.9f);
                kennelAnchor.rotation = Quaternion.Euler(0f, 180f, 0f);
                anchors.Add(kennelAnchor);
            }

            // Le couloir devant les chambres, là où circule la joueuse.
            // ----------------------------------------------------------------
            // La maison complète. Trois zones lisibles depuis la vue d'ensemble :
            // l'accueil à gauche où les gens arrivent, les chambres au centre, la
            // salle de bain à droite. Le jardin est **dehors**, devant la façade.
            // ----------------------------------------------------------------
            var corridorZ = -2.1f;

            // Couloir de service. C'est la plus grande surface de l'écran après le
            // jardin : quatre objets sur vingt mètres s'y perdent. Deux rangées, une
            // contre les chambres et une au bord, pour que le regard ait où se poser.
            var corridor = new GameObject("Couloir").transform;
            corridor.SetParent(building, false);

            // Une seule rangée, contre le bord avant. Les meubles hauts posés devant les
            // chambres masquaient précisément ce qu'on est censé regarder, et le tapis en
            // plusieurs morceaux se lisait comme une rangée de trous dans le sol.
            var alongEdge = new[] { "SM_Prop_FoodBag_01", "SM_Prop_Carrier_01", "SM_Prop_Barrel_01",
                                    "SM_Prop_CardboardBox_02", "SM_Prop_Bucket_01",
                                    "SM_Prop_CardboardBox_04", "SM_Prop_LaundryBin_01",
                                    "SM_Prop_CardboardBox_05" };

            for (var i = 0; i < alongEdge.Length; i++)
            {
                Place(alongEdge[i], new Vector3(left + 0.6f + i * 2.7f, 0f, -2.4f), i * 47f, corridor);
            }

            // Le matériel de toilettage se loge dans les angles des cloisons, où il ne
            // cache rien.
            // Deux étagères, à leurs positions relevées dans l'éditeur, et plus de
            // porte-serviettes ni de troisième étagère : la boucle en posait une par
            // cloison, ce qui remplissait le couloir d'un mobilier régulier et inutile.
            // À -0,70 elles mordaient en plus sur le passage.
            Place("SM_Prop_Shelf_01_Combined", new Vector3(-2.62f, 0f, -2.6f), 0f, corridor);
            Place("SM_Prop_Shelf_01_Combined", new Vector3(5.55f, 0f, -2.71f), 0f, corridor);

            Place("SM_Prop_PotPlant_03", new Vector3(left - 0.9f, 0f, -1.2f), 0f, corridor);
            Place("SM_Prop_PotPlant_01", new Vector3(left + totalWidth + 0.9f, 0f, -1.2f), 0f, corridor);
            // Plus de banc au milieu du couloir : retiré à la main, il coupait le passage.

            // --- L'accueil, à gauche : c'est par là qu'on entre. ---
            var lobby = new GameObject("Accueil").transform;
            lobby.SetParent(building, false);
            var lobbyX = left - roomSize * 0.5f;

            for (var d = 0; d < panelsPerRoom; d++)
            {
                AddRenderers(SurfacesOf(lobbyId).Walls,
                    PlaceWall(lobby, left - roomSize, panel * (d + 0.5f), 90f));
            }

            for (var i = 0; i < panelsPerRoom; i++)
            {
                var wallX = left - roomSize + panel * (i + 0.5f);

                // Même règle que dans les chambres : la fenêtre sur le panneau de droite.
                // Le panneau de gauche est occupé par le fauteuil de bureau et le comptoir.
                var backPanel = i == panelsPerRoom - 1
                    ? PlaceWindowWall(lobby, wallX, roomSize, 0f)
                    : PlaceWall(lobby, wallX, roomSize, 0f);

                AddRenderers(SurfacesOf(lobbyId).Walls, backPanel);
            }

            DressRoomShell(lobby, left - roomSize, roomSize, panel, panelsPerRoom);

            // Un bureau seul se lit comme un bureau administratif, pas comme un accueil.
            // Ce qui fait un accueil : un **comptoir** qu'on aborde de face, quelqu'un
            // derrière, quelqu'un devant, et un coin où l'on patiente.
            const float counterZ = 3f;

            // Deux bureaux bout à bout font le comptoir. Les plans de cuisine du pack
            // avaient l'air de ce qu'ils sont, une cuisine.
            Place("SM_Prop_Desk_01", new Vector3(lobbyX - 0.8f, 0f, counterZ), 180f, lobby);
            Place("SM_Prop_Desk_02", new Vector3(lobbyX + 0.9f, 0f, counterZ), 180f, lobby);
            Place("SM_Prop_DeskChair_01", new Vector3(lobbyX - 1.5f, 0f, counterZ + 1f), 200f, lobby);

            Place("SM_Prop_Computer_Screen_01", new Vector3(lobbyX + 1.1f, 0.78f, counterZ + 0.15f), 170f, lobby);
            Place("SM_Prop_Computer_Keyboard_01", new Vector3(lobbyX + 1f, 0.78f, counterZ - 0.25f), 172f, lobby);
            Place("SM_Prop_Phone_01", new Vector3(lobbyX - 1.3f, 0.78f, counterZ + 0.05f), 20f, lobby);
            Place("SM_Prop_Book_Group_03", new Vector3(lobbyX - 0.5f, 0.78f, counterZ - 0.1f), 12f, lobby);

            // Pas de personnages : ceux du pack Town sont des maillages statiques figés
            // en croix, sans squelette ni animation. Un accueil vide vaut mieux qu'un
            // accueil avec des gens en T.

            // Le coin d'attente, tourné vers le comptoir.
            Place("SM_Prop_Couch_02", new Vector3(lobbyX - 1.6f, 0f, 0.3f), 75f, lobby);
            Place("SM_Prop_CoffeeTable_01", new Vector3(lobbyX - 0.1f, 0f, 0.2f), 0f, lobby);
            Place("SM_Prop_Book_Group_06", new Vector3(lobbyX - 0.1f, 0.45f, 0.2f), 30f, lobby);
            Place("SM_Prop_Chair_01", new Vector3(lobbyX + 1.6f, 0f, 0.4f), -80f, lobby);
            Place("SM_Prop_PotPlant_02", new Vector3(lobbyX + 1.9f, 0f, counterZ - 0.6f), 0f, lobby);
            Place("SM_Prop_LampStanding_02", new Vector3(lobbyX - 2f, 0f, 1.6f), 0f, lobby);
            Place("SM_Prop_Clock_01", new Vector3(lobbyX + 0.4f, 2.2f, counterZ + 1.6f), 180f, lobby);

            // Ce qui dit « pension pour chiens » plutôt que « bureau » : la caisse de
            // transport posée près de l'entrée, et les affaires qui arrivent avec.
            Place("SM_Prop_Carrier_01", new Vector3(lobbyX + 1.7f, 0f, -1.4f), -25f, lobby);
            Place("SM_Prop_DoggieBag_01", new Vector3(lobbyX + 1.2f, 0f, -1.9f), 15f, lobby);
            Place("SM_Prop_FoodBag_01", new Vector3(lobbyX - 1.9f, 0f, -1.6f), 20f, lobby);

            // Le paillasson marque l'entrée : il dit par où les clients arrivent.
            Place("SM_Prop_FloorMat_01", new Vector3(lobbyX, 0.01f, corridorZ + 0.6f), 0f, lobby);

            // L'accueil et la salle de bain n'accueillent pas de chien à demeure, donc rien
            // n'y avait créé d'ancrage. Il en faut un quand même : c'est lui qui donne le
            // repère dans lequel une décoration est posée, et sans repère l'aménagement de
            // ces deux pièces ne peut pas exister. Même convention que les chambres —
            // au centre de la pièce, tourné vers le couloir.
            var lobbyAnchor = MakeRoomAnchor(lobby, new Vector3(lobbyX, 0f, roomSize * 0.5f));

            // La porte, hors du bâtiment : les clients doivent venir de dehors, sinon ils
            // apparaissent au milieu de l'accueil et personne ne comprend d'où ils sortent.
            var visitorAnchor = new GameObject("Porte").transform;
            visitorAnchor.SetParent(lobby, false);
            visitorAnchor.position = new Vector3(lobbyX, 0f, -5.5f);
            visitorAnchor.rotation = Quaternion.identity;

            var counterAnchor = new GameObject("Devant le comptoir").transform;
            counterAnchor.SetParent(lobby, false);
            counterAnchor.position = new Vector3(lobbyX - 0.7f, 0f, counterZ - 1.3f);
            counterAnchor.rotation = Quaternion.identity;

            // La personne qui tient l'accueil, immobile derrière son comptoir.
            var keeper = PlacePerson(humanPrefab, 7, new Vector3(lobbyX + 0.3f, 0f, counterZ + 0.95f),
                180f, lobby);

            if (keeper != null)
            {
                keeper.name = "Accueillante";
            }

            // --- La salle de bain, à droite. ---
            var bathroom = new GameObject("Salle de bain").transform;
            bathroom.SetParent(building, false);
            var bathX = left + totalWidth + roomSize * 0.5f;

            for (var d = 0; d < panelsPerRoom; d++)
            {
                AddRenderers(SurfacesOf(bathroomId).Walls,
                    PlaceWall(bathroom, left + totalWidth + roomSize, panel * (d + 0.5f), 90f));
            }

            for (var i = 0; i < panelsPerRoom; i++)
            {
                AddRenderers(SurfacesOf(bathroomId).Walls,
                    PlaceWall(bathroom, left + totalWidth + panel * (i + 0.5f), roomSize, 0f));
            }

            // Pas de fenêtre ici, contrairement aux chambres et à l'accueil : le mur du fond
            // de la salle de bain est déjà entièrement occupé par la douche (2,37 m de haut,
            // dans l'angle gauche), l'évier de toilettage, l'étagère et l'horloge. Un
            // percement tomberait derrière la douche ou derrière l'horloge.
            DressRoomShell(bathroom, left + totalWidth, roomSize, panel, panelsPerRoom);
            BuildBathroom(bathroom, bathX, roomSize);

            var bathAnchor = MakeRoomAnchor(bathroom, new Vector3(bathX, 0f, roomSize * 0.5f));

            // --- La salle d'élevage, au bout de la rangée. ---
            var nursery = new GameObject("Salle d'élevage").transform;
            nursery.SetParent(building, false);
            var nurseryX = left + totalWidth + roomSize * 1.5f;

            // Le mur de bout, à droite : sans lui la rangée reste ouverte sur le décor.
            for (var d = 0; d < panelsPerRoom; d++)
            {
                AddRenderers(SurfacesOf(nurseryId).Walls,
                    PlaceWall(nursery, left + totalWidth + roomSize * 2f, panel * (d + 0.5f), 90f));
            }

            // Mur du fond. Une fenêtre sur les deux panneaux : contrairement à la salle de
            // bain, rien de haut n'est plaqué au fond ici, et la nurserie gagne à recevoir
            // le jour du jardin.
            for (var i = 0; i < panelsPerRoom; i++)
            {
                var wallX = left + totalWidth + roomSize + panel * (i + 0.5f);

                AddRenderers(SurfacesOf(nurseryId).Walls,
                    i == panelsPerRoom - 1
                        ? PlaceWindowWall(nursery, wallX, roomSize, 0f)
                        : PlaceWall(nursery, wallX, roomSize, 0f));
            }

            DressRoomShell(nursery, left + totalWidth + roomSize, roomSize, panel, panelsPerRoom);
            BuildNursery(nursery, nurseryX);

            var nurseryAnchor = MakeRoomAnchor(nursery, new Vector3(nurseryX, 0f, roomSize * 0.5f));

            // --- Le jardin, DEVANT la maison et à ciel ouvert. ---
            var garden = new GameObject("Jardin").transform;
            garden.SetParent(building, false);
            // Remonté de -11 à -8,5 : il occupait la moitié basse du cadre avec six mètres
            // de pelouse rase entre la façade et le premier obstacle.
            var gardenZ = -7f;

            // Pas de plan de pelouse : le terrain fait déjà l'herbe. Deux plans verts de
            // teintes voisines laissaient une arête visible en plein milieu du jardin.

            // Le parcours d'agility, réparti en profondeur et non aligné sur une seule
            // rangée : une file d'obstacles à la même distance se lit comme une frise.
            // La hauteur de saut dit ce qu'on fait de l'agrès, et elle se prend sur
            // l'obstacle et non au jugé : une haie de jardin fait 45 cm de haut, c'est
            // donc de 45 cm qu'on la saute. Les valeurs d'origine (0,95 pour la haie)
            // faisaient passer le chien à un mètre au-dessus d'une barre qu'il touche du
            // poitrail, ce qui se lisait comme un bond de chat et non comme un saut.
            MakePlaySpot("SM_Prop_Obstacle_Jump_01", "la haie",
                new Vector3(-6.2f, 0f, gardenZ + 0.4f), 8f, garden, height: 0.45f,
                crossLengthwise: false);
            MakePlaySpot("SM_Prop_Obstacle_Poles_01", "le slalom",
                new Vector3(-2.2f, 0f, gardenZ - 1.4f), 0f, garden, height: 0f, passes: 1,
                weaves: 5);
            MakePlaySpot("SM_Prop_Obstacle_TubeJump_01", "le cerceau",
                // Il se franchit **au travers**, donc dans sa petite dimension, et non
                // dans sa longueur : c'est un cerceau qu'on saute, pas un tunnel qu'on
                // parcourt. Pris dans la longueur, le chien le traversait par le côté.
                new Vector3(2.2f, 0f, gardenZ + 0.6f), -6f, garden, standoff: 0.4f,
                height: 0.35f, crossLengthwise: false, through: true);
            // Un mètre de recul, le double des autres : la rampe fait 1,60 m de long et
            // c'est le seul agrès qu'on aborde par le bout. À 0,50 le point d'arrêt
            // tombait encore dans son emprise, et aucune des cinq places du jardin n'y
            // menait en ligne droite. Mesuré, voir GardenPlayProbe.
            // La rampe et la bascule se **montent**, elles ne se sautent pas. C'est ce qui
            // les distingue d'une haie en agility, et les faire franchir d'un bond les
            // ramenait au rang d'obstacle bas quelconque — le chien survolait le plan
            // incliné qui fait tout leur intérêt.
            MakePlaySpot("SM_Prop_Obstacle_Ramp_01", "la rampe",
                new Vector3(6.4f, 0f, -6.28f), 49f, garden, standoff: 1f,
                height: 0.25f, climb: true);
            // La bascule est en réalité une **table** d'agility : son dessus est un plateau
            // uni à 78 cm sur ses deux axes, sans plan incliné, mesuré des deux côtés. On
            // ne la gravit donc pas comme une rampe — on y monte d'un bond, on la traverse,
            // et on en redescend. La sauter d'un bout à l'autre revenait à en faire une
            // haie basse, ce qu'elle n'est pas.
            MakePlaySpot("SM_Prop_Obstacle_SeeSaw_01", "la bascule",
                new Vector3(-9.6f, 0f, gardenZ - 1.8f), 0f, garden, standoff: 0.5f,
                height: 0.2f, climb: true);
            Place("SM_Prop_Obstacle_Pole_Single_01", new Vector3(9.8f, 0f, gardenZ + 0.5f), 0f, garden);
            // Le lanceur ne se franchit pas : le chien vient le chercher, tourne autour
            // et repart. Un seul passage, sans saut.
            // Reculé le long de la clôture gauche : à sa place précédente, le dégagement
            // mesuré autour de lui valait **zéro** — la table de jardin, déplacée à la
            // main, était venue se coller à soixante-sept centimètres, et aucune des cinq
            // places du jardin ne menait plus au lanceur. Ici il en reste un mètre, ce qui
            // est le maximum disponible dans ce coin. Voir GardenFreeSpace.
            MakePlaySpot("SM_Prop_Ball_Thrower_01", "le lanceur de balles",
                new Vector3(-12.6f, 0f, -8.2f), 20f, garden, height: 0f, passes: 1);

            // Le coin repos du jardin, côté façade, où les chiens traînent entre deux jeux.
            Place("SM_Prop_House_01", new Vector3(12.2f, 0f, gardenZ + 1.6f), -20f, garden);
            // Un seul banc de ce côté, retourné vers la pelouse. Positions relevées dans
            // l'éditeur après replacement à la main.
            Place("SM_Prop_ParkBench_01", new Vector3(-4.68f, 0f, -3.66f), 178f, garden);
            Place("SM_Prop_Bowl_Metal_01", new Vector3(11.4f, 0f, gardenZ + 0.6f), 0f, garden);
            Place("SM_Prop_Stick_01", new Vector3(-0.4f, 0f, gardenZ + 2.2f), 35f, garden);
            Place("SM_Prop_Ball_03", new Vector3(7.6f, 0f, gardenZ + 1.2f), 0f, garden);
            Place("SM_Prop_Bone_01", new Vector3(-7.8f, 0f, gardenZ + 2.4f), 70f, garden);

            // Clôture du jardin, sur trois côtés : une seule barrière au fond laisse les
            // angles ouverts sur le vide.
            // La clôture descend jusqu'au bord du cadre : posée plus haut, elle laissait
            // une bande d'herbe rase en bas d'écran, qui se lisait comme du vide.
            const float fenceZ = -12.8f;

            // La clôture suit la largeur du bâtiment, elle ne se code plus en dur.
            //
            // Elle valait ±14 m, ce qui allait pour quatre chambres. Chaque chambre
            // achetée en ajoute cinq et le bâtiment grandit **des deux côtés**, étant
            // centré : à sept chambres il déborderait de trois mètres et demi de part et
            // d'autre d'un jardin resté à sa taille d'origine. Un jardin plus étroit que
            // sa maison se voit immédiatement.
            //
            // Le plancher de 14 m garde le jardin plus large que le bâtiment tant qu'on
            // n'a pas beaucoup agrandi : une pelouse au ras des murs n'est pas un jardin.
            var gardenHalf = Mathf.Max(14f, totalWidth * 0.5f + 2f);

            for (var x = -gardenHalf; x <= gardenHalf; x += 2f)
            {
                Place("SM_Env_Fence_White_Straight_01", new Vector3(x, 0f, fenceZ), 0f, garden);
            }

            for (var z = fenceZ; z < gardenZ + 3.5f; z += 2f)
            {
                Place("SM_Env_Fence_White_Straight_01", new Vector3(-gardenHalf, 0f, z), 90f, garden);
                Place("SM_Env_Fence_White_Straight_01", new Vector3(gardenHalf, 0f, z), 90f, garden);
            }

            Place("SM_Env_Tree_01", new Vector3(-15.8f, 0f, gardenZ - 1f), 0f, garden);
            Place("SM_Env_Tree_02", new Vector3(15.8f, 0f, gardenZ - 1.5f), 90f, garden);
            Place("SM_Env_FlowerPatch_01", new Vector3(-11.5f, 0f, fenceZ + 0.9f), 0f, garden);
            Place("SM_Env_FlowerPatch_02", new Vector3(11.5f, 0f, fenceZ + 0.9f), 0f, garden);
            Place("SM_Env_FlowerPatch_03", new Vector3(-5.5f, 0f, fenceZ + 0.8f), 0f, garden);
            Place("SM_Env_Bush_03", new Vector3(-2.6f, 0f, -13.38f), 0f, garden);
            Place("SM_Env_Bush_03", new Vector3(15.75f, 0f, -10.38f), 179f, garden);
            Place("SM_Env_Bush_03", new Vector3(15.5f, 0f, -6.98f), 51f, garden);
            Place("SM_Env_Bush_01", new Vector3(3.4f, 0f, fenceZ + 1f), 0f, garden);
            Place("SM_Env_Bush_04", new Vector3(7.2f, 0f, fenceZ + 0.9f), 40f, garden);
            Place("SM_Prop_Streetlamp_01", new Vector3(-9f, 0f, -13.18f), 0f, garden);
            Place("SM_Prop_Streetlamp_01", new Vector3(9f, 0f, -11.6f), 0f, garden);

            // Le fond du jardin : les agrès de la petite sœur, qui remplissent la bande
            // basse tout en restant cohérents avec un jardin de pension.
            Place("SM_Prop_Obstacle_TubeJump_01", new Vector3(-12.2f, 0f, fenceZ + 2.4f), 20f, garden);
            Place("SM_Prop_Obstacle_Jump_01", new Vector3(-0.2f, 0f, -11.02f), 90f, garden);
            Place("SM_Prop_Obstacle_Poles_01", new Vector3(5.4f, 0f, fenceZ + 2.8f), 0f, garden);
            Place("SM_Prop_House_01", new Vector3(12.4f, 0f, fenceZ + 2.6f), 15f, garden);
            Place("SM_Prop_ParkBench_01", new Vector3(-6.4f, 0f, -12.28f), 0f, garden);

            // Le centre du jardin restait une étendue verte lisse. La pataugeoire lui
            // donne un point de mire, l'allée relie la maison au parcours, et les touffes
            // d'herbe cassent l'uniformité du plan : c'est elle qui faisait « vide »,
            // bien plus que le manque de gros objets.
            MakePlaySpot("SM_Prop_Pool_Child_01", "la pataugeoire",
                // 1,10 m de recul : la pataugeoire fait 2,10 m de large, et à 0,60 le
                // point de sortie du franchissement retombait dans sa propre margelle.
                // Le chien aurait fini sa traversée dans le rebord.
                new Vector3(-0.96f, 0f, -6.12f), 0f, garden, standoff: 1.1f,
                height: 0f);
            Place("SM_Prop_Outdoor_Table_01", new Vector3(-11.51f, 0f, -4.99f), 15f, garden);

            // Plus d'allée de dalles : retirée à la main dans l'éditeur. Elle coupait la
            // pelouse en deux dans l'axe de la caméra et se lisait comme un autocollant.
            // Les bordures d'herbe qui la longeaient tombent d'elles-mêmes, ScatterGarden
            // les posant le long de l'allée.

            // Le semis de touffes est plus bas, dans ScatterGarden, et il n'y en a plus
            // qu'un. Celui qui était ici posait ses soixante-quatre touffes à l'aveugle et
            // à taille pleine, et le second passait derrière en ajouter autant en les
            // évitant : deux semis pour une pelouse, dont un seul savait ce qu'il y avait
            // déjà et lequel devait rester ras.

            // --- L'arrière-plan, derrière et sur les côtés du bâtiment. ---
            // Le cadre voit jusqu'à z = +9 et x = ±17, soit au-delà des murs. Un terrain
            // vert nu à cet endroit se lit comme une dalle qui flotte ; une haie ferme la
            // vue et les arbres donnent l'échelle.
            var backdrop = new GameObject("Arrière-plan").transform;
            backdrop.SetParent(building, false);

            var hedges = new[] { "SM_Env_Hedge_01", "SM_Env_Hedge_02", "SM_Env_Hedge_03" };
            var index = 0;

            for (var x = -19f; x <= 19f; x += 2f)
            {
                Place(hedges[index++ % hedges.Length], new Vector3(x, 0f, 12.5f), 0f, backdrop);
            }

            var backTrees = new[] { "SM_Env_Tree_Tall_01", "SM_Env_Tree_Pine_01",
                                    "SM_Env_Tree_Large_01", "SM_Env_Tree_Tall_02" };

            for (var i = 0; i < backTrees.Length; i++)
            {
                var x = -13f + i * 8.6f;
                Place(backTrees[i], new Vector3(x, 0f, 15f + (i % 2) * 1.4f), i * 55f, backdrop);
            }

            // Ce qu'on voit **par les fenêtres** du mur du fond, entre celui-ci (z = 5) et
            // la haie (z = 12,5). Les deux chambres du milieu donnent sur les enclos, qui
            // occupent x ∈ [-5 ; 5] ; l'accueil et les deux chambres de bout n'avaient que
            // de l'herbe rase en face, et une fenêtre qui ouvre sur rien est pire qu'un mur
            // plein. Les massifs sont donc posés face à ces percements-là.
            Place("SM_Env_Tree_02", new Vector3(-7.4f, 0f, 9.2f), 25f, backdrop);
            Place("SM_Env_Bush_01", new Vector3(-6.2f, 0f, 7.4f), 0f, backdrop);
            Place("SM_Env_Bush_03", new Vector3(-8.6f, 0f, 7.1f), 60f, backdrop);
            Place("SM_Env_FlowerPatch_02", new Vector3(-6.8f, 0f, 6.3f), 0f, backdrop);
            Place("SM_Env_Tree_03", new Vector3(9.6f, 0f, 9.4f), 140f, backdrop);
            Place("SM_Env_Bush_04", new Vector3(8.4f, 0f, 7.3f), 30f, backdrop);
            Place("SM_Env_Bush_02", new Vector3(10.8f, 0f, 7f), 0f, backdrop);
            Place("SM_Env_FlowerPatch_01", new Vector3(8.9f, 0f, 6.2f), 0f, backdrop);
            Place("SM_Env_Tree_01", new Vector3(-12.4f, 0f, 8.6f), 70f, backdrop);
            Place("SM_Env_Bush_04", new Vector3(-11f, 0f, 7f), 15f, backdrop);
            Place("SM_Env_FlowerPatch_03", new Vector3(-12.2f, 0f, 6.4f), 0f, backdrop);

            // Une seconde rangée de haie, décalée d'un mètre pour couvrir les joints de la
            // première. Le rayon qui passe par le haut d'une fenêtre arrive à z = 12,5 vers
            // 2,00 m de haut : au-dessus d'une haie isolée, il restait une bande de ciel, et
            // c'est exactement là que le bleu du fond touchait le vert du sol.
            for (var x = -18f; x <= 20f; x += 2f)
            {
                Place(hedges[index++ % hedges.Length], new Vector3(x, 0f, 14.2f), 0f, backdrop);
            }

            // Les côtés, sinon le bâtiment se termine dans le vide à gauche et à droite.
            //
            // Le bord droit se calcule, il ne se code plus en dur : ces arbres étaient à
            // 18,5 quand la façade s'arrêtait à 15, et l'ajout de la salle d'élevage l'a
            // poussée à 20 — l'arbre s'est retrouvé **planté au milieu de la pièce**, à
            // couper la vue en deux. Toute travée ajoutée à droite le repoussera d'elle-même.
            var rightEdge = floorRight + 1.5f;

            Place("SM_Env_Tree_Pine_02", new Vector3(-18.5f, 0f, 2f), 0f, backdrop);
            Place("SM_Env_Tree_03", new Vector3(rightEdge + 1f, 0f, 2.5f), 120f, backdrop);
            Place("SM_Env_Bush_02", new Vector3(-17f, 0f, -2f), 0f, backdrop);
            Place("SM_Env_Bush_04", new Vector3(rightEdge, 0f, -1.6f), 40f, backdrop);

            // --- Ce qui a été placé à la main dans l'éditeur, puis relevé et porté ici. ---
            //
            // La scène est reconstruite par ce fichier à chaque fois : tout ce qu'on y
            // déplace à la souris disparaît au rebuild suivant. Ces positions ont donc été
            // relevées objet par objet dans la scène sauvegardée et réécrites ici, pour
            // qu'elles survivent. Voir DumpActiveScene et SceneInventory.
            //
            // La hauteur compte autant que le reste : le lierre est accroché à la clôture
            // et aux pins, pas posé au sol.
            var placedByHand = new (string prefab, float x, float y, float z)[]
            {
                ("SM_Gen_Env_Bush_01",        15.39f, 0.12f, -13.43f),
                ("SM_Gen_Env_Bush_Large_02",  11.66f, 0.45f, -14.59f),
                ("SM_Gen_Env_Flowers_03",      2.30f, 0.02f, -11.91f),
                ("SM_Gen_Env_Flowers_04",     13.36f, 0.07f, -13.20f),
                ("SM_Gen_Env_Flowers_05",     -1.70f, 0.04f, -13.17f),
                ("SM_Gen_Env_Flowers_05",     15.07f, 0.04f, -11.58f),
                ("SM_Gen_Env_Flowers_05",      1.41f, 0.04f, -13.26f),
                ("SM_Gen_Env_Flowers_06",     14.42f, 0.04f, -12.29f),
                ("SM_Gen_Env_Flowers_07",      2.00f, 0.04f, -13.22f),
                ("SM_Gen_Env_Ivy_02",         -3.83f, 4.27f, -36.02f),
                ("SM_Gen_Env_Ivy_02",         -9.30f, 2.34f, -15.40f),
                ("SM_Gen_Env_Ivy_03",          6.50f, 4.35f, -47.79f),
                ("SM_Gen_Env_Ivy_12",          4.55f, 0.76f, -13.44f),
                ("SM_Gen_Env_Ivy_12",         -7.03f, 0.76f, -13.62f),
                ("SM_Gen_Env_Ivy_12",         13.91f, 0.76f, -13.61f),
                ("SM_Gen_Env_Ivy_12",          7.50f, 0.76f, -13.70f),
                ("SM_Gen_Env_Ivy_13",          0.10f, 1.73f, -14.39f),
                ("SM_Gen_Env_Ivy_13",         -5.13f, 1.73f, -14.12f),
                ("SM_Gen_Env_Ivy_Draped_01",   6.24f, 1.38f, -13.69f),
                ("SM_Gen_Env_Ivy_Draped_01",   2.66f, 1.38f, -14.36f),
                ("SM_Gen_Env_Ivy_Draped_01",  -3.42f, 1.38f, -13.90f),
                ("SM_Gen_Env_Ivy_Draped_03",  -3.83f, 0.41f, -12.91f),
                ("SM_Gen_Env_Leaves_01",     -10.25f, -0.03f, -5.27f),
                ("SM_Gen_Env_Leaves_01",       1.81f, -0.02f, -13.92f),
                ("SM_Gen_Env_Log_01",         14.95f, 0.57f, -9.08f),
                ("SM_Gen_Env_Rock_06",       -17.59f, 0.20f, -14.17f),
                ("SM_Gen_Env_Tree_Pine_01",   -1.47f, 0.16f, -13.89f),
                ("SM_Gen_Env_Tree_Pine_02",    6.72f, 0.15f, -14.00f),
                ("SM_Gen_Env_Tree_Pine_02",  -11.26f, 0.15f, -14.23f),
                ("SM_Gen_Env_Tree_Pine_03",    3.04f, 0.19f, -13.80f),
                ("SM_Gen_Env_Tree_Pine_03",  -15.07f, 0.19f, -14.11f),
                ("SM_Gen_Env_Tree_Pine_03",   -7.71f, 0.19f, -14.37f),
                ("SM_Gen_Env_Twig_02",         6.05f, -0.01f, -11.83f)
            };

            foreach (var item in placedByHand)
            {
                Place(item.prefab, new Vector3(item.x, item.y, item.z), 0f, garden);
            }

            // Les collines du lointain, posées bien au-delà de la clôture : elles ferment
            // l'horizon sous le ciel uni, là où le terrain se terminait dans le vide.
            var hills = new (string prefab, float x, float z)[]
            {
                ("SM_Gen_Env_Hill_02",   9.10f, -44.50f),
                ("SM_Gen_Env_Hill_03", -18.74f, -53.67f),
                ("SM_Gen_Env_Hill_04", -45.91f, -26.35f),
                ("SM_Gen_Env_Hill_05",  38.76f, -27.87f),
                ("SM_Gen_Env_Hill_05", -36.14f, -46.34f),
                ("SM_Gen_Env_Hill_05",  34.29f, -47.23f)
            };

            foreach (var hill in hills)
            {
                Place(hill.prefab, new Vector3(hill.x, -0.05f, hill.z), 0f, backdrop);
            }

            // Le jardin est la zone la plus vide de la scène, et de loin : 0,26 objet au
            // mètre carré contre 1,70 dans la salle de bain, qui est la seule pièce dont
            // personne ne s'est jamais plaint. Le garnissage se cale donc sur elle plutôt
            // que sur une impression. Voir DecorProbe.
            ScatterGarden(garden, fenceZ, gardenZ, gardenHalf);

            // Et le vent, sur tout ce qui est feuillu, jardin comme arrière-plan.
            InstallAmbientLife(garden, backdrop);

            // Caméra tactile.
            var cameraObject = new GameObject("Camera pension");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            // Brume claire et à peine bleutée, plus un ciel de vacances saturé. Le fond
            // n'apparaît qu'en liseré au-dessus des haies, par les fenêtres du mur du
            // fond : un cyan à 52 % de saturation y créait une arête franche contre le
            // vert du terrain, ce qui est précisément le raccord qu'on veut faire
            // disparaître. À 10 % de saturation, la jonction se lit comme un lointain.
            camera.backgroundColor = new Color(0.72f, 0.77f, 0.80f);
            camera.fieldOfView = 45f;

            // Plans de coupe calés sur l'emprise réelle de la scène, et non laissés aux
            // valeurs par défaut de Unity.
            //
            // C'est le rapport entre les deux qui fixe la précision du tampon de
            // profondeur, et cette précision se répartit de façon très inégale : presque
            // tout se joue près du plan proche. Un plan lointain huit fois trop grand coûte
            // donc huit fois la précision là où l'on regarde.
            //
            // Mesuré : le coin le plus éloigné de la pension est à 99 m de la caméra, qui
            // était réglée pour voir à 1000 — un rapport de 3333 au lieu de 433. Sur un PC
            // et son tampon de 24 bits, ça passe inaperçu ; sur un téléphone, souvent à 16,
            // les surfaces voisines se disputent le pixel d'une image à l'autre et **les
            // murs grouillent**.
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 130f;

            // Cadrage **mesuré**, pas choisi à vue. À 45° d'inclinaison, la bande de sol
            // visible allait de z = -11 à z = +23 alors que le bâtiment s'arrête à z = +5 :
            // le haut du cadre partait très loin dans le vide. À 60°, elle va de -13 à +9,
            // soit exactement le jardin, la maison, et rien de plus.
            camera.transform.position = new Vector3(0f, 19f, -16f);
            camera.transform.LookAt(new Vector3(0f, 0f, -5f));
            cameraObject.AddComponent<AudioListener>();
            var rig = cameraObject.AddComponent<CameraRig>();

            // Le site fait vingt-trois mètres de profondeur : aucun cadrage fixe ne peut
            // montrer le jardin et le chenil avec la même lisibilité, le fond se comprime
            // toujours. On garde donc la maison et le jardin au repos, et le chenil se
            // découvre en faisant glisser la vue. Les bornes doivent englober la position
            // de repos, sinon le premier glissement fait sauter la caméra.
            var rigSo = new SerializedObject(rig);
            rigSo.FindProperty("boundsX").vector2Value = new Vector2(-9f, 9f);
            rigSo.FindProperty("boundsZ").vector2Value = new Vector2(-18f, -3f);
            rigSo.ApplyModifiedPropertiesWithoutUndo();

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

            // L'ordre doit être exactement celui des ancres : le runner apparie les deux
            // tableaux par indice, et un décalage enverrait les chiens dans la mauvaise
            // pièce sans la moindre erreur.
            var orderedRooms = new List<RoomDefinition>(pensionRooms);
            orderedRooms.AddRange(kennelRooms);

            WriteArray(so.FindProperty("roomDefinitions"), orderedRooms.ToArray());
            WriteArray(so.FindProperty("decorItems"), decor.ToArray());
            WriteArray(so.FindProperty("accessories"), accessories.ToArray());
            WriteArray(so.FindProperty("roomAnchors"), anchors.ToArray());

            // Le point où se tient un chien sorti au jardin : devant les obstacles, assez
            // en avant pour qu'on ait la place de lancer une balle derrière lui.
            var gardenSpot = new GameObject("Ancrage jardin").transform;
            gardenSpot.SetParent(garden, false);
            // Reculé dans la bande dégagée, et non posé devant la maison.
            //
            // À gardenZ + 2,6 il ne restait que 71 cm de dégagement autour de lui, contre
            // 4,50 m que la promenade demandait : le balayage du sol donne la plus grande
            // zone libre au fond du jardin, rayon 2,25 m centrée en (-6,75 ; -9,30). On
            // garde x = 0 pour que les cinq couloirs restent centrés sur la largeur, et on
            // prend la profondeur mesurée. Voir GardenFreeSpace.
            gardenSpot.position = new Vector3(0f, 0f, -9.3f);
            so.FindProperty("gardenAnchor").objectReferenceValue = gardenSpot;
            so.ApplyModifiedPropertiesWithoutUndo();

            BuildToolShelf(camera, rig, runner);

            // L'aménagement, pièce par pièce. Il ne peut être câblé qu'ici : les surfaces
            // sont relevées tout au long de la construction, mais le runner n'existe qu'à
            // la fin. Les enclos n'ont ni panneau de mur ni dalle — ils sont grillagés et
            // posés sur l'herbe — donc rien à repeindre, mais tout à décorer.
            // L'écran d'aménagement a besoin du trio identifiant / repère / afficheur pour
            // chaque pièce décorable. L'accueil et la salle de bain en sont exclus : sans
            // RoomDefinition, ils n'ont pas d'état à modifier.
            var furnishable = new List<(string RoomId, Transform Anchor, RoomFurnishing View)>();

            for (var i = 0; i < roomCount; i++)
            {
                furnishable.Add((pensionRooms[i].RoomId, anchors[i],
                    BuildFurnishing(runner, pensionRooms[i].RoomId, anchors[i], surfaces)));
            }

            for (var i = 0; i < kennelRooms.Count; i++)
            {
                furnishable.Add((kennelRooms[i].RoomId, anchors[roomCount + i],
                    BuildFurnishing(runner, kennelRooms[i].RoomId, anchors[roomCount + i], surfaces)));
            }

            BuildFurnishing(runner, lobbyId, lobbyAnchor, surfaces);
            BuildFurnishing(runner, bathroomId, bathAnchor, surfaces);
            BuildFurnishing(runner, nurseryId, nurseryAnchor, surfaces);

            // ----------------------------------------------------------------
            // Les points de vue, une pièce à la fois. C'est le cadrage de la
            // référence : caméra **dans** la pièce, à hauteur d'homme, en
            // trois-quarts, et le chien occupe un bon tiers de l'image.
            // ----------------------------------------------------------------
            var views = new GameObject("Points de vue").transform;
            var viewpoints = new List<Transform>();

            viewpoints.Add(MakeViewpoint("Accueil", new Vector3(lobbyX, 2.6f, -2.2f),
                new Vector3(lobbyX, 0.6f, 2.8f), views));

            for (var i = 0; i < roomCount; i++)
            {
                var x = left + roomSize * (i + 0.5f);
                viewpoints.Add(MakeViewpoint($"Chambre {i + 1}", new Vector3(x, 2.6f, -2.2f),
                    new Vector3(x, 0.4f, 2.6f), views));
            }

            viewpoints.Add(MakeViewpoint("Salle de bain", new Vector3(bathX, 2.6f, -2.2f),
                new Vector3(bathX, 0.5f, 2.6f), views));

            // La salle d'élevage suit la salle de bain dans la visite : les flèches
            // parcourent la rangée de gauche à droite, et elle en est le dernier maillon.
            viewpoints.Add(MakeViewpoint("Élevage", new Vector3(nurseryX, 2.6f, -2.2f),
                new Vector3(nurseryX, 0.5f, 2.6f), views));

            // Les enclos sont **derrière** le mur du fond du bâtiment. Le point de vue était
            // posé 1,4 m en deçà de leur entrée, donc du mauvais côté de ce mur : le rayon
            // tiré dans son axe le heurtait à 1,3 m, et on ne voyait qu'une cloison. Mesuré.
            // Il passe donc à l'intérieur de l'enclos, au premier tiers, et regarde vers le
            // fond — le chien est entre les deux.
            for (var i = 0; i < kennelRooms.Count; i++)
            {
                var x = kennelLeft + roomSize * (i + 0.5f);
                viewpoints.Add(MakeViewpoint($"Chenil {i + 1}",
                    new Vector3(x, 2.6f, kennelZ + kennelDepth * 0.15f),
                    new Vector3(x, 0.4f, kennelZ + kennelDepth * 0.85f), views));
            }

            // Trois points de vue et non un seul : le jardin fait vingt-quatre mètres de
            // large, l'agility s'étale d'un bout à l'autre, et une seule vue d'ensemble
            // rendait chaque obstacle minuscule. On le parcourt donc aux flèches, comme le
            // reste de la pension, et le chien y garde sa taille.
            for (var i = -1; i <= 1; i++)
            {
                var x = i * 7.5f;
                var label = i < 0 ? "Jardin ouest" : i > 0 ? "Jardin est" : "Jardin";

                viewpoints.Add(MakeViewpoint(label, new Vector3(x, 2.9f, -3.4f),
                    new Vector3(x, 0.3f, gardenZ + 0.5f), views));
            }

            var tour = views.gameObject.AddComponent<Menu.RoomTour>();
            var tourSo = new SerializedObject(tour);
            tourSo.FindProperty("rig").objectReferenceValue = rig;
            WriteArray(tourSo.FindProperty("viewpoints"), viewpoints.ToArray());

            // On démarre à l'accueil, comme la référence : c'est là qu'on comprend quoi
            // faire, et c'est là qu'arrivent les clients.
            tourSo.FindProperty("startIndex").intValue = 0;
            tourSo.ApplyModifiedPropertiesWithoutUndo();

            // Les flèches, sans lesquelles la visite ne démarre jamais : le composant
            // ci-dessus sait changer de pièce, mais rien d'autre ne l'appelle.
            var navObject = new GameObject("Navigation des pièces");
            navObject.transform.SetParent(canvasObject.transform, false);
            var nav = navObject.AddComponent<RoomNavUI>();
            var navSo = new SerializedObject(nav);
            navSo.FindProperty("tour").objectReferenceValue = tour;
            navSo.FindProperty("runner").objectReferenceValue = runner;
            navSo.ApplyModifiedPropertiesWithoutUndo();

            var deskObject = new GameObject("Clients");
            var desk = deskObject.AddComponent<People.VisitorDesk>();
            var deskSo = new SerializedObject(desk);
            deskSo.FindProperty("runner").objectReferenceValue = runner;
            deskSo.FindProperty("breeds").objectReferenceValue = breeds;
            deskSo.FindProperty("pool").objectReferenceValue = pool;
            deskSo.FindProperty("humanPrefab").objectReferenceValue = humanPrefab;
            deskSo.FindProperty("entrance").objectReferenceValue = visitorAnchor;
            deskSo.FindProperty("counter").objectReferenceValue = counterAnchor;
            deskSo.ApplyModifiedPropertiesWithoutUndo();

            var receptionObject = new GameObject("Accueil");
            receptionObject.transform.SetParent(canvasObject.transform, false);
            var reception = receptionObject.AddComponent<ReceptionUI>();
            var receptionSo = new SerializedObject(reception);
            receptionSo.FindProperty("runner").objectReferenceValue = runner;
            receptionSo.ApplyModifiedPropertiesWithoutUndo();

            var sheetSo = new SerializedObject(sheet);
            sheetSo.FindProperty("runner").objectReferenceValue = runner;
            sheetSo.ApplyModifiedPropertiesWithoutUndo();

            // --- Les trois écrans ajoutés récemment. ---
            // Ils compilaient et passaient leurs tests depuis un moment sans être joignables
            // en jouant : personne ne les construisait ici, et un écran absent de la scène
            // ne produit aucune erreur — il n'existe simplement pas. C'est l'angle mort de
            // tout ce qui se vérifie par test unitaire.
            var dressageObject = new GameObject("Dressage");
            dressageObject.transform.SetParent(canvasObject.transform, false);
            var dressage = dressageObject.AddComponent<UI.DressageUI>();
            var dressageSo = new SerializedObject(dressage);
            dressageSo.FindProperty("runner").objectReferenceValue = runner;
            dressageSo.ApplyModifiedPropertiesWithoutUndo();

            // Le dressage s'ouvre depuis la fiche du chien : c'est là qu'on choisit sur
            // quel chien on travaille, et l'écran n'a de sens que sur un chien donné.
            sheetSo = new SerializedObject(sheet);
            sheetSo.FindProperty("dressage").objectReferenceValue = dressage;
            sheetSo.ApplyModifiedPropertiesWithoutUndo();

            var codexObject = new GameObject("Carnet");
            codexObject.transform.SetParent(canvasObject.transform, false);
            var codex = codexObject.AddComponent<UI.CodexUI>();
            var codexSo = new SerializedObject(codex);
            codexSo.FindProperty("runner").objectReferenceValue = runner;
            codexSo.ApplyModifiedPropertiesWithoutUndo();

            var offlineObject = new GameObject("Gains hors ligne");
            offlineObject.transform.SetParent(canvasObject.transform, false);
            var offline = offlineObject.AddComponent<UI.OfflineEarningsUI>();
            var offlineSo = new SerializedObject(offline);
            offlineSo.FindProperty("runner").objectReferenceValue = runner;
            offlineSo.ApplyModifiedPropertiesWithoutUndo();

            var hudObject = new GameObject("Bandeau");
            hudObject.transform.SetParent(canvasObject.transform, false);
            var hud = hudObject.AddComponent<HudUI>();
            var hudSo = new SerializedObject(hud);
            hudSo.FindProperty("runner").objectReferenceValue = runner;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            var stayEndObject = new GameObject("Départs");
            stayEndObject.transform.SetParent(canvasObject.transform, false);
            var stayEnd = stayEndObject.AddComponent<StayEndUI>();
            var stayEndSo = new SerializedObject(stayEnd);
            stayEndSo.FindProperty("runner").objectReferenceValue = runner;
            stayEndSo.ApplyModifiedPropertiesWithoutUndo();

            var shopObject = new GameObject("Boutique");
            shopObject.transform.SetParent(canvasObject.transform, false);
            var shop = shopObject.AddComponent<FurnishingUI>();
            var shopSo = new SerializedObject(shop);
            shopSo.FindProperty("runner").objectReferenceValue = runner;
            shopSo.FindProperty("cameraRig").objectReferenceValue = rig;
            shopSo.FindProperty("worldCamera").objectReferenceValue = camera;

            var roomsProperty = shopSo.FindProperty("rooms");
            roomsProperty.arraySize = furnishable.Count;

            for (var i = 0; i < furnishable.Count; i++)
            {
                var element = roomsProperty.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("roomId").stringValue = furnishable[i].RoomId;
                element.FindPropertyRelative("anchor").objectReferenceValue = furnishable[i].Anchor;
                element.FindPropertyRelative("furnishing").objectReferenceValue = furnishable[i].View;
            }

            shopSo.ApplyModifiedPropertiesWithoutUndo();

            // La porte de la salle d'élevage. Le même composant tient les deux côtés du
            // passage : ici il n'a que son bouton, et il ne le montre que lorsqu'on se
            // tient dans la salle — d'où le repère et la caméra, qui lui disent où on est.
            var breedingObject = new GameObject("Porte de l'élevage");
            breedingObject.transform.SetParent(canvasObject.transform, false);
            var breeding = breedingObject.AddComponent<BreedingUI>();
            var breedingSo = new SerializedObject(breeding);
            breedingSo.FindProperty("runner").objectReferenceValue = runner;
            breedingSo.FindProperty("roomAnchor").objectReferenceValue = nurseryAnchor;
            breedingSo.FindProperty("worldCamera").objectReferenceValue = camera;
            breedingSo.ApplyModifiedPropertiesWithoutUndo();

            // Le menu unique du coin bas droit, qui remplace les trois portes séparées du
            // carnet, de la boutique et de l'élevage. Construit **en dernier** : il doit
            // connaître les trois écrans, et il doit se dessiner au-dessus d'eux.
            //
            // « Il y a des boutons de partout » était fondé, et l'un d'eux était même
            // posé exactement sous un autre : le carnet et l'onglet du chien occupaient
            // tous deux le coin bas gauche, aux mêmes coordonnées.
            var menuObject = new GameObject("Menu");
            menuObject.transform.SetParent(canvasObject.transform, false);
            var menu = menuObject.AddComponent<UI.PensionMenuUI>();
            var menuSo = new SerializedObject(menu);
            menuSo.FindProperty("runner").objectReferenceValue = runner;
            menuSo.FindProperty("codex").objectReferenceValue = codex;
            menuSo.FindProperty("shop").objectReferenceValue = shop;
            menuSo.FindProperty("breedingDoor").objectReferenceValue = breeding;
            menuSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);

            Debug.Log($"[Pension] Scène enregistrée : {ScenePath}. " +
                      $"{rooms.Count} chambres, {decor.Count} décorations au catalogue.");
        }

        /// <summary>
        /// Les surfaces d'une pièce que sa peinture peut colorer. Deux lots séparés parce
        /// que <see cref="RoomState"/> retient deux couleurs distinctes, murs et sol.
        /// </summary>
        private class RoomSurfaces
        {
            public readonly List<Renderer> Walls = new List<Renderer>();
            public readonly List<Renderer> Floor = new List<Renderer>();
        }

        private static void AddRenderers(List<Renderer> into, GameObject instance)
        {
            if (instance == null)
            {
                return;
            }

            into.AddRange(instance.GetComponentsInChildren<Renderer>(true));
        }

        /// <summary>
        /// Crée le repère d'une pièce. Même convention que les ancrages des chambres, tournés
        /// à 180° : leur +Z local pointe vers le couloir, donc vers la caméra, ce qui rend
        /// une position locale lisible depuis le point de vue de la joueuse.
        /// </summary>
        private static Transform MakeRoomAnchor(Transform parent, Vector3 position)
        {
            var anchor = new GameObject("Ancrage").transform;
            anchor.SetParent(parent, false);
            anchor.position = position;
            anchor.rotation = Quaternion.Euler(0f, 180f, 0f);
            return anchor;
        }

        /// <summary>
        /// Pose le composant qui rend visible l'aménagement d'une pièce, et lui donne son
        /// repère et ses surfaces. Sans lui, une décoration achetée et affectée à une pièce
        /// n'apparaît nulle part.
        /// </summary>
        private static RoomFurnishing BuildFurnishing(PensionRunner runner, string roomId,
            Transform anchor, Dictionary<string, RoomSurfaces> surfaces)
        {
            if (anchor == null)
            {
                Debug.LogWarning($"[Pension] Pas d'ancrage pour « {roomId} », aménagement non câblé.");
                return null;
            }

            var host = new GameObject("Aménagement");
            host.transform.SetParent(anchor, false);

            var furnishing = host.AddComponent<RoomFurnishing>();
            var so = new SerializedObject(furnishing);
            so.FindProperty("runner").objectReferenceValue = runner;
            so.FindProperty("roomId").stringValue = roomId;
            so.FindProperty("anchor").objectReferenceValue = anchor;

            var found = surfaces.TryGetValue(roomId, out var room) ? room : new RoomSurfaces();
            WriteArray(so.FindProperty("wallRenderers"), found.Walls.ToArray());
            WriteArray(so.FindProperty("floorRenderers"), found.Floor.ToArray());
            WriteArray(so.FindProperty("lockedProps"), LockedProps());
            so.ApplyModifiedPropertiesWithoutUndo();
            return furnishing;
        }

        /// <summary>
        /// De quoi condamner une pièce qu'on n'a pas encore ouverte.
        ///
        /// Le panneau vient en tête : <see cref="RoomFurnishing"/> pose le premier objet en
        /// plein cadre, et « à vendre » est le seul de ces objets qui dise à lui seul que
        /// la pièce est à prendre. Les cartons encombrent ensuite le devant, ce qui se lit
        /// comme un passage barré. Les enclos du chenil n'ont ni mur ni dalle à assombrir,
        /// donc pour eux ces objets sont le seul signe : ils ne sont pas décoratifs.
        /// </summary>
        private static Object[] LockedProps() => new Object[]
        {
            LoadPrefab("SM_Prop_ForSaleSign_01"),
            LoadPrefab("SM_Prop_CardboardBox_01"),
            LoadPrefab("SM_Prop_CardboardBox_03"),
            LoadPrefab("SM_Prop_CardboardBox_05"),
            LoadPrefab("SM_Prop_LaundryBox_01")
        };

        /// <summary>Charge un prefab sans l'instancier, à la différence de <c>Place</c>.</summary>
        private static GameObject LoadPrefab(string prefabName)
        {
            foreach (var guid in AssetDatabase.FindAssets($"{prefabName} t:Prefab"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);

                if (Path.GetFileNameWithoutExtension(path) == prefabName &&
                    path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
                {
                    return AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }
            }

            Debug.LogWarning($"[Pension] Prefab introuvable : {prefabName}");
            return null;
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

        /// <summary>
        /// Les matériaux de sol, choisis par la mesure et non à l'œil.
        ///
        /// La dalle du kit sort par défaut sur l'atlas « 01_A », dont la zone d'UV du sol
        /// est un tapis rouge : mesuré à **48 % de saturation**, sur la moitié de l'écran,
        /// quand la référence n'admet aucune couleur vive au-delà de 3 % de l'image. Une
        /// teinte ne pouvait pas le sauver — un multiplicateur assombrit, il ne désature
        /// pas.
        ///
        /// Les douze atlas du pack ont donc été échantillonnés sur cette même zone d'UV,
        /// en relevant à la fois la couleur moyenne et l'écart-type, parce que la moyenne
        /// seule ne distingue pas une surface calme d'un damier :
        ///
        ///   01_A  teinte 010°  sat 48 %  clarté 46 %  contraste 01   ← le tapis rouge
        ///   01_B  teinte 300°  sat 00 %  clarté 54 %  contraste 27   ← damier
        ///   02_B  teinte 027°  sat 45 %  clarté 60 %  contraste 13
        ///   03_A  teinte 030°  sat 07 %  clarté 72 %  contraste 01   ← retenu
        ///   03_C  teinte 048°  sat 13 %  clarté 74 %  contraste 00
        ///   04_A  teinte 015°  sat 14 %  clarté 33 %  contraste 01
        ///
        /// « 03_A » gagne sur les quatre critères à la fois : chaud, presque désaturé,
        /// clair, uni. C'est la gamme crème de la référence.
        /// </summary>
        private static Material BuildFloorMaterial() =>
            CloneAtlas("PolygonTown_03_A", "M_SolPension", new Color(1f, 0.97f, 0.92f));

        /// <summary>
        /// Le sol de la salle de bain garde le damier de l'atlas « 01_B », seul motif
        /// franc du lot. Un carrelage à damier est ce qu'on attend d'une salle d'eau,
        /// alors que son contraste de 27 serait bruyant sur toute la pension.
        /// </summary>
        private static Material BuildBathroomFloorMaterial() =>
            CloneAtlas("PolygonTown_01_B", "M_SolSalleDeBain", new Color(0.96f, 0.93f, 0.87f));

        private static Material CloneAtlas(string source, string name, Color tint)
        {
            var atlas = FindMaterial(source);

            if (atlas == null)
            {
                return null;
            }

            var material = new Material(atlas) { name = name };
            material.SetColor("_BaseColor", tint);

            // On écrase toujours le même fichier. Passer par un chemin unique en semait un
            // de plus à chaque reconstruction, et le constructeur est fait pour tourner en
            // boucle : « M_SolPension 1 », « 2 », et ainsi de suite jusqu'à saturation.
            var path = $"Assets/_Project/Settings/{name}.mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(material, path);

            return material;
        }

        private static Material FindMaterial(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets($"{name} t:Material"))
            {
                var assetPath = AssetDatabase.GUIDToAssetPath(guid);

                if (Path.GetFileNameWithoutExtension(assetPath) == name)
                {
                    return AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                }
            }

            return null;
        }

        /// <summary>Repeint tous les renderers d'un objet posé.</summary>
        private static void Paint(GameObject instance, Material material)
        {
            if (instance == null || material == null)
            {
                return;
            }

            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterial = material;
            }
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
            // L'ambiant du haut était franchement bleu (0,55 / 0,60 / 0,66) et refroidissait
            // tout ce que le soleil ne touchait pas, c'est-à-dire l'essentiel de l'intérieur
            // entre les cloisons. Il est ramené vers le neutre chaud de la référence, sans
            // baisser l'intensité : le problème n'était pas le niveau mais la teinte.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.61f, 0.62f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.53f, 0.50f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.34f, 0.30f, 0.25f);
        }

        /// <summary>
        /// Meuble la salle de bain. C'est la seule pièce qui avait son point de vue sans
        /// avoir son décor : la caméra se posait devant une chambre vide.
        ///
        /// Tout est calé sur le cadrage réel du point de vue, pas sur un plan de dessus.
        /// La caméra est à (centreX, 2,6, -2,2) et vise (centreX, 0,5, 2,6), soit 23,6°
        /// de plongée. Conséquences mesurées, à 45° de champ vertical et en 16/9 :
        /// le bas du cadre tombe sur le sol à z = 0,3, le haut coupe le mur du fond à
        /// 2,46 m, et la largeur visible passe de ±2,0 m devant à ±5,8 m au fond. Donc
        /// **la bande z ∈ [0,5 ; 5] est entièrement à l'écran sur toute la largeur**, et
        /// rien au-dessus de 2,46 m au fond ne sera jamais vu.
        /// </summary>
        /// <summary>
        /// Meuble la salle d'élevage : la nurserie de la pension.
        ///
        /// Mêmes bornes utiles que la salle de bain, et pour la même raison — l'épaisseur
        /// des cloisons part vers +X monde : 4,80 m de -2,30 à +2,50 autour de
        /// <paramref name="centreX"/>, et z de 0 à 5.
        ///
        /// La bande z &lt; 1,7 reste **libre jusqu'au couloir** : c'est par là qu'on aborde
        /// la pièce, et c'est là que s'affiche le bouton d'entrée dans la scène d'élevage.
        /// Rien de haut n'est posé devant, sinon le doigt viserait un meuble.
        ///
        /// Toutes les hauteurs viennent des bornes mesurées sur les prefabs ; le pack Town
        /// est à l'échelle d'une maison et ses pivots sont sur un bord ou au centre du
        /// volume, jamais au sol.
        /// </summary>
        private static void BuildNursery(Transform nursery, float centreX)
        {
            const float wallLeft = -2.3f;
            const float wallRight = 2.5f;
            const float wallBack = 5f;

            Vector3 P(float dx, float y, float z) => new Vector3(centreX + dx, y, z);

            // --- Le fond de la pièce, plein cadre. ---
            // Le panier de la portée, au centre du fond : c'est le sujet de la pièce.
            // Mesuré 1,25 × 0,38 × 0,93, pivot au sol et centré.
            Place("SM_Prop_Basket_01", P(0.1f, 0f, 4.30f), 8f, nursery);

            // Coussin dans le panier : pivot à mi-hauteur (-0,045 à 0,164), et le bord du
            // panier culmine à 0,379. Posé à 0,16 il s'y enfonce au lieu de flotter dessus.
            Place("SM_Prop_Pillow_01", P(0.1f, 0.16f, 4.30f), 8f, nursery);

            // Étagère combinée (1,15 × 1,85 × 0,46, demi-profondeur 0,231), tournée pour
            // ouvrir vers la pièce. Son dessus est mesuré à 1,845.
            // -1,68 et non -1,75 : l'étagère fait 1,15 de large, donc 0,575 de part et
            // d'autre de son pivot, et à -1,75 elle mordait de 2,5 cm dans le mur de gauche
            // (mesuré, contrôle d'emprise).
            Place("SM_Prop_Shelf_01_Combined", P(-1.68f, 0f, 4.72f), 180f, nursery);
            Place("SM_Prop_Laundry_Pile_01", P(-1.68f, 1.845f, 4.72f), 12f, nursery);

            // Commode : pivot centré en profondeur (±0,426) et 6,5 cm **sous** le sol
            // (min y = -0,065), d'où le relèvement, sinon elle s'enfonce.
            Place("SM_Prop_Drawers_01", P(1.95f, 0.065f, 4.52f), 180f, nursery);
            Place("SM_Prop_Book_Group_03", P(1.95f, 0.757f, 4.52f), -15f, nursery);

            // --- Mur de gauche. ---
            // Étagère murale : pivot **sur le dessus du plateau** (-0,351 à 0), matière
            // vers +Z local. La valeur en y est donc la hauteur du plateau.
            Place("SM_Gen_Prop_Shelf_01", P(wallLeft, 1.72f, 3.10f), 90f, nursery);
            Place("SM_Prop_Flowers_01", P(-2.08f, 1.72f, 2.85f), 15f, nursery);
            Place("SM_Prop_Book_Group_03", P(-2.10f, 1.72f, 3.35f), -25f, nursery);

            // Chauffage d'appoint : sa matière part de z = 0 à 0,39 d'un seul côté du
            // pivot ; tourné à 90° elle rentre dans la pièce depuis le mur de gauche.
            Place("SM_Prop_Heater_01", P(wallLeft, 0f, 1.90f), 90f, nursery);

            // --- Mur de droite. ---
            // Lampadaire : 1,69 m, pivot au sol, demi-emprise 0,21.
            Place("SM_Prop_LampStanding_01", P(wallRight - 0.26f, 0f, 4.30f), 0f, nursery);

            // Horloge : pivot au centre (±0,239), 5 cm d'épaisseur depuis le pivot, donc
            // posée pile sur la face du mur. À 2,15 elle occupe 1,91 à 2,39.
            Place("SM_Prop_Clock_01", P(0.95f, 2.15f, wallBack), 180f, nursery);

            // --- Les deux places, et l'avant de la pièce. ---
            // Un tapis par parent (2,13 × 1,00, pivot centré, 3 cm d'épaisseur), tournés
            // pour courir en profondeur : un chien fait 2,05 m de long.
            Place("SM_Prop_FloorMat_01", P(-1.20f, 0.01f, 2.60f), 90f, nursery);
            Place("SM_Prop_FloorMat_01", P(1.30f, 0.01f, 2.60f), 90f, nursery);

            Place("SM_Prop_PetBowl_01", P(-2.00f, 0f, 1.90f), 15f, nursery);
            Place("SM_Prop_PetBowl_02", P(2.15f, 0f, 1.90f), -15f, nursery);

            // Les jouets au premier plan : ce sont eux qui donnent la vie, pas les meubles.
            // Balle mesurée 0,10 de diamètre, pivot au centre, d'où le rayon en y.
            Place("SM_Prop_Ball_01", P(-0.65f, 0.05f, 1.20f), 0f, nursery);
            Place("SM_Prop_Toy_RubberBone_01", P(0.50f, 0.026f, 1.10f), 35f, nursery);
            Place("SM_Prop_Cushion_01", P(1.45f, 0.045f, 1.05f), 20f, nursery);

            // Les deux angles avant tombent dans les coins bas du cadre, là où le vide se
            // remarque le plus. Deux gabarits différents : la symétrie se voit autant.
            Place("SM_Prop_PotPlant_02", P(-2.05f, 0f, 0.70f), 0f, nursery);
            Place("SM_Prop_PotPlant_04", P(2.25f, 0f, 0.65f), 0f, nursery);
        }

        private static void BuildBathroom(Transform bathroom, float centreX, float roomSize)
        {
            // Les faces intérieures, mesurées puis corrigées par le contrôleur : le panneau
            // Synty fait 2,50 × 2,90 avec 0,20 m d'épaisseur, et cette épaisseur part vers
            // **+X monde** une fois le panneau tourné à 90°. Les deux cloisons latérales
            // sont posées à x = centreX ± 2,50, donc celle de gauche mange 20 cm *dans* la
            // pièce et celle de droite les rejette dehors. La salle de bain n'est pas
            // symétrique autour de centreX : 4,80 m utiles, de -2,30 à +2,50.
            //
            // Je l'avais d'abord lue à l'envers, et le contrôle « mur traversé » a sorti
            // sept objets collés au mur de gauche. C'est le seul sens vérifié.
            const float wallLeft = -2.3f;
            const float wallRight = 2.5f;
            const float wallBack = 5f;   // face intérieure du mur du fond

            Vector3 P(float dx, float y, float z) => new Vector3(centreX + dx, y, z);

            // --- Le fond de la pièce, plein cadre : c'est là que le regard tombe. ---
            // La douche occupe l'angle du fond à gauche. Mesurée à 2,37 m de haut, elle
            // reste sous les 2,46 m que le cadre laisse voir du mur du fond : c'est le
            // seul objet assez grand pour tenir cet angle sans être coupé.
            Place("SM_Prop_Shower_02", P(-1.55f, 0f, 4.25f), 0f, bathroom);
            Place("SM_Prop_Drain_01", P(-1.95f, 0.01f, 3.3f), 0f, bathroom);

            // La baignoire, au milieu de la pièce et non contre un mur : c'est elle qu'on
            // tape pour appeler un chien à laver, et c'est **la même** que celle de la
            // scène du bain. Un appel posé sur la douche marchait tout aussi bien, mais il
            // envoyait vers une baignoire qu'on n'avait jamais vue : ce qu'on désigne doit
            // être ce qui sert.
            // La baignoire est posée plus bas avec le reste du mobilier, et l'appel s'y
            // accroche là-bas. Il y en a eu deux pendant un moment — celle-ci, ajoutée en
            // même temps que l'appel, et l'autre qui existait depuis toujours à 7 cm — ce
            // qui donnait deux cuves imbriquées et leurs deux plans d'eau.

            // L'évier de buanderie sert de table de toilettage : 1,00 × 1,70 × 0,79, pivot
            // au sol, tourné à 180° pour que sa profondeur parte vers le mur.
            Place("SM_Prop_Laundry_Sink_01", P(0.25f, 0f, 4.55f), 180f, bathroom);
            Place("SM_Prop_RubbishBin_Small_01", P(-0.6f, 0f, 4.6f), 0f, bathroom);
            Place("SM_Prop_Shelf_01_Combined", P(1.92f, 0f, 4.72f), 180f, bathroom);

            // Les serviettes rangées sur le dessus de l'étagère, mesuré à 1,85 m : c'est
            // encore sous les 2,46 m visibles, donc elles se lisent.
            Place("SM_Prop_Laundry_Pile_01", P(1.92f, 1.85f, 4.72f), 12f, bathroom);

            // L'horloge comble le seul vide du mur du fond, entre l'évier et l'étagère.
            // Pivot au centre en hauteur : à 2,15 m elle occupe 1,91 à 2,39 m, soit juste
            // sous la coupe du cadre.
            Place("SM_Prop_Clock_01", P(0.85f, 2.15f, wallBack), 180f, bathroom);

            // --- Le mur de droite. ---
            // Le lavabo a son **pivot à mi-hauteur** (-0,61 à +0,61) : posé à y = 0 il
            // s'enfonce d'un demi-mètre dans le sol, ce qu'il faisait jusqu'ici. À 0,61 sa
            // base touche le sol et son plan de travail arrive à 1,22 m.
            Place("SM_Prop_BathroomSink_01", P(2.2f, 0.61f, 3.45f), -90f, bathroom);
            Place("SM_Item_Soap_02", P(2.1f, 1.22f, 3.25f), 0f, bathroom);
            Place("SM_Prop_Brush_Square_01", P(2.25f, 1.31f, 3.65f), 20f, bathroom);

            // Le miroir : 6 cm d'épaisseur à partir de son pivot, donc posé pile sur la
            // face du mur. Centré à 1,80 m il démarre à 1,20, juste au-dessus du lavabo.
            Place("SM_Prop_Mirror_01", P(wallRight, 1.85f, 3.45f), -90f, bathroom);
            Place("SM_Prop_TowelRack_02", P(2.43f, 1.3f, 1.75f), -90f, bathroom);

            // --- Le mur de gauche. ---
            // L'étagère murale a son **pivot sur le dessus** (-0,35 à 0) : la valeur en y
            // est donc la hauteur du plateau, pas celle de la fixation. D'où les 1,72 m
            // repris tels quels par les flacons posés dessus.
            // L'étagère s'arrête à z = 3,55 : au-delà elle rentrerait dans la cabine de
            // douche, qui démarre à 3,62.
            Place("SM_Gen_Prop_Shelf_01", P(wallLeft, 1.72f, 2.75f), 90f, bathroom);
            Place("SM_Gen_Prop_Bottle_01", P(-2.08f, 1.72f, 2.3f), 15f, bathroom);
            Place("SM_Gen_Prop_Bottle_03", P(-2.1f, 1.72f, 2.55f), -25f, bathroom);
            Place("SM_Gen_Prop_Bottle_05", P(-2.06f, 1.72f, 2.8f), 40f, bathroom);

            // Le porte-serviettes reste sous l'étagère et devant elle en z : les deux sont
            // sur le même mur et se traverseraient sinon.
            Place("SM_Prop_TowelRack_01", P(-2.22f, 1.25f, 1.45f), 90f, bathroom);

            // Le seau a lui aussi son pivot au centre (-0,28 à +0,26), d'où le y = 0,28.
            Place("SM_Prop_Bucket_01", P(-1.85f, 0.28f, 1.75f), 25f, bathroom);

            // --- Le centre, et l'accès à la baignoire. ---
            // La baignoire fait 2,51 × 1,30 pour 1,20 m de haut, pivot au centre. Décalée
            // d'un quart de mètre à gauche du milieu utile de la pièce, parce que le lavabo
            // et le tabouret mangent le côté droit, et pivotée de 8° pour se lire en
            // trois-quarts depuis le point de vue plutôt que de face.
            //
            // Toute la bande z < 1,7 devant elle reste **libre jusqu'au couloir** : c'est
            // par là qu'on l'aborde, et c'est cohérent avec le fait qu'on parte ensuite
            // dans la scène du bain. Rien de haut n'est posé devant, sinon le geste de
            // sélection viserait un meuble.
            var tub = Place("SM_Prop_Bath_01", P(-0.15f, 0f, 2.55f), -8f, bathroom);

            // C'est elle qu'on tape pour appeler un chien à laver, et c'est **la même** que
            // celle de la scène du bain : ce qu'on désigne doit être ce qui sert.
            if (tub != null)
            {
                var call = tub.AddComponent<BoxCollider>();
                call.size = new Vector3(2f, 1.2f, 1.2f);
                call.center = new Vector3(0f, 0.6f, 0f);
                call.isTrigger = true;

                tub.AddComponent<BathCallSpot>();
            }
            // Le savon sur le rebord, à 0,62 m. Les 1,20 m du gabarit de la baignoire sont
            // la hauteur du **mitigeur**, pas du rebord : le savon posé là flottait en
            // l'air, à un demi-mètre au-dessus de la cuve. Le plan d'eau du prefab est à
            // 0,56 m, le rebord juste au-dessus. Il est aligné sur les 8° de la baignoire,
            // sinon il déborde d'une bande de rebord large de 11 cm seulement.
            Place("SM_Item_Soap_01", P(-1.33f, 0.62f, 2.72f), 82f, bathroom);

            // Le tabouret du toiletteur, côté droit de la baignoire, avec sa pile de
            // serviettes posée sur son assise mesurée à 0,70 m.
            Place("SM_Prop_Stool_01", P(1.65f, 0f, 2.5f), 15f, bathroom);
            Place("SM_Prop_Laundry_Pile_01", P(1.65f, 0.7f, 2.5f), 35f, bathroom);
            Place("SM_Prop_Scales_01", P(2.25f, 0.02f, 2.8f), 0f, bathroom);

            // --- L'avant de la pièce, qui occupe le bas du cadre. ---
            Place("SM_Prop_BathroomRug_01", P(-0.1f, 0.01f, 1.15f), 5f, bathroom);
            Place("SM_Prop_Brush_Round_01", P(-0.75f, 0.07f, 1.45f), 40f, bathroom);
            Place("SM_Prop_LaundryBin_01", P(1.85f, 0f, 1.55f), -20f, bathroom);

            // L'écuelle d'eau du chien qu'on toilette, hors du tapis pour ne pas s'y
            // enfoncer.
            Place("SM_Prop_Bowl_Metal_01", P(-1.35f, 0f, 1.25f), 0f, bathroom);

            // Les deux angles avant tombent pile dans les coins bas du cadre, là où le vide
            // se remarque le plus. Deux plantes de gabarits différents, pas la même deux
            // fois : la symétrie parfaite se voit autant que le vide.
            Place("SM_Prop_PotPlant_03", P(-2f, 0f, 0.7f), 0f, bathroom);
            Place("SM_Prop_PotPlant_01", P(2.25f, 0f, 0.65f), 0f, bathroom);
        }

        /// <summary>
        /// Habille la coque d'une pièce de 5 × 5 : les plinthes au pied des trois murs, et
        /// le plafonnier. La pièce est ouverte sur le couloir, donc pas de plinthe en z = 0.
        ///
        /// **Pas de plafond, et c'est mesuré, pas oublié.** Les points de vue sont à
        /// y = 2,60 et visent y = 0,40 à 4,80 m devant, soit 24,6° de plongée ; le champ
        /// vertical fait 45°, donc le haut du cadre est encore 2,1° **sous** l'horizontale.
        /// Une dalle de plafond posée à 2,90 m est donc au-dessus de la caméra et hors
        /// cadre depuis **toutes** les pièces, quelle que soit la profondeur où on la pose.
        /// En revanche elle boucherait la vue d'ensemble en maison de poupée et couperait
        /// le soleil, qui est ce qui éclaire les pièces. Ce qui se voit réellement d'un
        /// plafond depuis ce cadrage, c'est la suspension : c'est donc elle qu'on pose.
        /// </summary>
        private static void DressRoomShell(Transform parent, float roomLeftX, float roomSize,
            float panel, int panelsPerRoom)
        {
            // Les axes des cloisons, et non leurs faces : la plinthe Synty est dessinée
            // pour un mur du pack Generic, épais de 25,6 cm, et son corps est donc posé à
            // 11 à 15 cm de son pivot. Calée sur l'axe de nos cloisons de 20 cm, elle
            // déborde d'un à cinq centimètres dans la pièce, ce qui est exactement ce que
            // fait une plinthe.
            const float wallAxis = 0.1f;
            const float wallThickness = 0.2f;

            // La pièce n'est pas symétrique : l'épaisseur d'un panneau tourné à 90° part
            // vers +X monde, donc la cloison de gauche mange 20 cm **dans** la pièce et
            // celle de droite les rejette dehors (même constat que dans BuildBathroom).
            // La plinthe du fond doit couvrir cette portée-là, 4,80 m et non 5,00 : à
            // 5,00 m son extrémité s'enfonçait dans la cloison de gauche, ce que le
            // contrôle « mur traversé » a relevé sur les six pièces.
            var backSpan = roomSize - wallThickness;
            var backSegment = backSpan / panelsPerRoom;

            for (var d = 0; d < panelsPerRoom; d++)
            {
                PlaceTrim(parent, roomLeftX + wallThickness + backSegment * (d + 0.5f),
                    roomSize + wallAxis, 180f, backSegment);
                PlaceTrim(parent, roomLeftX + wallAxis, panel * (d + 0.5f), 90f, panel);
                PlaceTrim(parent, roomLeftX + roomSize + wallAxis, panel * (d + 0.5f), 270f, panel);
            }

            // La suspension pend de 2,90 à 2,22 m. Posée à z = 1,50, soit 3,70 m devant la
            // caméra, sa partie basse tombe sous le haut du cadre (2,46 m à cette distance)
            // et se voit ; posée au fond de la pièce elle serait rognée à un liseré.
            Place("SM_Prop_CeilingLight_01",
                new Vector3(roomLeftX + roomSize * 0.5f, 2.9f, 1.5f), 0f, parent);
        }

        /// <summary>
        /// Pose une plinthe le long d'un mur. Le point donné est le **centre du segment sur
        /// l'axe du mur**, et rotationY oriente le +Z local vers l'intérieur de la pièce.
        /// Même pivot de bord que les panneaux, d'où le décalage d'une demi-longueur.
        ///
        /// La longueur est un paramètre parce que toutes les portées ne font pas un module
        /// entier : on met à l'échelle en X seulement, la section de la plinthe (23 cm de
        /// haut, 4 cm d'épaisseur) restant intacte.
        /// </summary>
        private static void PlaceTrim(Transform parent, float centreX, float centreZ,
            float rotationY, float length)
        {
            const float trimModule = 2.5f;   // longueur mesurée du modèle Synty

            var rotation = Quaternion.Euler(0f, rotationY, 0f);
            var offset = rotation * new Vector3(length * 0.5f, 0f, 0f);
            var instance = Place("SM_Bld_Base_Wall_Trim_01",
                new Vector3(centreX, 0f, centreZ) + offset, rotationY, parent);

            if (instance != null)
            {
                instance.transform.localScale = new Vector3(length / trimModule, 1f, 1f);
            }
        }

        /// <summary>
        /// Pose un panneau de mur percé d'une fenêtre, avec sa vitre et ses rideaux.
        ///
        /// Mesuré : « SM_Bld_House_ExteriorWall_GroundFloor_Window_01 » a exactement le
        /// gabarit et le pivot du panneau plein (2,50 × 2,90 × 0,20, pivot sur le bord),
        /// et la vitre comme les rideaux sont dessinés dans **le même repère local** que
        /// lui. Posés au même transform, les trois pièces s'emboîtent sans réglage, les
        /// rideaux tombant du côté -Z, donc à l'intérieur.
        ///
        /// Seule différence : ce panneau descend à -1,04 m, il porte une amorce de
        /// fondation. Elle est sous le sol et invisible ; le contrôle « objet enfoncé »
        /// la signalera.
        /// </summary>
        /// <remarks>
        /// Rend le panneau seul, sans la vitre ni les rideaux : c'est la maçonnerie qu'une
        /// peinture de pièce doit colorer, pas le verre ni le tissu.
        /// </remarks>
        private static GameObject PlaceWindowWall(Transform parent, float centreX, float centreZ,
            float rotationY)
        {
            var rotation = Quaternion.Euler(0f, rotationY, 0f);
            var position = new Vector3(centreX, 0f, centreZ) + rotation * new Vector3(1.25f, 0f, 0f);

            var wall = Place("SM_Bld_House_ExteriorWall_GroundFloor_Window_01", position, rotationY, parent);
            Place("SM_Bld_House_Window_01", position, rotationY, parent);
            Place("SM_Bld_House_Window_Curtains_01", position, rotationY, parent);
            return wall;
        }

        /// <summary>
        /// Pose un panneau de mur **par son centre**. Le pivot Synty étant sur le bord
        /// droit, on décale d'un demi-panneau dans la direction locale +X.
        /// </summary>
        private static GameObject PlaceWall(Transform parent, float centreX, float centreZ, float rotationY)
        {
            var rotation = Quaternion.Euler(0f, rotationY, 0f);
            var offset = rotation * new Vector3(1.25f, 0f, 0f);
            return Place("SM_Bld_House_InteriorWall_01",
                new Vector3(centreX, 0f, centreZ) + offset, rotationY, parent);
        }

        /// <summary>
        /// Crée un point de vue : une position et l'orientation qui regarde la cible.
        ///
        /// On stocke un Transform plutôt que deux vecteurs pour pouvoir le déplacer à la
        /// main dans la scène quand un cadrage ne va pas, sans repasser par le code.
        /// </summary>
        private static Transform MakeViewpoint(string name, Vector3 position, Vector3 target,
            Transform parent)
        {
            var viewpoint = new GameObject(name).transform;
            viewpoint.SetParent(parent, false);
            viewpoint.position = position;
            viewpoint.rotation = Quaternion.LookRotation((target - position).normalized, Vector3.up);
            return viewpoint;
        }

        /// <summary>
        /// Pose une section de clôture. Même géométrie que les panneaux de mur : 2,50 m de
        /// large, pivot sur le bord gauche. Les poser depuis leur centre les décale d'un
        /// demi-panneau, ce qui les fait dépasser.
        /// </summary>
        private static void PlaceFence(Transform parent, float centreX, float centreZ, float rotationY)
        {
            var rotation = Quaternion.Euler(0f, rotationY, 0f);
            var offset = rotation * new Vector3(1.25f, 0f, 0f);
            Place("SM_Env_Fence_White_Straight_01",
                new Vector3(centreX, 0f, centreZ) + offset, rotationY, parent);
        }

        /// <summary>
        /// Pose un muret. Mesuré : 2,50 m de large, 1,51 m de haut, pivot sur le bord
        /// gauche, comme les panneaux pleins.
        ///
        /// C'est ce qui permet de **fermer** le bâtiment sans l'aveugler. Un panneau plein
        /// de 2,90 m en façade masquerait, à soixante degrés d'inclinaison, un mètre
        /// soixante-dix de sol derrière lui, soit le tiers avant de chaque chambre et donc
        /// exactement les gamelles.
        /// </summary>
        private static void PlaceHalfWall(Transform parent, float centreX, float centreZ, float rotationY)
        {
            var rotation = Quaternion.Euler(0f, rotationY, 0f);
            var offset = rotation * new Vector3(1.25f, 0f, 0f);
            Place("SM_Bld_Base_Wall_Half_01",
                new Vector3(centreX, 0f, centreZ) + offset, rotationY, parent);
        }

        /// <summary>
        /// Pose un humain de la coquille partagée sur un des neuf personnages du pack.
        /// </summary>
        private static GameObject PlacePerson(GameObject prefab, int meshIndex, Vector3 position,
            float rotationY, Transform parent)
        {
            if (prefab == null)
            {
                Debug.LogWarning("[Pension] Coquille des humains absente : lance " +
                                 "« Construire la coquille des humains » avant la scène.");
                return null;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetParent(parent, false);
            instance.transform.position = position;
            instance.transform.rotation = Quaternion.Euler(0f, rotationY, 0f);

            // Bind agit sur les maillages, qui ne sont collectés qu'au réveil : en mode
            // édition on éteint donc les renderers directement.
            var meshes = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);

            for (var i = 0; i < meshes.Length; i++)
            {
                meshes[i].enabled = i == meshIndex;
            }

            return instance;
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
        /// Pose un agrès du jardin sur lequel on peut envoyer les chiens en le tapant deux
        /// fois.
        ///
        /// Le volume de désignation est ajouté par-dessus le maillage et il est large,
        /// pour la même raison que celui d'une gamelle : viser une barre de haie au doigt
        /// sur un téléphone est impossible. Et **déclencheur**, toujours pour la même
        /// raison — un volume solide de cette taille serait vu par l'évitement des chiens
        /// comme un mur, et ils refuseraient d'approcher l'agrès qu'on vient de désigner.
        /// </summary>
        /// <summary>
        /// De combien le chien passe au-dessus du sommet de l'agrès. Vingt-cinq
        /// centimètres : assez pour qu'on voie le jour entre ses pattes et la barre, assez
        /// peu pour que le saut reste crédible.
        /// </summary>
        private const float JumpClearance = 0.25f;

        private static void MakePlaySpot(string prefabName, string label, Vector3 position,
            float rotationY, Transform parent, float standoff = 0f, float height = 0.9f,
            int passes = 2, bool crossLengthwise = true, int weaves = 0, bool climb = false,
            bool through = false)
        {
            var instance = Place(prefabName, position, rotationY, parent);

            if (instance == null)
            {
                return;
            }

            var box = instance.AddComponent<BoxCollider>();
            box.size = new Vector3(1.6f, 1.4f, 1.6f);
            box.center = new Vector3(0f, 0.7f, 0f);
            box.isTrigger = true;

            // L'axe de franchissement se mesure sur l'agrès, il ne se décrète pas.
            //
            // On relève l'emprise de l'objet dans ses deux directions horizontales, et le
            // sens dépend de ce qu'on en fait : une haie se saute **en travers** de sa
            // barre, donc dans sa petite dimension ; un tunnel, une rampe et une rangée de
            // piquets se parcourent dans leur longueur. Sans ça, le chien sautait dans
            // l'axe d'où il venait, c'est-à-dire n'importe où — le long de la haie une
            // fois sur deux.
            Measure(instance, out var alongRight, out var alongForward, out var tall);

            var lengthwise = alongRight > alongForward;
            var useRight = crossLengthwise ? lengthwise : !lengthwise;

            var axis = useRight ? Vector3.right : Vector3.forward;
            var extent = useRight ? alongRight : alongForward;

            // Le trajet dépasse l'agrès de sa demi-emprise, plus la portée du museau et un
            // peu d'élan : le chien doit partir de devant et atterrir après, pas au ras.
            //
            // Le recul d'arrêt n'entre pas dans ce calcul, et c'est une distinction qui
            // s'est payée : il dit à quelle distance on **s'arrête** devant l'agrès, pas
            // sur quelle longueur on le franchit. Compté ici, il faisait traverser 6,90 m
            // pour une pataugeoire large de deux mètres.
            var span = extent * 0.5f + 0.76f + 0.5f;

            // La hauteur du saut se **mesure** sur l'agrès, elle ne se choisit pas.
            //
            // Elle était posée à l'œil, agrès par agrès : 0,95 m pour la haie, 0,55 pour la
            // rampe, 0,40 pour la bascule. Aucun de ces chiffres n'avait été comparé à la
            // hauteur des objets qu'ils sont censés franchir, et une rampe d'un mètre ne se
            // saute pas avec cinquante-cinq centimètres — le chien la traverse.
            //
            // Le paramètre `height` ne dit donc plus une hauteur mais **s'il faut sauter** :
            // au-dessus de zéro, on prend le sommet mesuré plus de quoi passer.
            var clearance = height > 0.001f ? tall + JumpClearance : 0f;

            // Sauf pour ce qui se franchit **au travers** : c'est la hauteur du trou qui
            // commande, pas celle du sommet. Mesurée sur la verticale exacte où passe le
            // chien.
            if (through)
            {
                clearance = SampleHoleCentre(instance, out var holeSpan);

                Debug.Log($"[Pension] {label} : trou centré à {clearance:0.00} m, " +
                          $"ouverture {holeSpan:0.00} m (sommet à {tall:0.00} m).");
            }

            // Et l'écart du slalom se mesure de la même façon, mais sur la dimension
            // **perpendiculaire** au franchissement : c'est de ce côté-là qu'il faut
            // dégager, et j'avais pris l'autre — celle qu'on parcourt. Sur une rangée de
            // piquets longue et étroite, les deux n'ont rien à voir.
            // La marge tient compte de la **demi-largeur du chien**, 0,30 m, et non d'un
            // vague dégagement : sans elle l'écart valait 0,37 m et son flanc frôlait encore
            // les piquets. C'est le corps qui doit passer à côté, pas le pivot.
            var across = useRight ? alongForward : alongRight;
            var swing = weaves > 0 ? across * 0.5f + 0.55f : 0f;

            // Et pour ce qui se **monte** plutôt que se sauter, le dessus de l'agrès,
            // relevé sur son maillage. Pas sur ses colliders : rien ne garantit qu'un
            // prefab du pack décrive sa pente autrement que par une boîte, et une boîte
            // ferait apparaître le chien au sommet d'un coup.
            var profile = climb ? SampleTopProfile(instance, axis, extent, 33) : null;

            instance.AddComponent<GardenPlaySpot>().Configure(label, standoff,
                climb ? 0f : clearance, passes, axis, span, swing, weaves,
                profile, climb ? extent : 0f, through);
        }

        /// <summary>
        /// Relève le dessus d'un agrès le long de son axe de franchissement.
        ///
        /// On balaie les **triangles** et non les sommets, et c'est toute la difficulté.
        /// Un premier jet prenait le point le plus haut parmi les sommets tombant dans
        /// chaque tranche : sur une planche basse résolution, dont le dessus n'a de
        /// sommets qu'à ses deux bouts, les tranches du milieu n'en recevaient aucun et
        /// restaient à zéro. Le relevé de la rampe sortait « 0,72 0,95 0,94 **0,00** 0,94 »
        /// — un trou d'un mètre en plein milieu, où le chien serait tombé au sol avant de
        /// remonter d'un bond. Mesuré, et c'est ce qui l'a montré.
        ///
        /// Chaque triangle couvre donc toutes les tranches qu'il traverse. C'est très
        /// légèrement optimiste sur une pente — un triangle impose son point haut à toute
        /// sa portée — mais avec trente-trois tranches sur un mètre soixante, une tranche
        /// fait cinq centimètres et l'écart reste sous le centimètre.
        /// </summary>
        private static float[] SampleTopProfile(GameObject instance, Vector3 localAxis,
            float extent, int samples)
        {
            var axis = instance.transform.TransformDirection(localAxis);
            axis.y = 0f;
            axis = axis.sqrMagnitude > 0.0001f ? axis.normalized : instance.transform.forward;

            var origin = instance.transform.position;
            var heights = new float[samples];
            var half = Mathf.Max(0.01f, extent * 0.5f);

            foreach (var filter in instance.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;

                if (mesh == null)
                {
                    continue;
                }

                var vertices = mesh.vertices;
                var triangles = mesh.triangles;

                for (var t = 0; t + 2 < triangles.Length; t += 3)
                {
                    var a = filter.transform.TransformPoint(vertices[triangles[t]]);
                    var b = filter.transform.TransformPoint(vertices[triangles[t + 1]]);
                    var c = filter.transform.TransformPoint(vertices[triangles[t + 2]]);

                    var da = Vector3.Dot(a - origin, axis);
                    var db = Vector3.Dot(b - origin, axis);
                    var dc = Vector3.Dot(c - origin, axis);

                    var first = Slot(Mathf.Min(da, Mathf.Min(db, dc)), half, samples);
                    var last = Slot(Mathf.Max(da, Mathf.Max(db, dc)), half, samples);

                    for (var slot = first; slot <= last; slot++)
                    {
                        // La hauteur du triangle **à cette abscisse-là**, et non son point
                        // le plus haut. Imposer le sommet du triangle à toute sa portée
                        // transformait la rampe en plateau : ses deux grands triangles
                        // couvrent toute sa longueur, si bien que le chien apparaissait au
                        // sommet dès le premier pas et redescendait d'une falaise de 84 cm
                        // à l'arrivée.
                        var at = Mathf.Lerp(-half, half, slot / (float)(samples - 1));
                        var height = EdgeHeight(a, b, da, db, at, origin.y);
                        height = Mathf.Max(height, EdgeHeight(b, c, db, dc, at, origin.y));
                        height = Mathf.Max(height, EdgeHeight(c, a, dc, da, at, origin.y));

                        heights[slot] = Mathf.Max(heights[slot], height);
                    }
                }
            }

            return heights;
        }

        /// <summary>
        /// À quelle hauteur une arête du triangle passe-t-elle au-dessus de l'abscisse
        /// <paramref name="at"/>, mesurée le long de l'axe de franchissement ? Zéro si
        /// l'arête ne la traverse pas.
        ///
        /// C'est ce qui donne le **profil** d'un triangle plutôt que son point culminant :
        /// le plan d'abscisse constante coupe le triangle sur un segment, et le haut de ce
        /// segment est forcément sur une de ses trois arêtes.
        /// </summary>
        private static float EdgeHeight(Vector3 from, Vector3 to, float fromAlong,
            float toAlong, float at, float ground)
        {
            var span = toAlong - fromAlong;

            if (Mathf.Abs(span) < 0.0001f)
            {
                // Arête perpendiculaire à l'axe : elle ne traverse rien, sauf si elle est
                // pile sur l'abscisse — auquel cas ses deux bouts comptent.
                return Mathf.Abs(at - fromAlong) < 0.0001f
                    ? Mathf.Max(from.y, to.y) - ground
                    : 0f;
            }

            var t = (at - fromAlong) / span;

            return t < 0f || t > 1f ? 0f : Mathf.Lerp(from.y, to.y, t) - ground;
        }

        /// <summary>
        /// À quelle hauteur se trouve le trou d'un agrès qu'on franchit **au travers** ?
        ///
        /// Un cerceau ne se saute pas par-dessus : on passe dedans. Le franchissement
        /// visait pourtant son sommet plus une marge, si bien que le chien survolait
        /// l'anneau entier — le geste le plus reconnaissable de l'agility, remplacé par un
        /// bond au-dessus de rien.
        ///
        /// On sonde à la verticale, sur la ligne exacte où passe le chien : chaque triangle
        /// qui contient ce point en projection donne une hauteur de matière. Le plus grand
        /// intervalle **libre** entre deux hauteurs est le trou, et son milieu est là où le
        /// chien doit passer. Rien n'est supposé de la forme de l'anneau.
        /// </summary>
        private static float SampleHoleCentre(GameObject instance, out float holeSpan)
        {
            var origin = instance.transform.position;
            var hits = new List<float>();

            foreach (var filter in instance.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;

                if (mesh == null)
                {
                    continue;
                }

                var vertices = mesh.vertices;
                var triangles = mesh.triangles;

                for (var t = 0; t + 2 < triangles.Length; t += 3)
                {
                    var a = filter.transform.TransformPoint(vertices[triangles[t]]);
                    var b = filter.transform.TransformPoint(vertices[triangles[t + 1]]);
                    var c = filter.transform.TransformPoint(vertices[triangles[t + 2]]);

                    if (HeightAbove(a, b, c, origin.x, origin.z, out var y))
                    {
                        hits.Add(y - origin.y);
                    }
                }
            }

            hits.Sort();

            var bestLow = 0f;
            var bestHigh = 0f;

            for (var i = 0; i + 1 < hits.Count; i++)
            {
                if (hits[i + 1] - hits[i] > bestHigh - bestLow)
                {
                    bestLow = hits[i];
                    bestHigh = hits[i + 1];
                }
            }

            holeSpan = bestHigh - bestLow;

            return (bestLow + bestHigh) * 0.5f;
        }

        /// <summary>
        /// Si la verticale passant par (x, z) traverse ce triangle, à quelle hauteur ?
        /// Coordonnées barycentriques sur la projection au sol.
        /// </summary>
        private static bool HeightAbove(Vector3 a, Vector3 b, Vector3 c, float x, float z,
            out float y)
        {
            y = 0f;

            var d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);

            if (Mathf.Abs(d) < 1e-7f)
            {
                return false;   // triangle vu par la tranche : aucune surface au sol
            }

            var u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d;
            var v = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
            var w = 1f - u - v;

            if (u < 0f || v < 0f || w < 0f)
            {
                return false;
            }

            y = u * a.y + v * b.y + w * c.y;
            return true;
        }

        private static int Slot(float along, float half, int samples) =>
            Mathf.Clamp(
                Mathf.RoundToInt(Mathf.InverseLerp(-half, half, along) * (samples - 1)),
                0, samples - 1);

        /// <summary>
        /// Pose un petit objet sur le dessus d'un meuble, à la hauteur mesurée du meuble.
        ///
        /// La hauteur se mesure, elle ne se code pas : une table de chevet, une armoire et
        /// une niche n'ont pas le même dessus, et une constante en poserait un flottant
        /// au-dessus des trois. C'est le même raisonnement que pour la hauteur des sauts,
        /// et la même conséquence quand on l'oublie.
        /// </summary>
        private static void PlaceOnTop(GameObject support, string prefabName,
            Transform parent, Vector3 offset, float rotationY)
        {
            if (support == null)
            {
                return;
            }

            Measure(support, out _, out _, out var height);

            Place(prefabName,
                support.transform.position + Vector3.up * height + offset,
                rotationY, parent);
        }

        /// <summary>
        /// Garnit le jardin sans rien poser sur ce qui s'y trouve déjà.
        ///
        /// Le semis existant plaçait ses touffes à l'aveugle et se contentait d'éviter
        /// l'allée, écrite en dur. Ici chaque candidat est confronté à l'emprise réelle
        /// des objets déjà posés : c'est la seule façon d'en ajouter cent sans qu'un seul
        /// ne pousse au milieu de la haie d'agility.
        ///
        /// Rien de ce qui est semé ne dépasse le seuil d'obstacle de 45 cm, sauf le long
        /// des clôtures où les chiens ne vont pas : une touffe qui compte comme un mur
        /// ferait contourner le jardin entier.
        /// </summary>
        private static void ScatterGarden(Transform garden, float fenceZ, float gardenZ,
            float halfWidth)
        {
            var takenAt = new List<Vector2>();
            var takenRadius = new List<float>();

            foreach (var renderer in garden.GetComponentsInChildren<MeshRenderer>())
            {
                var bounds = renderer.bounds;

                // Les grandes surfaces — une dalle d'herbe, un chemin — ne sont pas des
                // obstacles à contourner, elles sont le sol sur lequel on sème.
                if (bounds.size.x > 6f || bounds.size.z > 6f)
                {
                    continue;
                }

                takenAt.Add(new Vector2(bounds.center.x, bounds.center.z));
                takenRadius.Add(Mathf.Max(bounds.extents.x, bounds.extents.z));
            }

            bool Free(float x, float z, float radius)
            {
                var point = new Vector2(x, z);

                for (var i = 0; i < takenAt.Count; i++)
                {
                    if (Vector2.Distance(point, takenAt[i]) < takenRadius[i] + radius)
                    {
                        return false;
                    }
                }

                return true;
            }

            void Claim(string prefab, float x, float z, float radius, float rotation,
                float scale = 1f)
            {
                if (!Free(x, z, radius))
                {
                    return;
                }

                var instance = Place(prefab, new Vector3(x, 0f, z), rotation, garden);

                if (instance != null && !Mathf.Approximately(scale, 1f))
                {
                    instance.transform.localScale = Vector3.one * scale;
                }

                takenAt.Add(new Vector2(x, z));
                takenRadius.Add(radius);
            }

            // --- Le potager, dans l'angle que personne n'utilise. ---
            // Un jardin de pension qui n'a que de la pelouse et des agrès ressemble à un
            // terrain de sport. Quelques rangs de légumes racontent que quelqu'un habite
            // là, ce qu'aucune touffe d'herbe supplémentaire ne dira jamais.
            var vegetables = new[]
            {
                "SM_Env_Plant_Cabbage_01", "SM_Env_Plant_Carrot_01", "SM_Env_Plant_Lettuce_01",
                "SM_Env_Plant_Tomato_01", "SM_Env_Plant_Onion_01", "SM_Env_Plant_Pumpkin_01"
            };

            var seed = 0;

            for (var row = 0; row < 3; row++)
            {
                for (var col = 0; col < 5; col++)
                {
                    // Passé **derrière** la clôture. Le potager occupait le coin droit de
                    // la pelouse, et ses légumes comptent comme des obstacles : un plant
                    // de carotte fait 94 cm de haut, largement au-dessus du seuil de 45.
                    // Quinze rangs de légumes au milieu du terrain de jeu, c'est autant
                    // de pelouse que les chiens ne peuvent plus parcourir.
                    Claim(vegetables[seed % vegetables.Length],
                        15.4f + col * 0.65f, fenceZ + 4.6f + row * 0.7f, 0.28f, seed * 41f);
                    seed++;
                }
            }

            // --- La bordure de l'allée. ---
            // L'allée de dalles a été retirée dans l'éditeur, mais ses bordures d'herbe ont
            // été gardées : elles dessinent le passage sans le carreler. Elles restent donc,
            // et c'est un choix relevé sur la scène, pas une survivance.
            for (var z = -4.2f; z > gardenZ - 4f; z -= 0.9f)
            {
                Claim($"SM_Env_Grass_Edge_0{seed % 3 + 1}", -1.15f, z, 0.2f, 90f, 0.6f);
                Claim($"SM_Env_Grass_Edge_0{(seed + 1) % 3 + 1}", 1.15f, z, 0.2f, -90f, 0.6f);
                seed++;
            }

            // --- Massifs le long des deux clôtures latérales. ---
            for (var z = fenceZ + 1.6f; z < gardenZ + 2f; z += 1.7f)
            {
                Claim($"SM_Env_Bush_0{seed % 4 + 1}", -(halfWidth - 0.9f), z, 0.6f, seed * 37f);
                Claim($"SM_Env_FlowerPatch_0{seed % 3 + 1}", halfWidth - 0.9f, z, 0.6f, seed * 53f);
                seed++;
            }

            // --- Au-delà des clôtures. ---
            // Le cadre voit jusqu'à x = ±17, soit trois mètres de pelouse rase derrière
            // chaque clôture. Ce n'est pas du terrain de jeu — aucun chien n'y va — donc
            // on peut y planter dense sans rien coûter à la navigation. Et c'est le bord
            // du cadre qui donne l'impression de vide, bien plus que son centre, qu'on
            // doit justement garder dégagé pour que les chiens y courent.
            var outside = new[] { "SM_Env_Bush_01", "SM_Env_Tree_02", "SM_Env_Bush_03",
                                  "SM_Env_FlowerPatch_02", "SM_Env_Bush_04",
                                  "SM_Env_Tree_03", "SM_Env_Bush_02", "SM_Env_Hedge_02" };

            // Deux rangs de chaque côté, un pas de 85 cm : la bande fait trois mètres de
            // large sur neuf de long, il faut la traiter comme une surface et non comme
            // une ligne. Un seul rang tous les 1,25 m ne donnait que quatorze essais.
            for (var z = fenceZ + 0.3f; z < gardenZ + 3f; z += 0.85f)
            {
                for (var rank = 0; rank < 2; rank++)
                {
                    // Bien au large de la clôture : les piquets font deux mètres de long,
                    // donc un rayon d'un mètre, et tout ce qu'on posait à 14,7 tombait
                    // dedans.
                    var depth = halfWidth + 1.5f + rank * 1.35f + (seed % 3) * 0.25f;

                    // Rayon volontairement court : hors du terrain, les massifs ont le
                    // droit de se toucher, c'est même ce qui en fait une masse plutôt
                    // qu'un alignement de pots. À 0,50 le pas de 0,85 se rejetait lui-même.
                    Claim(outside[seed % outside.Length], -depth, z, 0.32f, seed * 61f);
                    Claim(outside[(seed + 3) % outside.Length], depth, z + 0.42f, 0.32f, seed * 29f);
                    seed++;
                }
            }

            // --- Et le semis de touffes et de fleurs sur toute la pelouse. ---
            // Deux incréments irrationnels : la suite ne se referme jamais sur elle-même,
            // donc pas de damier, et elle est identique à chaque reconstruction.
            var ground = new[]
            {
                "SM_Env_Grass_Patch_01", "SM_Env_Grass_Patch_02", "SM_Env_Grass_Patch_03",
                "SM_Env_Grass_Patch_04", "SM_Env_FlowerPatch_01", "SM_Env_FlowerPatch_02",
                "SM_Env_FlowerPatch_03"
            };

            var placed = 0;

            // Les deux incréments sont pris comme une fraction **irrationnelle** de leur
            // propre étendue, et non choisis à la main. Un premier jet à 8,62 sur 26,8 et
            // 3,85 sur 9,6 donnait 0,32 et 0,40 : la seconde se referme au bout de cinq
            // pas, si bien que la suite ne visitait que cinq bandes en z et retombait
            // indéfiniment sur des cases déjà prises. Cent trente touffes demandées, seize
            // posées.
            var spanX = halfWidth * 2f - 1.2f;

            // Le semis s'arrête à 1,80 m du couloir, et non au ras du bâtiment. Le premier
            // jet montait jusqu'à z = -3,0, soit exactement le bord du couloir : une touffe
            // de 40 cm de rayon posée là dépasse **dans la pension**, et c'est bien de
            // l'herbe qui poussait dans les box.
            var scatterFar = gardenZ + 1.8f;
            var spanZ = scatterFar - fenceZ;
            var stepX = spanX * 0.6180339f;      // nombre d'or
            var stepZ = spanZ * 0.7548777f;      // nombre plastique

            for (var i = 0; i < 900 && placed < 165; i++)
            {
                var x = -(halfWidth - 0.6f) + (i * stepX) % spanX;
                var z = fenceZ + 0.8f + (i * stepZ) % spanZ;

                // Les fleurs restent en périphérie : au milieu de la pelouse, elles se
                // font piétiner par les chiens à chaque trajet.
                var isFlower = (i % 4) == 0 && (Mathf.Abs(x) > 8f || z < fenceZ + 2.5f);
                var prefab = isFlower ? ground[4 + i % 3] : ground[i % 4];

                // Et la taille. Les touffes du pack montent à hauteur d'assise de banc :
                // une pelouse dont les brins arrivent au ventre du chien n'est pas une
                // pelouse, c'est un champ. Elles sont d'autant plus rases qu'on approche du
                // milieu du terrain, là où les chiens courent — au bord, elles peuvent
                // rester hautes, c'est ce qui fait la lisière.
                //
                // Rien ne dépasse le seuil d'obstacle de 45 cm : une touffe qui compte
                // comme un mur ferait contourner le jardin entier.
                var edge = Mathf.Clamp01((Mathf.Abs(x) - 4f) / 8f);
                var scale = isFlower ? 0.75f : Mathf.Lerp(0.45f, 0.85f, edge);

                if (Free(x, z, isFlower ? 0.5f : 0.34f))
                {
                    Claim(prefab, x, z, isFlower ? 0.5f : 0.34f, i * 33f, scale);
                    placed++;
                }
            }

            Debug.Log($"[Pension] Jardin garni : {placed} touffes et massifs semés, " +
                      $"{garden.GetComponentsInChildren<MeshRenderer>().Length} objets en tout.");
        }

        /// <summary>
        /// Installe le vent et lui confie tout ce qui a des feuilles.
        ///
        /// La liste est bâtie ici, à la construction, et non devinée à l'exécution : le
        /// composant ne connaît pas les noms de prefabs, et c'est voulu. Un décor renommé
        /// cesserait de bouger en silence, ce qui est précisément le genre de panne qu'on
        /// ne remarque qu'après la livraison.
        /// </summary>
        private static void InstallAmbientLife(params Transform[] roots)
        {
            // Amplitude en degrés et vitesse propre, par famille. Une touffe d'herbe fait
            // quinze centimètres de haut et peut se coucher ; un arbre en fait six et ne
            // doit quasiment pas bouger, sinon c'est un séisme.
            //
            // Le premier jet était trois fois trop timide : à 3,2° sur une touffe de
            // 45 cm, le sommet parcourt deux centimètres et demi, soit deux pixels à
            // l'écran. Ça ne se lit pas comme du vent, ça se lit comme un tremblement.
            // Un arbre, à l'inverse, ne doit presque pas bouger : son tronc est rigide, et
            // faire pivoter le maillage entier de deux degrés le fait tanguer comme un mât.
            var families = new (string token, float amplitude, float speed)[]
            {
                ("Tree", 1.0f, 0.55f),
                ("Hedge", 1.6f, 0.85f),
                ("Bush", 3.2f, 1.15f),
                ("FlowerPatch", 6f, 1.7f),
                ("Plant_", 6f, 1.8f),
                ("Grass_Patch", 11f, 2.2f),
                ("Grass_Edge", 10f, 2.3f)
            };

            var swayers = new List<World.AmbientLife.Swayer>();
            var index = 0;

            foreach (var root in roots)
            {
                if (root == null)
                {
                    continue;
                }

                foreach (Transform child in root)
                {
                    foreach (var family in families)
                    {
                        if (!child.name.Contains(family.token))
                        {
                            continue;
                        }

                        swayers.Add(new World.AmbientLife.Swayer
                        {
                            target = child,
                            amplitude = family.amplitude,
                            speed = family.speed,

                            // La phase, et elle seule, désynchronise. Un pas irrationnel
                            // évite que deux voisins tombent sur la même valeur.
                            phase = index * 2.39996f
                        });

                        index++;
                        break;
                    }
                }
            }

            var host = new GameObject("Vent");
            var life = host.AddComponent<World.AmbientLife>();
            life.SetSwayers(swayers.ToArray());

            Debug.Log($"[Pension] Vent : {swayers.Count} objets balancés.");
        }

        private static void Measure(GameObject instance, out float alongRight,
            out float alongForward, out float height)
        {
            alongRight = 0f;
            alongForward = 0f;
            height = 0f;

            var right = instance.transform.right;
            var forward = instance.transform.forward;
            var centre = instance.transform.position;

            var minR = float.MaxValue;
            var maxR = float.MinValue;
            var minF = float.MaxValue;
            var maxF = float.MinValue;
            var maxY = 0f;

            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                var bounds = renderer.bounds;

                for (var i = 0; i < 8; i++)
                {
                    var corner = new Vector3(
                        (i & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (i & 2) == 0 ? bounds.min.y : bounds.max.y,
                        (i & 4) == 0 ? bounds.min.z : bounds.max.z);

                    var local = corner - centre;

                    var r = Vector3.Dot(local, right);
                    var f = Vector3.Dot(local, forward);

                    minR = Mathf.Min(minR, r);
                    maxR = Mathf.Max(maxR, r);
                    minF = Mathf.Min(minF, f);
                    maxF = Mathf.Max(maxF, f);
                    maxY = Mathf.Max(maxY, corner.y - centre.y);
                }
            }

            if (minR <= maxR)
            {
                alongRight = maxR - minR;
                alongForward = maxF - minF;

                // La hauteur se prend au-dessus du pivot, qui est au sol sur les props
                // Synty : c'est de combien il faut monter pour passer par-dessus.
                height = maxY;
            }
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

            // Et déclencheur, pas volume solide. Une gamelle fait huit centimètres de
            // haut, mais cette boîte-là en fait cinquante : l'évitement des chiens y
            // voyait un meuble, et un chien refusait d'approcher sa propre gamelle.
            // La désignation au doigt, elle, traverse les déclencheurs sans rien changer.
            box.isTrigger = true;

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
            // À 3,2 m et 45° de champ, le demi-cadre fait 1,33 m de haut : au-delà de
            // -1,05 les outils sortent par le bas.
            shelf.transform.localPosition = new Vector3(0f, -1.02f, 3.2f);
            shelf.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);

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

                // Rangés dès la construction : sinon ils flottent en permanence devant la
                // caméra dans la vue d'ensemble, y compris dans l'éditeur.
                holder.SetActive(false);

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
