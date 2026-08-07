using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PensionRoyale.Interactions;
using PensionRoyale.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Contrôleur automatique de la scène de la pension.
    ///
    /// Remplace les vérifications qu'on faisait à l'œil sur les captures de
    /// <see cref="GauntletCapture"/> : un mur traversé, un chien qui flotte ou un meuble à
    /// l'échelle d'une maison se voient très mal sur une image compressée en 1600x900, mais
    /// se mesurent parfaitement sur les bornes des Renderer. La passe 0 du journal du
    /// GAUNTLET a justement découvert deux de ces défauts (mobilier surdimensionné, tapis
    /// plat) sur un gros plan alors que la vue d'ensemble les masquait : c'est exactement ce
    /// que ce contrôleur automatise, pour ne plus dépendre du hasard du cadrage choisi ce
    /// jour-là.
    ///
    /// Chaque contrôle est indépendant et écrit ses propres lignes ; un contrôle qui ne
    /// trouve rien à vérifier (aucune chambre, aucun bâtiment) le dit explicitement plutôt
    /// que de se taire, pour la même raison que GauntletCapture rend une image noire plutôt
    /// que de sauter une vue : un trou silencieux est un trou qu'on oublie de regarder.
    /// </summary>
    public static class GauntletChecks
    {
        // ------------------------------------------------------------------
        // Seuils. Tous nommés ici, jamais en dur dans les contrôles : c'est
        // la première chose à ajuster si un contrôle se révèle trop bavard
        // ou trop silencieux à l'usage.
        // ------------------------------------------------------------------

        /// <summary>Recouvrement minimal, sur les trois axes, pour parler d'un objet qui
        /// traverse un mur plutôt que d'un objet simplement posé contre lui. En dessous, deux
        /// bornes qui se touchent sans se pénétrer (un lit calé contre une cloison) sortiraient
        /// en faux positif à chaque passe.</summary>
        private const float WallPenetrationMeters = 0.04f;

        /// <summary>Tolérance verticale autour du sol : au-delà, l'objet flotte (positif) ou
        /// s'enfonce (négatif).</summary>
        private const float FloatOrSinkToleranceMeters = 0.05f;

        /// <summary>Distance sous laquelle deux centres d'objets sont considérés comme le même
        /// point, donc un doublon de placement plutôt que deux objets voisins.</summary>
        private const float DuplicatePositionMeters = 0.05f;

        /// <summary>Plus grande dimension tolérée pour un meuble à l'intérieur d'une chambre.
        /// Le pack Town contient du mobilier à l'échelle d'une maison (constaté passe 0 du
        /// GAUNTLET sur SM_Prop_BedsideTable_01 et SM_Prop_Cabinet_01) : ce seuil attrape ce
        /// cas avant qu'il n'écrase une chambre entière.</summary>
        private const float MaxFurnitureDimensionInRoomMeters = 2f;

        /// <summary>Marge de recherche autour de la tranche Z (ou X) d'une chambre pour
        /// rattacher un panneau de mur à cette chambre plutôt qu'à la voisine. Un panneau fait
        /// 2,5 m de côté ; une marge d'un dixième de mètre absorbe les arrondis de placement
        /// sans faire déborder sur la chambre suivante.</summary>
        private const float WallGroupingMarginMeters = 0.1f;

        /// <summary>Marge minimale pour dire qu'un ancrage est franchement à l'intérieur de sa
        /// chambre plutôt que juste sur le seuil d'un mur.</summary>
        private const float AnchorInsideMarginMeters = 0.05f;

        private const string WallPrefabName = "SM_Bld_House_InteriorWall_01";
        private const string HalfWallPrefabName = "SM_Bld_Base_Wall_Half_01";

        private const string BuildingRootName = "Bâtiment";
        private const string GroundObjectName = "Terrain";
        private const string RoomNamePrefix = "Chambre ";
        private const string AnchorObjectName = "Ancrage";
        private const string RoomAssetsFolder = "Assets/_Project/ScriptableObjects/Rooms";

        /// <summary>
        /// Objets dont le bas légitimement au-dessus ou en dessous du sol, avec la raison.
        /// Tous posés sur un meuble (comptoir, table basse) ou fixés au mur dans
        /// PensionSceneBuilder, jamais sur le sol lui-même.
        /// </summary>
        private static readonly Dictionary<string, string> FloatingExceptions = new Dictionary<string, string>
        {
            { "SM_Prop_Computer_Screen_01", "posé sur le comptoir d'accueil, y = 0,78" },
            { "SM_Prop_Computer_Keyboard_01", "posé sur le comptoir d'accueil, y = 0,78" },
            { "SM_Prop_Phone_01", "posé sur le comptoir d'accueil, y = 0,78" },
            { "SM_Prop_Book_Group_03", "posé sur le comptoir d'accueil, y = 0,78" },
            { "SM_Prop_Book_Group_06", "posé sur la table basse du coin d'attente, y = 0,45" },
            { "SM_Prop_Clock_01", "accrochée au mur de l'accueil, y = 2,2" },
            { "Contenu", "le contenu d'une gamelle repose dans le récipient, pas sur le sol" }
        };

        [MenuItem("Pension Royale/Gauntlet - controler la scene")]
        public static string Execute()
        {
            var lines = new List<string>();
            var passed = 0;
            var failed = 0;

            var scene = SceneManager.GetActiveScene();
            var building = FindRoot(scene, BuildingRootName);

            if (building == null)
            {
                lines.Add($"ECHEC scène : aucun objet racine nommé « {BuildingRootName} ». " +
                          "Ouvrir la scène Pension avant de lancer le contrôleur.");
                failed++;
                return WriteReport(lines, passed, failed);
            }

            var allRenderers = building.GetComponentsInChildren<Renderer>(true);

            CheckWallPenetration(allRenderers, lines, ref passed, ref failed);
            CheckFloatingOrSinking(scene, allRenderers, lines, ref passed, ref failed);
            CheckOutsideGround(scene, allRenderers, lines, ref passed, ref failed);
            CheckRoomFixtures(lines, ref passed, ref failed);
            CheckAnchorsInsideWalls(building, allRenderers, lines, ref passed, ref failed);
            CheckDuplicatePositions(allRenderers, lines, ref passed, ref failed);
            CheckOversizedFurnitureInRooms(building, lines, ref passed, ref failed);

            return WriteReport(lines, passed, failed);
        }

        // ------------------------------------------------------------------
        // 1. Objets qui traversent un mur.
        // ------------------------------------------------------------------

        private static void CheckWallPenetration(Renderer[] allRenderers, List<string> lines,
            ref int passed, ref int failed)
        {
            var walls = allRenderers.Where(IsWallRenderer).ToArray();
            var props = allRenderers.Where(r => !IsWallRenderer(r)).ToArray();
            var anyFailure = false;

            foreach (var prop in props)
            {
                foreach (var wall in walls)
                {
                    // Un mur et son propre contenu (aucun ici, les murs n'ont pas d'enfants)
                    // ne peuvent pas se rencontrer ; par prudence on ignore quand même toute
                    // relation d'ascendance directe.
                    if (prop.transform.IsChildOf(wall.transform) || wall.transform.IsChildOf(prop.transform))
                    {
                        continue;
                    }

                    if (TryGetOverlapDepth(prop.bounds, wall.bounds, out var depth))
                    {
                        anyFailure = true;
                        lines.Add($"ECHEC mur traversé : « {PathOf(prop.transform)} » en " +
                                  $"{FormatPoint(prop.transform.position)} chevauche « {wall.name} » en " +
                                  $"{FormatPoint(wall.transform.position)} sur {FormatSize(depth)} m " +
                                  $"(seuil {WallPenetrationMeters:0.00} m).");
                        failed++;
                    }
                }
            }

            if (!anyFailure)
            {
                lines.Add($"OK mur traversé : aucun des {props.Length} objets ne chevauche " +
                          $"un des {walls.Length} panneaux de mur de plus de {WallPenetrationMeters:0.00} m.");
                passed++;
            }
        }

        private static bool IsWallRenderer(Renderer renderer)
        {
            var name = renderer.name;
            return name.StartsWith(WallPrefabName, StringComparison.Ordinal) ||
                   name.StartsWith(HalfWallPrefabName, StringComparison.Ordinal);
        }

        /// <summary>
        /// Profondeur de recouvrement sur les trois axes. Ne renvoie vrai que si les deux
        /// bornes se pénètrent réellement (recouvrement supérieur au seuil sur chaque axe),
        /// pas seulement si elles se touchent en surface : deux meubles calés contre une
        /// cloison partagent une face sans se traverser.
        /// </summary>
        private static bool TryGetOverlapDepth(Bounds a, Bounds b, out float depth)
        {
            var overlapX = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x);
            var overlapY = Mathf.Min(a.max.y, b.max.y) - Mathf.Max(a.min.y, b.min.y);
            var overlapZ = Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z);

            depth = Mathf.Min(overlapX, Mathf.Min(overlapY, overlapZ));

            return overlapX > WallPenetrationMeters &&
                   overlapY > WallPenetrationMeters &&
                   overlapZ > WallPenetrationMeters;
        }

        // ------------------------------------------------------------------
        // 2. Objets qui flottent ou s'enfoncent.
        // ------------------------------------------------------------------

        private static void CheckFloatingOrSinking(Scene scene, Renderer[] allRenderers, List<string> lines,
            ref int passed, ref int failed)
        {
            // Deux sols se superposent : le terrain herbeux à -0,05 et le parquet de
            // la pension à 0. Ne comparer qu'au terrain faisait sortir en faux échec tout
            // ce qui est posé à l'intérieur, à commencer par les tapis.
            var ground = FindRenderer(scene, GroundObjectName);
            var indoorFloor = FindRenderer(scene, "Sol");
            var groundY = ground != null ? ground.bounds.max.y : 0f;
            var indoorY = indoorFloor != null ? indoorFloor.bounds.max.y : 0f;
            var anyFailure = false;

            foreach (var renderer in allRenderers)
            {
                if (IsWallRenderer(renderer) || renderer.name == GroundObjectName ||
                    renderer.name == "Sol" || renderer.name.StartsWith("SM_Env_Fence", StringComparison.Ordinal))
                {
                    continue; // structure du décor, pas des objets qui peuvent flotter ou couler
                }

                if (FloatingExceptions.TryGetValue(renderer.name, out _))
                {
                    continue;
                }

                var bottom = renderer.bounds.min.y;

                // On retient le sol le plus proche : un objet posé sur le parquet ne
                // flotte pas parce que le terrain herbeux passe cinq centimètres plus bas.
                var delta = Mathf.Abs(bottom - groundY) <= Mathf.Abs(bottom - indoorY)
                    ? bottom - groundY
                    : bottom - indoorY;

                if (Mathf.Abs(delta) > FloatOrSinkToleranceMeters)
                {
                    anyFailure = true;
                    var verb = delta > 0f ? "flotte" : "s'enfonce";
                    lines.Add($"ECHEC objet qui {verb} : « {PathOf(renderer.transform)} » a son bas à " +
                              $"y = {bottom:0.000} contre un sol à y = {groundY:0.000} " +
                              $"(écart {delta:+0.000;-0.000} m, tolérance ±{FloatOrSinkToleranceMeters:0.00} m).");
                    failed++;
                }
            }

            if (!anyFailure)
            {
                lines.Add($"OK flottement/enfoncement : tous les objets ont leur base à ±" +
                          $"{FloatOrSinkToleranceMeters:0.00} m du sol (y = {groundY:0.000}), " +
                          $"exceptions posées sur meuble comprises ({FloatingExceptions.Count}).");
                passed++;
            }
        }

        // ------------------------------------------------------------------
        // 3. Objets hors du sol.
        // ------------------------------------------------------------------

        private static void CheckOutsideGround(Scene scene, Renderer[] allRenderers, List<string> lines,
            ref int passed, ref int failed)
        {
            var ground = FindRenderer(scene, GroundObjectName);

            if (ground == null)
            {
                lines.Add($"ECHEC emprise du sol : aucun objet « {GroundObjectName} » dans la scène, " +
                          "impossible de vérifier l'emprise.");
                failed++;
                return;
            }

            var bounds = ground.bounds;
            var anyFailure = false;

            foreach (var renderer in allRenderers)
            {
                if (renderer == ground)
                {
                    continue;
                }

                var centre = renderer.bounds.center;

                if (centre.x < bounds.min.x || centre.x > bounds.max.x ||
                    centre.z < bounds.min.z || centre.z > bounds.max.z)
                {
                    anyFailure = true;
                    lines.Add($"ECHEC hors du sol : « {PathOf(renderer.transform)} » a son centre en " +
                              $"{FormatPoint(centre)}, en dehors de l'emprise du terrain " +
                              $"X [{bounds.min.x:0.0}, {bounds.max.x:0.0}] Z [{bounds.min.z:0.0}, {bounds.max.z:0.0}].");
                    failed++;
                }
            }

            if (!anyFailure)
            {
                lines.Add($"OK emprise du sol : les {allRenderers.Length} objets du bâtiment ont leur " +
                          "centre à l'intérieur du terrain.");
                passed++;
            }
        }

        // ------------------------------------------------------------------
        // 4. Chaque chambre a ses équipements.
        // ------------------------------------------------------------------

        private static void CheckRoomFixtures(List<string> lines, ref int passed, ref int failed)
        {
            var rooms = LoadRoomDefinitions();

            if (rooms.Count == 0)
            {
                lines.Add($"ECHEC équipement des chambres : aucun RoomDefinition trouvé dans " +
                          $"{RoomAssetsFolder}. Générer d'abord le catalogue des chambres.");
                failed++;
                return;
            }

            var fixtures = UnityEngine.Object.FindObjectsByType<RoomFixture>(FindObjectsSortMode.None);
            var anyFailure = false;

            foreach (var room in rooms)
            {
                anyFailure |= CheckOneKind(room, FixtureKind.Gamelle, fixtures, lines, ref passed, ref failed);
                anyFailure |= CheckOneKind(room, FixtureKind.Ecuelle, fixtures, lines, ref passed, ref failed);
            }

            if (!anyFailure)
            {
                lines.Add($"OK équipement des chambres : les {rooms.Count} chambres ont chacune " +
                          "exactement une gamelle et une écuelle.");
                passed++;
            }
        }

        private static bool CheckOneKind(RoomDefinition room, FixtureKind kind, RoomFixture[] fixtures,
            List<string> lines, ref int passed, ref int failed)
        {
            var matches = fixtures.Where(f => f.Kind == kind && f.RoomId == room.RoomId).ToArray();

            if (matches.Length == 1)
            {
                return false; // pas d'échec, mais on ne compte le OK global qu'une fois à la fin
            }

            if (matches.Length == 0)
            {
                lines.Add($"ECHEC équipement manquant : la chambre « {room.DisplayName} » " +
                          $"(RoomId={room.RoomId}) n'a aucun RoomFixture de type {kind}.");
            }
            else
            {
                var positions = string.Join(", ", matches.Select(m => FormatPoint(m.transform.position)));
                lines.Add($"ECHEC équipement en double : la chambre « {room.DisplayName} » " +
                          $"(RoomId={room.RoomId}) a {matches.Length} RoomFixture de type {kind} " +
                          $"aux positions {positions}, un seul est attendu.");
            }

            failed++;
            return true;
        }

        private static List<RoomDefinition> LoadRoomDefinitions()
        {
            var result = new List<RoomDefinition>();

            if (!Directory.Exists(RoomAssetsFolder))
            {
                return result;
            }

            foreach (var guid in AssetDatabase.FindAssets("t:RoomDefinition", new[] { RoomAssetsFolder }))
            {
                var asset = AssetDatabase.LoadAssetAtPath<RoomDefinition>(AssetDatabase.GUIDToAssetPath(guid));

                if (asset != null)
                {
                    result.Add(asset);
                }
            }

            return result;
        }

        // ------------------------------------------------------------------
        // 5. Chaque chambre a un point d'ancrage à l'intérieur de ses murs.
        // ------------------------------------------------------------------

        private static void CheckAnchorsInsideWalls(Transform building, Renderer[] allRenderers,
            List<string> lines, ref int passed, ref int failed)
        {
            var wallRenderers = allRenderers.Where(IsWallRenderer).ToArray();
            var anyFailure = false;
            var roomCount = 0;

            foreach (Transform child in building)
            {
                if (!child.name.StartsWith(RoomNamePrefix, StringComparison.Ordinal))
                {
                    continue;
                }

                roomCount++;
                var anchor = child.Find(AnchorObjectName);

                if (anchor == null)
                {
                    lines.Add($"ECHEC ancrage manquant : « {child.name} » n'a pas d'enfant " +
                              $"« {AnchorObjectName} ».");
                    failed++;
                    anyFailure = true;
                    continue;
                }

                if (!TryGetRoomWallBounds(anchor.position, wallRenderers, out var minX, out var maxX,
                        out var minZ, out var maxZ, out var reason))
                {
                    lines.Add($"ECHEC ancrage non vérifiable : « {child.name} », l'ancrage en " +
                              $"{FormatPoint(anchor.position)} n'a pas pu être rattaché à des murs " +
                              $"({reason}).");
                    failed++;
                    anyFailure = true;
                    continue;
                }

                var insideX = anchor.position.x > minX + AnchorInsideMarginMeters &&
                              anchor.position.x < maxX - AnchorInsideMarginMeters;
                var insideZ = anchor.position.z > minZ + AnchorInsideMarginMeters &&
                              anchor.position.z < maxZ - AnchorInsideMarginMeters;

                if (!insideX || !insideZ)
                {
                    lines.Add($"ECHEC ancrage hors chambre : « {child.name} », l'ancrage en " +
                              $"{FormatPoint(anchor.position)} sort du rectangle des murs " +
                              $"X [{minX:0.00}, {maxX:0.00}] Z [{minZ:0.00}, {maxZ:0.00}].");
                    failed++;
                    anyFailure = true;
                }
            }

            if (roomCount == 0)
            {
                lines.Add($"ECHEC ancrages : aucun objet préfixé « {RoomNamePrefix} » sous " +
                          $"« {building.name} ».");
                failed++;
                return;
            }

            if (!anyFailure)
            {
                lines.Add($"OK ancrages : les {roomCount} chambres ont un ancrage à l'intérieur " +
                          "de leurs murs.");
                passed++;
            }
        }

        /// <summary>
        /// Reconstruit le rectangle intérieur d'une chambre à partir des vrais panneaux de mur
        /// de la scène, pas d'une position ou d'une taille recopiée du générateur : si le
        /// générateur change un jour ses formules, ce contrôle reste valable.
        ///
        /// Un panneau « cloison » (mur latéral) est plus long en Z qu'en X ; un panneau
        /// « mur du fond » est l'inverse. On cherche, de chaque côté de l'ancrage, le panneau
        /// le plus proche de la bonne orientation, et on regroupe les segments qui partagent
        /// à peu près le même axe pour reconstituer un mur complet (les cloisons sont posées
        /// en plusieurs panneaux de 2,5 m superposés en profondeur).
        /// </summary>
        private static bool TryGetRoomWallBounds(Vector3 anchor, Renderer[] wallRenderers,
            out float minX, out float maxX, out float minZ, out float maxZ, out string reason)
        {
            minX = float.NegativeInfinity;
            maxX = float.PositiveInfinity;
            minZ = float.NegativeInfinity;
            maxZ = float.PositiveInfinity;

            var verticalWalls = new List<Bounds>();  // cloisons : plus longues en Z
            var horizontalWalls = new List<Bounds>(); // mur du fond : plus longues en X

            foreach (var wall in wallRenderers)
            {
                var b = wall.bounds;

                if (b.size.z > b.size.x)
                {
                    verticalWalls.Add(b);
                }
                else
                {
                    horizontalWalls.Add(b);
                }
            }

            // Cloison gauche : la plus proche à gauche de l'ancrage, dont la tranche Z couvre
            // à peu près la position de l'ancrage.
            var leftCandidates = verticalWalls
                .Where(b => b.center.x <= anchor.x &&
                            anchor.z > b.min.z - WallGroupingMarginMeters &&
                            anchor.z < b.max.z + WallGroupingMarginMeters)
                .ToList();

            var rightCandidates = verticalWalls
                .Where(b => b.center.x >= anchor.x &&
                            anchor.z > b.min.z - WallGroupingMarginMeters &&
                            anchor.z < b.max.z + WallGroupingMarginMeters)
                .ToList();

            if (leftCandidates.Count == 0 || rightCandidates.Count == 0)
            {
                reason = "pas de cloison latérale des deux côtés à la hauteur Z de l'ancrage";
                return false;
            }

            var leftLine = GroupByClosestX(leftCandidates, anchor.x, fromRight: true);
            var rightLine = GroupByClosestX(rightCandidates, anchor.x, fromRight: false);

            maxX = rightLine.min.x; // face intérieure de la cloison de droite
            minX = leftLine.max.x;  // face intérieure de la cloison de gauche

            // Mur du fond : le plus proche derrière l'ancrage (Z croissant), dont la tranche X
            // couvre la position de l'ancrage.
            var backCandidates = horizontalWalls
                .Where(b => b.center.z >= anchor.z &&
                            anchor.x > b.min.x - WallGroupingMarginMeters &&
                            anchor.x < b.max.x + WallGroupingMarginMeters)
                .OrderBy(b => b.center.z)
                .ToList();

            if (backCandidates.Count == 0)
            {
                reason = "pas de mur du fond au-dessus de l'ancrage";
                return false;
            }

            maxZ = backCandidates[0].min.z; // face intérieure du mur du fond

            // Le devant de la chambre est ouvert sur le couloir : pas de mur à cet endroit.
            // La cloison latérale s'étend, elle, depuis ce même bord ouvert : son extrémité la
            // plus proche du couloir donne le bord avant réel de la chambre.
            minZ = Mathf.Min(leftLine.min.z, rightLine.min.z);

            reason = string.Empty;
            return true;
        }

        /// <summary>
        /// Regroupe les panneaux qui partagent le même alignement X (les deux segments
        /// superposés en Z d'une même cloison) et renvoie l'union de leurs bornes.
        /// </summary>
        private static Bounds GroupByClosestX(List<Bounds> candidates, float anchorX, bool fromRight)
        {
            var reference = fromRight
                ? candidates.OrderByDescending(b => b.center.x).First()
                : candidates.OrderBy(b => b.center.x).First();

            var group = candidates.Where(b => Mathf.Abs(b.center.x - reference.center.x) < WallGroupingMarginMeters);

            var union = reference;

            foreach (var b in group)
            {
                union.Encapsulate(b);
            }

            return union;
        }

        // ------------------------------------------------------------------
        // 6. Doublons de position.
        // ------------------------------------------------------------------

        private static void CheckDuplicatePositions(Renderer[] allRenderers, List<string> lines,
            ref int passed, ref int failed)
        {
            var anyFailure = false;

            for (var i = 0; i < allRenderers.Length; i++)
            {
                for (var j = i + 1; j < allRenderers.Length; j++)
                {
                    var a = allRenderers[i].transform;
                    var b = allRenderers[j].transform;

                    // Un objet et sa propre garniture (le contenu d'une gamelle, par exemple)
                    // sont volontairement proches : ce n'est pas un doublon de placement.
                    if (a.IsChildOf(b) || b.IsChildOf(a))
                    {
                        continue;
                    }

                    var distance = Vector3.Distance(a.position, b.position);

                    if (distance < DuplicatePositionMeters)
                    {
                        anyFailure = true;
                        lines.Add($"ECHEC doublon de position : « {PathOf(a)} » et « {PathOf(b)} » " +
                                  $"sont à {distance:0.000} m l'un de l'autre en {FormatPoint(a.position)} " +
                                  $"(seuil {DuplicatePositionMeters:0.00} m).");
                        failed++;
                    }
                }
            }

            if (!anyFailure)
            {
                lines.Add($"OK doublons de position : aucun couple d'objets à moins de " +
                          $"{DuplicatePositionMeters:0.00} m l'un de l'autre parmi {allRenderers.Length} objets.");
                passed++;
            }
        }

        // ------------------------------------------------------------------
        // 7. Échelle aberrante dans une chambre.
        // ------------------------------------------------------------------

        private static void CheckOversizedFurnitureInRooms(Transform building, List<string> lines,
            ref int passed, ref int failed)
        {
            var anyFailure = false;
            var checkedCount = 0;

            foreach (Transform room in building)
            {
                if (!room.name.StartsWith(RoomNamePrefix, StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (var renderer in room.GetComponentsInChildren<Renderer>(true))
                {
                    checkedCount++;
                    var size = renderer.bounds.size;
                    var largest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));

                    if (largest > MaxFurnitureDimensionInRoomMeters)
                    {
                        anyFailure = true;
                        lines.Add($"ECHEC échelle aberrante : « {PathOf(renderer.transform)} » dans " +
                                  $"« {room.name} » mesure {FormatSize(size.x)} x {FormatSize(size.y)} x " +
                                  $"{FormatSize(size.z)} m, plus grande dimension {largest:0.00} m " +
                                  $"(seuil {MaxFurnitureDimensionInRoomMeters:0.00} m).");
                        failed++;
                    }
                }
            }

            if (!anyFailure)
            {
                lines.Add($"OK échelle des chambres : les {checkedCount} objets vérifiés dans les " +
                          $"chambres restent sous {MaxFurnitureDimensionInRoomMeters:0.00} m de plus " +
                          "grande dimension.");
                passed++;
            }
        }

        // ------------------------------------------------------------------
        // Utilitaires communs.
        // ------------------------------------------------------------------

        private static Transform FindRoot(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == name)
                {
                    return root.transform;
                }
            }

            return null;
        }

        private static Renderer FindRenderer(Scene scene, string objectName)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var found = root.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(t => t.name == objectName);

                if (found != null)
                {
                    return found.GetComponent<Renderer>();
                }
            }

            return null;
        }

        private static string PathOf(Transform transform)
        {
            var segments = new List<string>();
            var current = transform;

            while (current != null)
            {
                segments.Add(current.name);
                current = current.parent;
            }

            segments.Reverse();
            return string.Join("/", segments);
        }

        private static string FormatPoint(Vector3 position) =>
            $"({position.x:0.00}, {position.y:0.00}, {position.z:0.00})";

        private static string FormatSize(float meters) => meters.ToString("0.00", CultureInfo.InvariantCulture);

        private static string WriteReport(List<string> lines, int passed, int failed)
        {
            var folder = GauntletCapture.Root;
            Directory.CreateDirectory(folder);

            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture);
            var path = Path.Combine(folder, $"controles-{stamp}.txt");

            var builder = new StringBuilder();
            builder.AppendLine($"controles={passed + failed} reussis={passed} echecs={failed}");

            foreach (var line in lines)
            {
                builder.AppendLine(line);
            }

            File.WriteAllText(path, builder.ToString());

            Debug.Log($"[Gauntlet] {passed + failed} contrôles, {failed} échec(s). Rapport : {path}");
            return path;
        }
    }
}
