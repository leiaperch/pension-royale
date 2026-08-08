# Passation

État au 2026-08-08, 82 commits. À lire avant de reprendre.

## En un coup d'œil

Un **clone de Dog Hotel** avec un volet élevage, mobile d'abord, sur assets Synty.
Cinq scènes : `Pension` (le jeu), `Bain`, `Elevage`, `MainMenu`, `BancChiens` (banc d'essai).

**La boucle est jouable de bout en bout** : un client se présente, on accepte le chien, on
le nourrit, on le brosse, on le lave, on joue à la balle, on le sort au jardin, on conclut
le séjour, on encaisse, on décore, on agrandit, on accouple deux résidents.

### Les trois premières choses à faire

1. **Relancer la suite EditMode, fenêtre Unity au premier plan.** Elle ne progresse que
   quand l'éditeur a le focus — le rapport reste sinon sur « en cours » indéfiniment.
   Dernier chiffre confirmé : **140 réussis, 0 échec**, avant l'ajout de
   `AccessoryShopTests` (6) et `BreedingTests` (13). Ces 19 n'ont **jamais été exécutés**.
2. **Jouer une partie.** Presque tout ce qui suit est vérifié par mesure et par script,
   très peu à l'image.
3. **Les chiens traversent les objets** — le seul reproche de l'utilisatrice resté sans
   réponse. Voir « Ce qui reste ».

## Ce qui a été mesuré et ne doit pas se refaire à l'œil

Ces chiffres ont coûté cher à obtenir. Les redécider à l'intuition, c'est les reperdre.

| Sujet | Mesure | Où c'est écrit |
|---|---|---|
| Sol de la pension | 12 atlas échantillonnés sur la zone d'UV de la dalle, couleur **et** écart-type. `03_A` gagne : teinte 30°, saturation 7 %, contraste 1 | `PensionSceneBuilder.BuildFloorMaterial` |
| Peinture par pièce | `MaterialPropertyBlock` : 0 draw call de plus mais **8 changements d'état** ; instance de matériau : 0 setPass mais 12 matériaux à gérer | `RoomFurnishing` |
| Vitesse des clips | marche animée pour **1,31 m/s**, course pour **4,93** | `DogView.WalkClipSpeed/RunClipSpeed` |
| Pas de plafond | points de vue à 2,60 m, plongée 24,6°, haut du cadre à 2,1° **sous** l'horizontale : une dalle à 2,90 m est hors champ | `PensionSceneBuilder` |
| Échelle du chien | golden/husky = **2,05 m de long**, soit le double du réel. Assumé, voir `docs/DECISIONS.md` | `BreedDefinition.GetScale` |
| Prestige atteignable | **14 points achetables** pour 790 pièces, **8 emplacements** au départ. `chenil_02` en demande 10 : jouable, sans marge | `ContentSeeder` |
| Génétique | deux porteurs sortent la robe cachée **une fois sur quatre**, écart 0,0002 sur 20 000 tirages | `PuppyFactory`, `LitterOutlook` |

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
- **La suite EditMode ne progresse que si la fenêtre Unity a le focus.**
- Une sonde en coroutine qui reste sur « en cours » ne signale pas un échec : elle signale
  que le temps ne s'écoule pas. Vérifier `Time.frameCount` avant de conclure.

### Unity — des symptômes qui ne désignent jamais leur cause

- **Un `ScriptableObject` doit être déclaré dans un fichier qui porte son nom.** Sinon la
  liaison asset↔classe se perd à la réimportation : `m_Script: {fileID: 0}`, assets chargés
  en `null`, table qui paraît pleine et vue vide. Il a fallu lire le YAML pour le voir.
  À la réparation, **supprimer les assets avant de les régénérer** — le générateur les lit
  avant de les recréer, et un asset sans script se lit `null`.
- **`AnimatorCullingMode.CullUpdateTransforms` fige le chien.** La coque porte 118 maillages
  et n'en allume qu'un : l'animator se croit hors champ et cesse d'écrire les transforms.
  Mesuré : la queue parcourt 36° en 0,4 s en `AlwaysAnimate`, **0°** sinon.
- **Un clip de locomotion déplace sa racine.** Mouvement racine désactivé, la racine glisse
  en avant pendant le cycle puis revient d'un coup au bouclage : un à-coup par tour. Se
  règle à l'import (« Bake Into Pose » sur la position XZ), pas dans le code. Outil :
  `Pension Royale > Figer la racine des clips de marche`.
- **Une transition d'un état vers lui-même sur un clip qui boucle déjà** relance l'état à
  chaque tour avec un fondu : un hoquet par cycle. Ne jamais en poser.
- **Les pivots Synty sont sur un bord ou un coin, jamais au centre.** Un panneau tourné à
  90° pousse son épaisseur vers +X monde, ce qui rend l'espace utile **asymétrique**. Les
  plinthes ont en plus leur propre décalage, dessinées pour un autre kit.
- **`Physics.SyncTransforms()`** avant tout rayon lancé en mode édition après une
  reconstruction, sinon on mesure la scène d'avant.
- Les matériaux Synty utilisent leur propre shader : la texture est `_Albedo_Map`, la
  teinte `_BaseColor`. Ni `mainTexture` ni `_BaseMap` ne les trouvent.

### Ce projet — des règles qui ne se devinent pas

- **`UIKit` pose toutes ses images en `raycastTarget = false`.** Un panneau qui doit
  intercepter le doigt pose sa propre cible, et **sur le `ScrollRect` lui-même** s'il y a du
  défilement : en ancêtre, l'évènement de glissé ne descend jamais.
- **`SelectionChanged` ne dit pas d'où vient la sélection**, et `Select` sort en tête quand
  le chien est déjà celui de la pièce — donc taper le chien courant, le cas le plus
  fréquent, ne levait rien. D'où `DogTapped`, qui doit partir **après** `Select` : levé
  avant, la fiche s'ouvre puis `Select` la referme aussitôt.
- **La sélection automatique ne doit pas tourner tant qu'un écran est ouvert**, sinon elle
  change le chien courant sous les doigts et referme le panneau une seconde après.
- **Une position de décoration est locale à la pièce**, jamais monde : la scène est
  reconstruite à chaque démarrage.
- **L'état « au jardin » est dans la sauvegarde**, pas dans la scène, pour la même raison.
- Le constructeur tourne en boucle : **écraser ses assets, jamais `GenerateUniqueAssetPath`**,
  qui en sème un de plus à chaque passe.

## Ce qui reste, par ordre

1. **Les chiens traversent les objets, et ne jouent avec rien.** Le seul reproche resté
   sans réponse. Ce sont **deux chantiers distincts** : l'évitement (le déplacement est une
   ligne droite sans aucune notion d'obstacle) et le gameplay (viser un obstacle, sauter,
   contourner les poteaux, monter la rampe). Le jardin porte déjà un parcours d'agility
   complet qui n'est que du décor.
2. **Les mini-jeux du jardin.** Même sujet, versant règles : ni parcours, ni chronomètre,
   ni score.
3. **Les stades de croissance des chiots** (GDD §4.6) : chiot, jeune, adulte. Aujourd'hui
   un chiot naît adulte.
4. **Le barème du prestige**, à arbitrer : 14 points achetables pour un chenil agrandi qui
   en demande 10, sans marge. Et le trophée de concours (6 points) est **inatteignable**,
   sa source n'étant jamais tirée.
5. **Les robes n'ont pas de nom** : l'écran d'élevage affiche « Robe 1, 2, 3 ». Un champ sur
   `BreedDefinition` suffirait.
6. **Le tempérament vit sur la race, pas sur l'individu.** Deux chiens de même race ont donc
   exactement le même caractère, et l'héritage de portée ne peut rien transmettre.
   `PuppyFactory.Inherit` calcule déjà ce qu'il devrait être, prêt à brancher.
7. Tickets restants : J1-20 audio, J1-21 build Android.

## Ce qui n'a jamais été vu à l'image

À peu près tout ce qui a été fait le 7 et le 8 août est vérifié **par script** — composants
présents, références câblées, positions mesurées, probabilités comptées — et très peu à
l'écran. Le mode Play tue le pont, et une seule capture d'UI passe par session.

Restent laids et non traités : le tapis beige sur sol beige, la cabine de douche du bain
rendue en pavé gris opaque, et les murs d'un bleu franc jamais confronté à la référence.

## Les outils

| Commande | Effet |
|---|---|
| `Pension Royale > Tout reconstruire` | Refait les trois scènes et les déclare au build |
| `Pension Royale > Construire la coque de chien` | Refait `Dog.prefab` et son contrôleur unique |
| `Pension Royale > Figer la racine des clips de marche` | Enlève le déplacement racine des clips de locomotion |
| `Pension Royale > Lancer les tests` | Suite EditMode, rapport dans le cache temporaire |
| `Pension Royale > Gauntlet - contrôler la scène` | Contrôles automatiques, rapport dans `Gauntlet/` |

Sondes de diagnostic, dans `Scripts/Editor/` : `FadeProbe` (le fondu d'animation, hors
jeu), `RootMotionAudit` (déplacement racine des clips), `AnimAudit` (états et transitions),
`RayProbe` (ce que le doigt touche), `GardenFraming` (trous dans le cadre), `TickProbe`
(le temps s'écoule-t-il).

Le pilotage à distance passe par `execute_script` de coplay, sur un fichier contenant une
classe avec une méthode `public static Execute()`.

## Le contrôle automatique, et son calibrage

`GauntletChecks` sort beaucoup de faux positifs, connus et vérifiés un par un : les
« flottants » sont les vitres, rideaux, appliques et suspensions, qui sont censés être en
l'air ; les « doublons de position » sont des coïncidences de pivots sur la grille de
2,50 m. **Ce qui compte, ce sont les « mur traversé » et les « objet enfoncé ».**
