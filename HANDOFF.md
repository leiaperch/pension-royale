# Passation

État au 2026-08-08, 98 commits. À lire avant de reprendre.

## En un coup d'œil

Un **clone de Dog Hotel** avec un volet élevage, mobile d'abord, sur assets Synty.
Six scènes : `Pension` (le jeu), `Bain`, `Elevage`, `Agility`, `MainMenu`, et `BancChiens`
(banc d'essai).

**La boucle est jouable de bout en bout** : un client se présente, on accepte le chien, on
le nourrit, on le brosse, on le lave, on joue à la balle, on le sort au jardin, on conclut
le séjour, on encaisse, on décore, on agrandit, on accouple deux résidents.

### Les trois premières choses à faire

1. **Jouer une partie.** Presque tout ce qui suit est vérifié par mesure et par script,
   très peu à l'image.
2. **Regarder un chien se promener.** Il ne traverse plus rien — contrôlé sur quarante
   trajets tirés, chambre et jardin — mais ça n'a **jamais été vu à l'image**, et le
   contournement est ce qui se voit le plus dans le jeu. Reste à savoir s'il est joli.
3. **Relancer la suite EditMode dès qu'on touche à la logique.** Éditeur **fermé**, en
   ligne de commande — c'est la fin d'une plaie qui a coûté une demi-douzaine d'allers-
   retours, le lanceur en éditeur ne progressant que quand la fenêtre a le focus :

   ```
   Unity.exe -batchmode -runTests -testPlatform EditMode
     -projectPath <projet> -testResults tests.xml -logFile tests.log
   ```

   Dernier passage : **178 réussis, 0 échec**. Le menu `Pension Royale > Lancer les tests`
   reste pratique quand Unity est déjà ouvert, mais il exige toujours le focus.

## Ce qui a été mesuré et ne doit pas se refaire à l'œil

Ces chiffres ont coûté cher à obtenir. Les redécider à l'intuition, c'est les reperdre.

| Sujet | Mesure | Où c'est écrit |
|---|---|---|
| Profil d'escalade | La rampe se **monte** : montée de 0,04 à 0,94 m, **8 cm** de marche maximum entre deux relevés, 4 cm à l'entrée. Relevé sur les **triangles** du maillage, hauteur évaluée à chaque abscisse | `PensionSceneBuilder.SampleTopProfile`, `CrossHeightProbe` |
| La bascule n'en est pas une | Son dessus est un plateau uni à **78 cm sur ses deux axes** : c'est une table d'agility, sans plan incliné. Elle se saute, elle ne se monte pas. Mesuré des deux côtés avant de conclure | `PensionSceneBuilder`, `CrossHeightProbe` |
| Clip de saut | `Jump_Running` ne saute **pas** : racine à 0,0 cm, corps à +6,45 m vers l'avant. `Jump_Standing` saute : racine +1,30 m, pattes +1,06 m, 21 cm au sol. Décollage à 0,25 s, réception à 1,15 s | `DogView.JumpRootHeight`, `JumpClipProbe` |
| Densité du décor | jardin **0,26** objet/m², chambres 0,58 à 0,80, salle de bain **1,70** — la seule pièce dont personne ne s'est plaint. Après garnissage : jardin 232 objets, chambres +2 chacune | `DecorProbe`, `PensionSceneBuilder.ScatterGarden` |
| Ce qui bouge | **1 seul** Animator hors chien dans toute la scène, 0 particule, 0 animation d'ambiance. Désormais 225 végétaux balancés par un vent commun | `AmbientLife`, `DecorProbe` |
| Sol de la pension | 12 atlas échantillonnés sur la zone d'UV de la dalle, couleur **et** écart-type. `03_A` gagne : teinte 30°, saturation 7 %, contraste 1 | `PensionSceneBuilder.BuildFloorMaterial` |
| Peinture par pièce | `MaterialPropertyBlock` : 0 draw call de plus mais **8 changements d'état** ; instance de matériau : 0 setPass mais 12 matériaux à gérer | `RoomFurnishing` |
| Vitesse des clips | marche animée pour **1,31 m/s**, course pour **4,93** | `DogView.WalkClipSpeed/RunClipSpeed` |
| Pas de plafond | points de vue à 2,60 m, plongée 24,6°, haut du cadre à 2,1° **sous** l'horizontale : une dalle à 2,90 m est hors champ | `PensionSceneBuilder` |
| Échelle du chien | golden/husky = **2,05 m de long**, soit le double du réel. Assumé, voir `docs/DECISIONS.md` | `BreedDefinition.GetScale` |
| Prestige atteignable | **14 points achetables** pour 790 pièces, **8 emplacements** au départ. `chenil_02` en demande 10 : jouable, sans marge | `ContentSeeder` |
| Génétique | deux porteurs sortent la robe cachée **une fois sur quatre**, écart 0,0002 sur 20 000 tirages | `PuppyFactory`, `LitterOutlook` |
| Seuil d'obstacle | 45 cm. En dessous : tapis 6, frisbee 5, gamelle 8, balle 10, panier 38 — tout ça se marche dessus. Au-dessus : pot 77, niche 1,55, lampe 1,72, armoire 2,11 | `DogNavigation.MinObstacleHeight` |
| Évitement | 40 trajets tirés, graine fixe : **aucune traversée, aucun abandon**, en chambre à 2 m de rayon comme au jardin à 4,5 m et 3,2 m/s | `NavigationProbe` |
| Portée du museau | **0,76 m** devant le pivot, à 0,40 m du sol, mesuré sur le clip du repas à mi-durée. C'est la distance d'arrêt devant une gamelle : le pivot est au milieu d'un corps de deux mètres | `DogView.MuzzleReach`, `MuzzleProbe` |
| Course du corps | le clip de marche fait avancer le corps de **101 cm** par cycle et le ramène d'un bond, 214 cm au galop. Réduit à 2,7 et 6,4 cm dans les copies sur place | `BakeLocomotion`, `LocomotionRuntimeProbe` |
| Parcours d'agility | 74,8 m, 12 obstacles, **18,7 s** à pleine allure. Écart minimum entre deux tapes sans que les fenêtres se chevauchent : **2,4 m**. Le slalom est à 2,7 m, soit 673 ms | `AgilitySceneBuilder`, `AgilityCourseProbe` |
| Franchissement des agrès | l'axe se **mesure** sur l'emprise du prop, mais le **sens** est une décision de jeu : haie et cerceau se franchissent dans la petite dimension (3,6 et 3,5 m de trajet), rampe, bascule et slalom dans la longueur (7,0 / 5,1 / 6,4 m) | `PensionSceneBuilder.Measure` |
| Marge de dérobade | **1,3 m** entre le dernier moment pour taper et l'obstacle. C'est elle qui impose une impulsion à 2,40 m : sans elle, le refus était constaté 30 cm **après** la haie et le chien ne pouvait que la traverser | `AgilityObstacle.SwerveMargin` |

## Les pièges déjà payés

### Outillage — ils ont coûté des heures

- **Le pont coplay tombe sur les appels longs.** La **seconde** `capture_ui_canvas` d'une
  session, et le lancement de la suite EditMode. Ensuite tout expire à 60 s alors qu'Unity
  répond et que son journal tourne : le processus va bien, c'est le pont qui est mort.
  **Committer avant chacun de ces deux appels.**
- **`execute_script` tourne sur l'ancienne compilation** tant qu'Unity n'a pas repris le
  focus. Le constructeur de scène s'exécute alors sans le composant qu'on vient d'ajouter,
  sans erreur ni avertissement. Forcer avec `AssetDatabase.Refresh(ForceUpdate)` +
  `CompilationPipeline.RequestScriptCompilation()`.
- **Modifier un fichier pendant le mode Play recompile et en sort sans rien dire.** Toute
  sonde en coroutine meurt là, et le compteur d'images repart de zéro. **Figer les sondes
  avant `play_game`.** Trois diagnostics perdus dessus.
- **La suite EditMode ne progresse que si la fenêtre Unity a le focus** — sauf en ligne de
  commande, éditeur fermé, où elle tourne seule. Voir plus haut.
- **Un écran monté par un constructeur paraît fini bien avant de l'être.** Les trois
  boutons du menu ont vécu deux jours avec leur image, leur libellé et leur composant
  `Button`, et **aucun `onClick`** : ils s'enfonçaient sous le doigt sans rien faire, sans
  la moindre erreur dans les journaux, puisqu'il n'y a rien à signaler quand il n'y a rien
  à faire. Une capture d'écran ne distingue pas un bouton branché d'un bouton mort.
- **Quand rien n'apparaît dans les journaux, faire écrire au jeu ses propres captures.**
  `StartupScreenshot` prend trois images au démarrage d'un build de développement, et
  l'option `-autoplay` lui fait appuyer lui-même sur « Reprendre » : c'est ce qui a prouvé
  que le menu lançait enfin la partie. Trois images valent mieux que trois hypothèses — la
  panne du menu a été cherchée une demi-heure du côté d'Android alors qu'elle cassait
  partout.
- **Compter un composant d'interface par son nom dans le YAML d'une scène rend toujours
  zéro.** `Button`, `Text` et `EventSystem` y sont des `MonoBehaviour` avec un GUID de
  script, pas des composants natifs. Un `grep "^Button:"` a fait conclure à tort que le
  menu était vide.
- Une sonde en coroutine qui reste sur « en cours » ne signale pas un échec : elle signale
  que le temps ne s'écoule pas. Vérifier `Time.frameCount` avant de conclure.

### Unity — des symptômes qui ne désignent jamais leur cause

- **Échantillonner un maillage par ses sommets ment sur les surfaces planes.** Le relevé du
  dessus de la rampe donnait `0,72 0,95 0,94 **0,00** 0,94` : sur une planche basse
  résolution, dont le dessus n'a de sommets qu'à ses deux bouts, les tranches du milieu
  n'en recevaient aucun. Passer aux **triangles** en leur faisant imposer leur point haut à
  toute leur portée n'a fait qu'échanger le trou contre un plateau — deux grands triangles
  couvrent toute la rampe. Il faut évaluer la hauteur du triangle **à chaque abscisse**, en
  interpolant sur ses arêtes.
- **Une sonde qui ne compare que ses propres relevés est aveugle à la marche d'entrée.**
  `CrossHeightProbe` annonçait « 0,02 m de marche maximum » sur un profil parfaitement
  régulier à 76 cm — où le chien montait donc de 76 cm d'un seul coup en y posant la patte.
  Toujours se demander à quoi le premier relevé est comparé.

- **Les « points blancs partout » n'existent que dans l'éditeur.** Semés sur la pelouse, le
  carrelage et le terrain, en vue Scène comme en vue Game, ils ont l'air d'un défaut de
  rendu majeur. Le même cadre rendu hors éditeur par `ViewpointShot` n'en contient aucun, et
  le **joueur Windows** non plus — vérifié image à l'appui, au même point de vue. Ce sont
  les gizmos des objets vides, et la scène en compte des centaines : points de vue, ancrages,
  emplacements de jeu, fixtures, « Vent ». Le bouton **Gizmos** de la vue Game les éteint.
  Avant de corriger un défaut visuel, le faire constater **par le joueur** : un build Windows
  coûte cinquante secondes, et `-autoplay -pieces N` mène la visite jusqu'au jardin tout seul.
- **Une sonde qui compte doit dire par rapport à quoi.** La première version de `SpeckProbe`
  cherchait des pixels à plus de 0,88 de luminance et renvoyait **zéro** sur une image où les
  points se voyaient à l'œil : ils sont clairs *par rapport au sol*, pas dans l'absolu. Un
  seuil absolu sur une image dont on ne connaît pas l'exposition ne mesure rien.

- **Un clip nommé « Jump » ne saute pas forcément.** `_POLYGON_Dog_Locomotion_Jump_Running`
  avait tout du bon candidat, et il a été choisi sur ce nom-là. Il ne décolle **jamais** —
  0,0 cm de racine — et il pousse le corps de 6,45 m vers l'avant dans sa propre coque avant
  de le ramener d'un bond. C'est le troisième piège du même genre après la marche à 101 cm :
  dans ce pack, le mouvement est porté par `root_joint`, un os du squelette, et
  `applyRootMotion = false` n'y peut rien. **Mesurer le clip avant de le brancher**, avec
  `JumpClipProbe` — il sort la courbe image par image, pas un verdict binaire.
- **Un semis qui refuse de se poser n'est pas forcément trop contraint.** Cent trente
  touffes demandées, seize posées : les incréments du semis, 8,62 sur 26,8 m et 3,85 sur
  9,6 m, valaient 0,32 et 0,40 de leur étendue. La seconde se referme au bout de **cinq**
  pas, si bien que la suite ne visitait que cinq bandes et retombait indéfiniment sur des
  cases prises. Prendre le pas comme une fraction irrationnelle de l'étendue — nombre d'or,
  nombre plastique — et jamais un chiffre rond.

- **Un `ScriptableObject` doit être déclaré dans un fichier qui porte son nom.** Sinon la
  liaison asset↔classe se perd à la réimportation : `m_Script: {fileID: 0}`, assets chargés
  en `null`, table qui paraît pleine et vue vide. Il a fallu lire le YAML pour le voir.
  À la réparation, **supprimer les assets avant de les régénérer** — le générateur les lit
  avant de les recréer, et un asset sans script se lit `null`.
- **`AnimatorCullingMode.CullUpdateTransforms` fige le chien.** La coque porte 118 maillages
  et n'en allume qu'un : l'animator se croit hors champ et cesse d'écrire les transforms.
  Mesuré : la queue parcourt 36° en 0,4 s en `AlwaysAnimate`, **0°** sinon.
- **Le « rechargement » de la marche n'est pas un réglage d'import, et trois fausses pistes
  y mènent.** Le mouvement racine était déjà neutralisé, mesuré à 0,00 m/s, et l'à-coup
  restait : la translation est portée par **`root_joint`**, un os du squelette qui déforme
  le maillage comme les quatre-vingts autres. Les quatre combinaisons de « Root Motion
  Node » et de « Bake Into Pose » ont été essayées et mesurées, **toutes les quatre rendent
  exactement 101,1 cm**. Et « Bake Into Pose » va dans le mauvais sens : ranger le
  déplacement dans la pose, c'est le garder. `BakeLocomotion` produit donc des copies
  `.anim` où les courbes de position de `root_joint` sont aplaties, et le contrôleur les
  préfère aux clips du FBX. Outil : `Pension Royale > Figer la racine des clips de marche`.
- **`SampleAnimation` ne voit pas le mouvement racine.** Il applique les courbes brutes.
  Une sonde bâtie dessus donne le même chiffre quel que soit le réglage, ce qui ressemble à
  « le réglage ne sert à rien » et veut dire « ma mesure ne le regarde pas ». Pour juger
  d'une animation comme le jeu la joue, monter un `PlayableGraph` sur un `Animator` — voir
  `LocomotionRuntimeProbe`.
- **Le nœud de mouvement racine appartient à l'avatar**, donc au modèle qui porte le
  squelette (`Unity_SK_Animals_Dog_01.fbx`), pas aux FBX d'animation ni au prefab
  `SK_Dog_ALL_01`, qui n'est même pas un modèle. Le régler ailleurs ne fait rien, en
  silence.
- **Une transition d'un état vers lui-même sur un clip qui boucle déjà** relance l'état à
  chaque tour avec un fondu : un hoquet par cycle. Ne jamais en poser.
- **Les pivots Synty sont sur un bord ou un coin, jamais au centre.** Un panneau tourné à
  90° pousse son épaisseur vers +X monde, ce qui rend l'espace utile **asymétrique**. Les
  plinthes ont en plus leur propre décalage, dessinées pour un autre kit.
- **`Physics.SyncTransforms()`** avant tout rayon lancé en mode édition après une
  reconstruction, sinon on mesure la scène d'avant.
- Les matériaux Synty utilisent leur propre shader : la texture est `_Albedo_Map`, la
  teinte `_BaseColor`. Ni `mainTexture` ni `_BaseMap` ne les trouvent.
- **Un balayage de sphère qui démarre dans un volume rend une distance nulle dans toutes
  les directions.** Donc aucune direction préférable à une autre, donc un chien figé contre
  son mur — et ça arrive dès qu'on longe une cloison d'un peu près. Les moustaches sont
  des **rayons**, pour cette raison : un rayon part d'un point, et ce point n'est dans un
  mur que si le chien l'est aussi.
- **Un rayon lancé depuis l'intérieur d'un volume n'en rapporte pas les faces arrière.**
  Un chien qui a réussi à entrer dans une cloison en ressort donc tranquillement de
  l'autre côté, sans jamais rien voir : le sondage ne sert plus à rien une fois dedans.
  D'où le pas borné par la distance libre — **l'évitement ne suffit pas, il faut empêcher
  d'entrer**.
- **Les volumes de préhension ne sont pas des meubles.** Celui de la gamelle fait 50 cm de
  haut pour qu'on la vise au doigt sur un téléphone, alors que la gamelle en fait 8. Posé
  solide, l'évitement y voyait une armoire et le chien refusait d'approcher sa propre
  gamelle. Il est désormais **déclencheur** : la désignation au doigt les traverse
  (`queriesHitTriggers` vaut vrai et personne n'y touche), le sondage les ignore.

### Ce projet — des règles qui ne se devinent pas

- **Une pièce sans occupant est une pièce sans rien.** Aucun chien n'y vit, donc rien ne
  s'y sélectionne, donc ni étagère d'outils ni fiche. La salle de bain était ainsi le seul
  endroit du jeu d'où l'on ne pouvait pas donner un bain : il fallait ressortir, retrouver
  la chambre du chien et passer par sa fiche. La douche s'appelle maintenant en double
  tape, comme les agrès du jardin. La salle d'élevage et l'accueil sont dans le même cas —
  vérifier qu'ils ont bien, eux aussi, de quoi agir sur place.
- **Le `MaterialPropertyBlock` est incompatible avec le SRP Batcher, et ça ne se voit que
  sur l'appareil.** Sur téléphone, murs et dalles — et eux seuls, c'est-à-dire exactement
  les surfaces que `RoomFurnishing` repeignait par bloc — s'affichaient en mosaïque de
  fragments d'atlas, laissant voir le décor derrière, pendant que chiens et meubles étaient
  parfaits. Sur un pilote de bureau, rien. La peinture passe donc par des **instances de
  matériau**, une par matériau partagé et par pièce, détruites avec elle.
  La mesure d'origine, qui avait fait choisir le bloc, reste dans le code : elle dit ce que
  **coûte** le remède, pas ce qu'il fallait choisir. Un banc d'essai sur PC ne pouvait pas
  voir le seul argument qui comptait.
- **Une capture de l'appareil vaut dix hypothèses.** Le diagnostic de ces murs a coûté cinq
  fausses pistes — profondeur, mipmaps, LODGroup, rendus superposés, shaders — toutes
  mesurées et toutes fausses. Ce qui a tranché, c'est une phrase (« surtout les murs ») et
  deux captures d'écran. **Demander l'image avant de mesurer**, et se souvenir que le
  détail qui désigne le coupable est souvent ce qui va *bien* : ici, que les chiens et les
  meubles soient impeccables.
- **`UIKit` pose toutes ses images en `raycastTarget = false`.** Un panneau qui doit
  intercepter le doigt pose sa propre cible, et **sur le `ScrollRect` lui-même** s'il y a du
  défilement : en ancêtre, l'évènement de glissé ne descend jamais.
- **`SelectionChanged` ne dit pas d'où vient la sélection**, et `Select` sort en tête quand
  le chien est déjà celui de la pièce — donc taper le chien courant, le cas le plus
  fréquent, ne levait rien. D'où `DogTapped`, qui doit partir **après** `Select` : levé
  avant, la fiche s'ouvre puis `Select` la referme aussitôt.
- **La sélection automatique ne doit pas tourner tant qu'un écran est ouvert**, sinon elle
  change le chien courant sous les doigts et referme le panneau une seconde après.
- **`SM_Prop_Obstacle_TubeJump_01` n'est pas un tunnel mais un cerceau.** Il se franchit
  **au travers**, donc dans sa petite dimension, comme une haie. Pris pour un tunnel et
  parcouru dans sa longueur, le chien le traversait par le côté. La mesure de l'emprise ne
  dit pas ce qu'est l'objet : elle donne les deux axes, le sens reste une décision.
- **Ce qui se mesure pour l'axe doit se mesurer pour la hauteur.** Les distances de saut
  avaient été posées à l'œil — 0,95 m pour une haie haute de 1,27 — pendant que l'axe de
  franchissement, lui, se mesurait sur le même objet au même moment. Résultat : le chien
  passait 82 cm **à l'intérieur** de la haie et 1,16 m à l'intérieur du cerceau, sans que
  l'évitement soit en cause (les 131 objets du jardin ont tous leur collider). Le
  franchissement quitte volontairement l'évitement : la hauteur est alors la **seule** chose
  qui le protège, et elle se déduit désormais du sommet mesuré plus 25 cm.
  Même piège sur l'écart du slalom, pris sur la dimension qu'on parcourt au lieu de la
  perpendiculaire. `CrossHeightProbe` chiffre les deux.
- **Un agrès se franchit selon son axe, pas selon d'où l'on vient.** Le premier jet
  traversait dans la direction d'où arrivait le chien : il sautait donc la haie le long de
  sa barre une fois sur deux, et prenait le tunnel en travers. L'axe se mesure sur
  l'emprise du prop — petite dimension pour ce qui se saute, longueur pour ce qui se
  parcourt — et le côté d'entrée se choisit en projetant la position du chien dessus.
  Trois distances à ne pas confondre, elles ont été mélangées une fois chacune : le
  **recul d'arrêt** (où l'on s'arrête devant), la **demi-longueur du franchissement** (sur
  quelle distance on traverse), et la **portée du museau** (où tombe sa tête).
- **Un point d'usage fixe posé devant un meuble est un piège.** Une gamelle n'a pas de face
  avant : le chien en faisait le tour pour se poser toujours du même côté, puis s'arrêtait
  encore 45 cm avant ce point — soit jusqu'à un mètre de sa gamelle, après l'avoir
  dépassée. Il vise maintenant l'objet lui-même et s'arrête à `DogView.MuzzleDistance`, du
  côté d'où il vient. **Empiler un décalage de visée et un seuil d'arrivée, c'est empiler
  deux erreurs.**
- **La caméra coupe d'une pièce à l'autre, elle ne voyage pas.** Elle glissait vers sa
  nouvelle vue de repos, donc en ligne droite d'un point de vue à l'autre : mesuré, le
  segment de la salle d'élevage au chenil fait 21,6 m et traverse **deux** cloisons. Une
  pension se feuillette, elle ne se parcourt pas. L'amorti reste pour la mise au point sur
  un chien, qui ne quitte jamais sa pièce.
- **Une faute doit être décidée avant d'être commise.** Le refus était constaté à la sortie
  de la fenêtre de tir, c'est-à-dire 30 cm **après** la haie : trop tard pour se dérober,
  donc le chien la traversait. Toute la géométrie du jugement en dépend — c'est la marge de
  dérobade qui impose la distance d'impulsion, et non l'inverse. Le même raisonnement vaudra
  pour n'importe quelle animation d'échec qu'on voudra ajouter ailleurs.
- **Les règles d'un mini-jeu vivent hors des MonoBehaviour.** `AgilityRun` ne connaît ni
  Unity ni le temps qui passe : elle avance en **mètres**, ce qui rend les fenêtres de tir
  indépendantes de l'allure et de la cadence d'images, et surtout vérifiables sans jouer.
  C'est la seule façon de savoir si l'on rate parce que la fenêtre est trop serrée ou
  parce qu'on est maladroit. Le même partage vaut pour le dressage qui reste à écrire.
- **Une position de décoration est locale à la pièce**, jamais monde : la scène est
  reconstruite à chaque démarrage.
- **L'état « au jardin » est dans la sauvegarde**, pas dans la scène, pour la même raison.
- Le constructeur tourne en boucle : **écraser ses assets, jamais `GenerateUniqueAssetPath`**,
  qui en sème un de plus à chaque passe.

## Ce qui reste, par ordre

1. **Jouer le parcours d'agility, qui n'a jamais été joué.** Il est complet et mesuré
   (voir plus bas), mais le mode Play tue le pont d'outillage : **personne n'y a touché**.
   C'est un jeu de rythme, donc tout se joue au ressenti des fenêtres de tir. Les deux
   constantes à retoucher en premier si ça ne va pas sont `AgilityRun.PerfectWindow` et
   `GoodWindow` ; elles sont en **mètres**, pas en secondes, et les tests les tiennent.
   Attention : élargir `GoodWindow` recule l'échéance et **mange la marge de dérobade**.
   Au-delà de 1,1 m gagné, il faut aussi reculer les distances d'impulsion, sinon le chien
   se remet à traverser ce qu'il refuse. `AgilityCourseProbe` le dit en une ligne.
   Deux choses n'ont de sens qu'à l'image et sont donc à regarder en premier : le zigzag du
   slalom (le chien passe de l'autre côté de chaque piquet) et le contournement d'un refus
   (il freine, s'écarte de 1,7 m, repasse à côté). Les deux sont dans `AgilityController`,
   pas dans les règles.
2. **Donner une règle aux agrès du jardin.** Une double tape y appelle tous les chiens
   sortis, qui franchissent l'agrès deux fois avant de reprendre leur promenade, et ça leur
   coche un jeu. Mais il n'y a toujours ni chronomètre, ni score, ni enchaînement : c'est
   une figure, pas encore un jeu. Le déplacement et le franchissement étant faits, c'est
   l'endroit où ajouter de la règle coûterait le moins.
3. **Le dressage** (GDD §4.3), le second mini-jeu : une séquence assis / couché / pas
   bougé à reproduire sur quelques tours. Rien n'est commencé. Il n'a pas besoin de scène,
   contrairement au parcours : c'est un écran posé sur la chambre.
4. **Les stades de croissance des chiots** (GDD §4.6) : chiot, jeune, adulte. Aujourd'hui
   un chiot naît adulte.
5. **Le barème du prestige**, à arbitrer : 14 points achetables pour un chenil agrandi qui
   en demande 10, sans marge. Le trophée de concours (6 points) a désormais sa source —
   les tickets du parcours d'agility — donc la marge existe, mais elle se mérite. À
   revérifier une fois le parcours joué pour de vrai.
6. **Les robes n'ont pas de nom** : l'écran d'élevage affiche « Robe 1, 2, 3 ». Un champ sur
   `BreedDefinition` suffirait.
7. **Le tempérament vit sur la race, pas sur l'individu.** Deux chiens de même race ont donc
   exactement le même caractère, et l'héritage de portée ne peut rien transmettre.
   `PuppyFactory.Inherit` calcule déjà ce qu'il devrait être, prêt à brancher.
8. Tickets restants : J1-20 audio, J1-21 build Android.

## Ce qui n'a jamais été vu à l'image

À peu près tout ce qui a été fait le 7 et le 8 août est vérifié **par script** — composants
présents, références câblées, positions mesurées, probabilités comptées, trajectoires
rejouées — et très peu à l'écran. Le mode Play tue le pont, et une seule capture d'UI
passe par session.

Une partie jouée le 8 août a rendu quatre reproches d'un coup sur le repas, et **les trois
qui ont pu être mesurés venaient tous d'ailleurs que là où on les cherchait** :

- il partait en arc → l'évitement faisait avancer le chien là où il regarde, ce qui n'a de
  sens que pendant un contournement ;
- il n'allait pas droit à sa gamelle → il visait un point fixe posé d'un côté de celle-ci ;
- il mangeait à côté → il s'arrêtait encore 45 cm avant ce point ;
- **il traînait avant de partir** → rien de mesuré. C'est peut-être le même détour vu comme
  de la lenteur, mais ce n'est pas établi. **À reprendre en jouant.**

Ce que les chiffres ne disent toujours pas : si un contournement se lit comme une décision
ou comme une glissade, et si le chien oscille en approchant d'un mur.

Restent laids et non traités : le tapis beige sur sol beige, la cabine de douche du bain
rendue en pavé gris opaque, et les murs d'un bleu franc jamais confronté à la référence.

## Les outils

| Commande | Effet |
|---|---|
| `Pension Royale > Tout reconstruire` | Refait les quatre scènes et les déclare au build |
| `Pension Royale > Construire le terrain de concours` | Refait la seule scène du parcours |
| `Pension Royale > Construire la coque de chien` | Refait `Dog.prefab` et son contrôleur unique |
| `Pension Royale > Figer la racine des clips de marche` | Enlève le déplacement racine des clips de locomotion |
| `Pension Royale > Lancer les tests` | Suite EditMode, rapport dans le cache temporaire |
| `Pension Royale > Gauntlet - contrôler la scène` | Contrôles automatiques, rapport dans `Gauntlet/` |

Sondes de diagnostic, dans `Scripts/Editor/` : `FadeProbe` (le fondu d'animation, hors
jeu), `RootMotionAudit` (déplacement racine des clips), `AnimAudit` (états et transitions),
`RayProbe` (ce que le doigt touche), `GardenFraming` (trous dans le cadre), `TickProbe`
(le temps s'écoule-t-il), `ObstacleProbe` (ce qui porte un collider, et à quelle hauteur),
`NavigationProbe` (les chiens traversent-ils encore, et vont-ils droit),
`JumpClipProbe` (la courbe d'un clip de saut, image par image), `DecorProbe` (densité par
zone, ce qui bouge, catalogue inutilisé), `ViewpointShot` (rend les points de vue du jeu
en PNG dans `Captures/`, **sans build ni mode Play** — c'est la façon la moins chère de
regarder), `StrayPropProbe` (un objet de jardin égaré dans le bâtiment),
`LocomotionRuntimeProbe` (ce que l'animator joue vraiment), `LoopSeamAudit` (la couture
d'une boucle), `MuzzleProbe` (où est le museau quand il mange), `LocomotionExperiment`
(banc d'essai des réglages d'import — il laisse le projet sur son dernier essai, appeler
`Reset` après).

`NavigationProbe` mérite un mot, parce qu'elle contourne le principal handicap du projet :
le mode Play tue le pont, donc on ne peut pas regarder un chien marcher. Elle **rejoue
l'intégration de `DogAgent` à la main**, à pas fixe, en mode édition. Deux règles à tenir
si on la modifie : elle doit rester le miroir exact de la boucle de `DogAgent` — sinon
elle contrôle un jeu qui n'existe pas — et son verdict ne doit **rien** emprunter au code
testé. L'évitement travaille au rayon, le verdict travaille sur les boîtes englobantes.
Un contrôle qui réutilise la fonction qu'il vérifie ne vérifie rien.

Ces boîtes sont d'ailleurs plus grosses que les objets : celle d'une niche à toit pentu a
les coins vides. Quelques centimètres d'« enfoncement » sur un objet rond ne sont pas
forcément visibles ; une traversée franche, si.

Le pilotage à distance passe par `execute_script` de coplay, sur un fichier contenant une
classe avec une méthode `public static Execute()`.

## Le contrôle automatique, et son calibrage

`GauntletChecks` sort beaucoup de faux positifs, connus et vérifiés un par un : les
« flottants » sont les vitres, rideaux, appliques et suspensions, qui sont censés être en
l'air ; les « doublons de position » sont des coïncidences de pivots sur la grille de
2,50 m. **Ce qui compte, ce sont les « mur traversé » et les « objet enfoncé ».**
