# Passation

État au 2026-08-08, 76 commits. À lire avant de reprendre.

## L'objectif tel qu'il est maintenant posé

Un **clone de Dog Hotel**, plus le chenil et l'élevage, avec les assets Synty qu'on a.
Les écarts avec la référence se corrigent par la [boucle de comparaison](docs/GAUNTLET.md),
pas au jugé.

## Ce qui vient de changer, et qui change tout

**La caméra est dans la pièce.** Les 18 captures officielles téléchargées dans
`refs/doghotel/` ont tranché : Dog Hotel ne survole pas un bâtiment ouvert. On est à
l'intérieur d'une pièce fermée, caméra à hauteur d'homme en trois-quarts, et le chien
occupe un bon tiers de l'image.

`Menu/RoomTour.cs` promène la caméra sur neuf points de vue, mesurés dans la scène :
accueil, quatre chambres, salle de bain, deux chenils, jardin. Toute la conception qui
précède cette découverte supposait une vue d'ensemble, donc **méfiance sur tout ce qui
date d'avant**.

## À FAIRE EN PREMIER : jouer une partie

Une partie a enfin été observée en jeu, et elle a livré deux défauts que la lecture
n'aurait pas donnés : les traits sans script, et la caméra arrachée hors de la pièce par
la sélection automatique. Les deux sont corrigés et revérifiés en jeu — la caméra reste à
2,60 m sur son point de vue, l'étagère d'outils est visible, un chien est choisi.

**LA PREMIÈRE CHOSE À FAIRE : relancer la suite EditMode.** Dernier chiffre confirmé :
**140 réussis, 0 échec**, avant l'ajout de `AccessoryShopTests` (6 tests de plus, jamais
exécutés).

Le lancement faisait tomber le pont coplay à chaque fois, quatre fois dans la journée :
`TestRunnerApi.Execute` monopolise le fil de l'éditeur, que le pilotage à distance attend
lui aussi pour rendre sa réponse. Les deux s'attendaient, la commande expirait, et le
rapport restait bloqué sur « en cours » faute de rappel de fin. `EditModeTestRunner.Run`
diffère maintenant le lancement d'une image. **Ce correctif n'a jamais été compilé** — le
pont était déjà tombé quand je l'ai écrit. C'est la première chose à vérifier, et elle se
vérifie en lançant les tests.

L'ordre qui couvre le plus de terrain en une fois :

1. Taper les deux flèches de navigation, passer les neuf pièces.
2. **Faire glisser un doigt horizontalement** : la caméra tourne maintenant autour de la
   pièce au lieu de se déplacer à travers les murs. Pincer pour approcher.
3. Ouvrir la boutique, acheter, regarder le bandeau de pièces bouger.
4. Verser des croquettes dans une gamelle, **caresser le chien pendant qu'il mange** —
   c'est exactement le geste qui figeait tout avant.
5. Sortir un chien au jardin depuis sa fiche, puis lui lancer la balle et la relancer
   pendant qu'il court.
6. Envoyer un chien au bain et **en ressortir sans finir**, par le bouton « Revenir ».

## L'interface, allégée le 2026-08-08

Le reproche était : « l'UI est trop lourde, je ne dois pas avoir l'accueil tout le temps,
et je ne dois avoir la fiche que si j'ai demandé de la dérouler ». L'accueil et la fiche
s'affichaient en permanence, se recouvraient, et recouvraient le bandeau et la plaque.

**Mesuré en jeu, surface occupée : 5 % de l'écran au démarrage, 2 % en aménagement.**

- L'accueil est réduit à une pastille qui ne porte que le nombre de candidats. Dépliée, la
  file **prend la place de la pastille** au lieu de se dérouler dessous, où elle descendait
  dans la flèche de navigation.
- La fiche ne s'ouvre que sur demande : taper le chien, ou son onglet en bas à gauche.
- **Un écran ouvert efface les autres.** `PensionRunner` porte `IsFurnishing`,
  `IsSheetOpen` et l'évènement `ModeChanged` ; `RoomNavUI` est le modèle à copier.

**Le piège à connaître avant de toucher à la sélection :** `SelectionChanged` ne dit pas
d'où vient la sélection, et `Select` sort en tête quand le chien est déjà celui de la
pièce — donc tapoter le chien courant, le cas le plus fréquent, ne levait **rien**. D'où
`DogTapped`.

Et l'ordre compte, ça a coûté une passe : `DogTapped` doit partir **après** `Select`.
Levé avant, la fiche s'ouvrait sur un chien qui n'était pas encore le sélectionné, et
`Select` signalait le changement juste derrière, ce qui la refermait aussitôt.

## Le jardin, et pourquoi il était mort

Le jardin porte un parcours d'agility et un lanceur de balle, et **rien n'y menait** :
c'est une pièce sans `RoomDefinition`, donc sans occupant, donc sans chien sélectionné,
donc sans étagère d'outils. On y arrivait pour regarder une pelouse.

`PensionRunner.TakeOutside` / `BringBack` y emmènent un chien, **un seul à la fois** — le
déplacement est en ligne droite sans évitement, deux chiens dans le même espace se
marcheraient dessus. Le chien est **posé** et non emmené à pied, pour la même raison :
traverser la pension depuis une chambre lui ferait franchir trois cloisons. La sortie
compte comme la tâche « Le sortir » du séjour.

Seul coin libre restant : le bas gauche est pris par l'onglet de la fiche. Inventaire
complet des ancrages : haut gauche pastille d'accueil, haut centre plaque de pièce, haut
droite bandeau pièces/prestige, bords à mi-hauteur les flèches, droite la fiche, bas
droite « Boutique », bas centre l'étagère d'outils.

## Ce que le rendu est devenu, et ce qui reste laid

La pension avait un sol en `Plane` primitif beige, aucun plafond, aucune plinthe, et une
caméra qui effaçait le fond en bleu uni — au-delà de la pièce il n'y avait littéralement
rien. Il y a maintenant 48 dalles du kit modulaire, des plinthes, une suspension et une
applique par pièce, et un panneau de mur du fond sur deux percé d'une fenêtre à rideaux
qui donne sur le jardin. **Pas de plafond, et c'est mesuré** : les points de vue sont à
2,60 m et plongent de 24,6°, donc le haut du cadre reste 2,1° sous l'horizontale — une
dalle à 2,90 m est hors champ depuis toutes les pièces, mais couperait le soleil.

Le sol a été choisi par la mesure. Les douze atlas du pack ont été échantillonnés sur la
zone d'UV de la dalle, en relevant couleur moyenne **et** écart-type, parce que la moyenne
seule ne distingue pas une surface calme d'un damier. Le tableau complet est dans
`PensionSceneBuilder.BuildFloorMaterial`. Ne pas refaire ce choix à l'œil.

Restent laids, et non traités :
- **Le tapis reste beige sur sol beige.** Le sol crème l'a même aggravé. C'est du
  matériau, pas du placement.
- **La cabine de douche de la salle de bain se lit comme un pavé gris uni** : son verre
  est un maillage à part qu'URP rend opaque.
- Les murs sont un bleu franc, jamais confronté à la référence.

## Ce qui a été réparé le 2026-08-07, et pourquoi ça se voyait mal

- **Le repas ne se terminait jamais.** `DogView` faisait un `StopAllCoroutines()`
  partagé : une caresse pendant le repas avalait le rappel, et c'est ce rappel qui vide
  la gamelle, compte le soin et relance la promenade. La gamelle restait pleine et
  refusait toute nouvelle croquette, le chien restait en pause pour toujours.
- **Aucun trait ne s'appliquait, et il a fallu deux passes pour trouver pourquoi.**
  La première explication — un cache vide gardé toute la session — était vraie mais
  n'était qu'un symptôme. La vraie cause : les quinze assets de trait portaient
  `m_Script: {fileID: 0}`, donc **aucun script attaché**, donc chargés en `null`. La table
  paraissait pleine, les GUID correspondaient aux fichiers, et rien ne désignait la cause ;
  il a fallu lire le YAML des assets.
  La règle Unity derrière : **un `ScriptableObject` doit être déclaré dans un fichier qui
  porte son nom.** `DogTrait` vivait dans `TraitData.cs`. Il est maintenant dans
  `DogTrait.cs`, et il doit y rester.
  À la réparation, supprimer les assets avant de les régénérer : le générateur lit l'asset
  avant de le recréer, et un asset sans script se lit `null`.
- **Le bain était un cul-de-sac.** Sans frottage à 100 %, aucune sortie. Et la
  progression forçait une tache fantôme quand aucune n'était posée, ce qui rendait la
  fin mathématiquement inatteignable — piège garanti.
- **La balle ne faisait rien.** Elle jouait une caresse et remplissait une jauge.
  Il y a maintenant un lancer au geste, une course, un rapport, une boucle.
- **Le chien était une statue, et ce n'était pas le rig.** Les 664 courbes du clip
  retombent bien sur la hiérarchie, l'avatar est valide, le contrôleur assigné. La coque
  porte 118 maillages sous un seul squelette et n'en allume qu'un : l'animator calculait
  sa visibilité sur des renderers presque tous éteints, se croyait hors champ, et cessait
  d'écrire les transforms. Mesuré : la queue parcourt 36° en 0,4 s en `AlwaysAnimate`
  contre 0° en `CullUpdateTransforms`.
- **Les outils étaient introuvables.** L'étagère exigeait que la caméra soit
  « focalisée », un état hérité de la vue d'ensemble qui n'arrivait plus jamais. La balle
  et les croquettes existaient sans qu'on puisse les attraper.
- **La caméra ne tournait pas** et son zoom, borné en altitude entre 4 et 14 m pour des
  points de vue à 2,6 m, l'arrachait hors de la pièce par le plafond.

## LA BOUTIQUE : ce qui est demandé, et où ça en est

**Ce qui existe aujourd'hui n'est pas ce qui est demandé.** `UI/ShopUI.cs` est une liste
avec un bouton « Acheter ». La demande, reformulée et validée le 2026-08-07 :

> La boutique est un **écran d'aménagement plein écran**, avec deux onglets. Décoration :
> on choisit un objet, **on le voit dans le box ou le bureau**, on le pose et on le tourne
> comme dans les Sims. Accessoires : **on l'essaie sur le chien** avant d'acheter. Et on
> repeint les murs et les sols.

Deux arbitrages tranchés par l'utilisatrice, à ne pas rediscuter :
- L'écran est un **mode plein écran dans la scène de la pension**, pas une scène séparée :
  on décore sa vraie pièce, avec ses vrais murs.
- La peinture s'applique **par pièce**, murs et sol.

### Fait, et testé
Le modèle de données, dont tout le reste dépend.
- `Rooms/PensionRooms.cs` : `PlacedDecor` (itemId, position **locale à la pièce**, angle),
  `RoomState.PlacedDecor`, `MoveDecor`, `Paint`, et couleurs mur/sol par pièce.
  **La position est locale, et doit le rester** : en coordonnées monde, une pièce déplacée
  par le constructeur emporterait ses meubles à l'ancien endroit.
  Le canal alpha des couleurs sert de témoin « jamais repeint » — `JsonUtility` écrit une
  couleur absente à zéro, et un défaut blanc serait indiscernable d'un choix réel.
- `Dogs/DogInstance.cs` : `AccessoryIds`, les accessoires portés.
- `Shop/DogAccessory.cs` : le catalogue, qui **reconstruit le nom du maillage à allumer**.
- `Dogs/BreedDefinition.AccessoryFamily`, déduit du nom du maillage de la race.

### La bonne nouvelle, mesurée
La coque `Dog.prefab` porte **90 maillages d'accessoires** sous le même squelette :
6 gilets par race (`SK_Chr_Attach_Vest_{Type}_{Famille}_01`), 4 accessoires de tête en
3 tailles (`SK_Chr_Attach_Head_{Type}_{Taille}_01`), et un collier par race sous forme de
variante de corps. **Rien à modéliser** : vendre un gilet revient à en allumer un, via
`DogView.SetAttachment`, exactement comme changer de race allume un corps.

`Tests/EditMode/AccessoryTests.cs` confronte chaque nom reconstruit à ce que la coque
contient vraiment, pour les 4 races × 6 gilets et les 3 tailles × 4 accessoires de tête.
Sans ces tests, un motif faux ne planterait pas : il vendrait un accessoire invisible.

### Aussi fait, et mesuré en jeu
- `Rooms/RoomFurnishing.cs` instancie les décos posées à leur position locale et applique
  la peinture. Écart mesuré entre position attendue et obtenue : **0,0000**. Vingt
  rafraîchissements d'affilée ne reconstruisent rien (empreinte de l'état).
- **La peinture est un `MaterialPropertyBlock`, et le choix est mesuré**, pas supposé :
  il ne coûte aucun draw call mais **8 changements d'état**, parce que les renderers
  concernés sortent du lot groupé. Une instance de matériau par pièce coûte 0 setPass mais
  12 matériaux à créer, réassigner et détruire à chaque changement. Le tableau complet est
  dans le rapport ; ne pas refaire ce choix à l'intuition.
- `Shop/AccessoryShop.cs` + `Editor/AccessorySeeder.cs` : dix accessoires générés, un seul
  par emplacement, et l'étal écarte ce que la race ne sait pas porter.
- La fiche du chien et l'étagère d'outils **ne sortent plus du box** : la sélection passe
  par la chambre dont l'ancrage est le plus proche, et lâche le chien en quittant la pièce.
  Mesuré sur les neuf pièces : rien à l'Accueil, au Jardin ni à la Salle de bain.

### L'écran est fait, et mesuré en jeu
`UI/FurnishingUI.cs` (qui **remplace** `ShopUI.cs`, supprimé) et `UI/DecorGhost.cs`.
Deux barres et le milieu libre : un panneau centré aurait masqué exactement la pièce qu'on
aménage, et pendant la pose le catalogue s'efface, puisqu'il occupe la zone où l'on traîne
le meuble.

Chiffres relevés : pose à **0,0000 m** de la position attendue et 155,0° pour 155
enregistrés ; reprise d'un objet déjà posé ; essayage d'un accessoire allumé **sans débit**
(5035 pièces avant et après) puis éteint à l'annulation ; peinture relevée exactement aux
teintes demandées sur 4 panneaux et 4 dalles.

Deux pièges qui ne vont pas de soi, et qui sont documentés dans le code :
- **`UIKit` pose toutes ses images en `raycastTarget = false`.** Les barres doivent donc
  poser leur propre cible, sinon le doigt les traverse et va parler à la caméra.
- La cible du catalogue est posée **sur le `ScrollRect`**, pas sur la racine de la
  surface : en ancêtre, l'évènement de glissé ne descend jamais jusqu'à lui.

### Reste à faire
1. **Rien de bloquant.** Ce qui suit est du confort.
2. `RoomFurnishing` n'expose ni son `roomId` ni son ancrage, d'où un tableau rempli à la
   main par le constructeur de scène. Deux propriétés en lecture seule supprimeraient ce
   doublon et son risque de désynchronisation.
3. Le fantôme de pose est borné **en dur à ±2,2 m**, la demi-pièce de 5 m.
   `RoomDefinition` ne porte aucune dimension : une pièce d'un autre gabarit déborderait.
4. L'accueil et la salle de bain ont un `RoomFurnishing` câblé mais **pas de
   `RoomDefinition`**, donc pas d'état : ils resteront inertes tant qu'on ne leur en donne
   pas une. Rien à refaire côté scène ce jour-là.
5. **Rien de l'écran n'a été vu à l'image.** La mise en page — chevauchements, lisibilité
   des fiches, contraste de l'onglet actif — n'est validée que par ses coordonnées. Et le
   geste réel au doigt n'a jamais tourné : aucune image ne s'écoule pendant un relevé par
   script.

### Deux choses vues et non expliquées
- **Au tout premier lancement, la partie est partie seule dans la scène `Bain`**, sans
  qu'on touche à rien. Redémarrer suffit. Observé une fois, jamais reproduit ; ça sent le
  `BathHandoff` resté en attente ou un bouton de la fiche déclenché tout seul.
- Les dix `DecorItem` n'ont pas été vérifiés un par un : `RoomFurnishing` journalise un
  avertissement pour tout objet sans prefab, c'est le premier endroit où regarder si une
  décoration achetée n'apparaît pas.

## À faire, par ordre d'importance

1. **Vérifier en jeu que le déplacement du chien passe.** C'est le dernier reproche non
   tranché. Deux causes ont été corrigées et mesurées : le chien était une **statue**
   (culling, voir plus bas), et ses pattes patinaient de 27 % en course parce que la
   vitesse de déplacement ne parlait pas au clip. Il faut regarder ce qu'il en reste.
   La locomotion demeure une ligne droite sans navigation ni évitement.
2. **Rapprocher la palette.** Mesurée sur la référence : bois chauds, crèmes, kakis,
   aucune couleur vive au-delà de 3 % de l'image. Nos aplats beige et vert saturés sont
   hors sujet. Voir [REFERENCE_DOGHOTEL.md](docs/REFERENCE_DOGHOTEL.md).
3. **Le mobilier du pack Town est à l'échelle d'une maison.** Armoire de 2,11 m et
   bibliothèque de 2,19 m dans une chambre de 5 m : elles écrasent tout. Mesurer avant
   de poser, systématiquement.
4. **Le tapis se lit comme une feuille de papier.** Aplat beige sur sol beige.
5. **Trancher : journées ou temps réel.** La référence tourne par journées qu'on clôt à
   la main pour encaisser. Nous sommes en temps réel avec décroissance hors ligne. Ce
   n'est pas forcément un défaut, mais ça doit être une décision écrite dans
   `docs/DECISIONS.md`, pas une divergence subie.
6. **J1-18, glisser-déposer de la décoration.** C'est le trou le plus large qui reste :
   on peut acheter une décoration, elle a un effet réel sur le confort et le prestige,
   mais **elle n'apparaît jamais dans la pièce**. `DecorItem.Prefab` n'est instancié nulle
   part, et `RoomState` ne stocke qu'une liste d'identifiants, sans position ni rotation —
   « l'agencement restauré à l'identique » est hors d'atteinte sans changer le format de
   sauvegarde. Le glisser-déposer 3D existe déjà (`WorldToolTray`) et est réutilisable.
7. Tickets restants ensuite : J1-20 audio, J1-21 build Android, puis le jalon 2.
   J1-11 (balle) est fait : lancer au geste, course, rapport, boucle, rendement
   décroissant.

## Les outils

| Commande | Effet |
|---|---|
| `Pension Royale > Tout reconstruire` | Refait la scène complète |
| `Pension Royale > Gauntlet - prendre les vues` | Sept cadrages fixes dans `Gauntlet/<horodatage>/` |
| `Pension Royale > Gauntlet - contrôler la scène` | Contrôles automatiques, rapport dans `Gauntlet/` |
| `Pension Royale > Lancer les tests` | Suite EditMode, rapport dans le cache temporaire |

Le pilotage à distance passe par `execute_script` de coplay, sur un fichier contenant une
classe avec une méthode `public static Execute()`.

## Pièges déjà payés, à ne pas repayer

- **Les prefabs `SM_Chr_` du pack Town sont statiques, figés en croix.** Le vrai contenu
  riggé est dans `Characters.fbx`, avatar Humanoïde valide, 49 os. Un FBX sort sans
  matériau extrait et rend tout en gris uni.
- **Ne jamais poser un élément Synty depuis son centre.** Murs, murets et clôtures font
  2,50 m de large avec le **pivot sur le bord gauche**. Les barrières du chenil ont
  débordé pendant deux passes pour cette raison.
- **Le pont coplay meurt en mode Play** et ne revient qu'après un arrêt manuel.
- **Le pont coplay tombe sur les appels longs**, et pas seulement en mode Play. Deux
  cas payés : la **seconde** `capture_ui_canvas` d'une session (la première passe, la
  suivante part en `DestroyImmediate` sur sa caméra jetable et ne rend jamais la main),
  et le **lancement de la suite EditMode**, qui laisse en prime son rapport bloqué sur
  « en cours ». Ensuite toutes les commandes coplay expirent à 60 s alors qu'Unity
  reste vivant et au repos — le processus répond, c'est le pont qui est mort.
  Committer avant chacun de ces deux appels.
- **Une modification de script n'est pas prise en compte par `execute_script`** tant
  qu'Unity n'a pas repris le focus. Forcer avec `AssetDatabase.Refresh(ForceUpdate)` +
  `CompilationPipeline.RequestScriptCompilation()`, sinon le constructeur de scène tourne
  sur l'ancienne version sans rien signaler — un composant ajouté peut manquer à
  l'appel alors que le code est juste.
- **`SM_Prop_Bowl_Food_01` n'est pas une gamelle**, c'est le tas de croquettes. Le
  récipient, c'est `Bowl_Blue` ou `Bowl_Green`.
- **`SM_Env_Grass_01` et `_02` ne sont pas des touffes** mais de grandes dalles d'herbe.
- **L'API du Test Runner** est dans `UnityEditor.TestTools.TestRunner.Api`, et l'instance
  doit être gardée en statique sinon le ramasse-miettes l'emporte avant le rapport.

## Les contrôles automatiques, et leur calibrage

`GauntletChecks` compte 107 contrôles. Deuxième passe : 104 échecs, contre 152 à la
première. Le rapport est actionnable, mais il reste à le calibrer avant de lui faire
confiance :

- **Il compte les neuf maillages de la coquille humaine comme des doublons.** Ils
  partagent le même squelette par conception, un seul est allumé. Il faut ignorer les
  renderers désactivés et les enfants d'un même parent.
- Même chose pour les feuilles et la cabane d'un arbre, qui sont deux parties du même
  prefab.
- Restent **21 murs traversés** et **21 objets enfoncés** qui sont, eux, probablement
  réels. C'est là qu'il faut chercher.

La règle : corriger un seul écart à la fois, relancer, comparer. Voir
[GAUNTLET.md](docs/GAUNTLET.md).

## Ce qui n'est pas vérifié

- La suite EditMode (environ 135 tests) **n'a pas tourné** depuis les travaux sur le
  chenil et le chien de départ. À lancer en premier.
- **Rien de ce qui a été fait le 2026-08-07 n'a été vu tourner.** Ni les flèches, ni le
  bandeau, ni la boutique, ni le départ, ni le lancer de balle, ni le bouton du bain.
  Tout est vérifié par script — composants présents dans la scène, références câblées,
  contrôleurs d'animation résolus vers de vrais clips, 135 tests au vert — mais aucune
  image n'a été observée. Le mode Play tue le pont coplay, et une seule capture d'UI
  passe par session.
- Une réserve précise sur le rapport de balle : la balle est accrochée au chien par un
  décalage fixe devant lui (0,24 en hauteur, 0,44 devant), et non à un os de la gueule.
  Le squelette Synty n'expose pas de point d'attache utilisable sans le mesurer os par
  os. À la distance où la caméra se tient ça devrait passer, mais c'est à regarder.
- Les taches du bain sont posées par `BakeMesh` avant la première évaluation de
  l'Animator, donc sur une autre pose que celle affichée. Un décalage est possible.
- Les panneaux ne bloquent pas le doigt : `UIKit` pose ses images en `raycastTarget =
  false`, donc un tapotement dans la boutique traverse et va aussi parler à la caméra.
  Déjà vrai pour l'accueil avant ces écrans, mais ça se remarquera bien plus sur un
  panneau modal.
- L'arrivée d'un client à l'accueil n'a **jamais été observée** en jeu.
- Le geste de brossage et le passage vers la scène du bain non plus.
