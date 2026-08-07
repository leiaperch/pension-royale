# Passation

État au 2026-08-07, 52 commits. À lire avant de reprendre.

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

Tout ce qui suit **compile, est câblé, et n'a jamais été vu tourner**. Suite EditMode à
135 réussis, 0 échec. C'est la seule chose qui manque : une session de jeu.

L'ordre qui couvre le plus de terrain en une fois :

1. Taper les deux flèches de navigation, passer les neuf pièces.
2. Ouvrir la boutique, acheter, regarder le bandeau de pièces bouger.
3. Verser des croquettes dans une gamelle, **caresser le chien pendant qu'il mange** —
   c'est exactement le geste qui figeait tout avant.
4. Lancer la balle d'un vrai geste, la relancer pendant qu'il court.
5. Envoyer un chien au bain et **en ressortir sans finir**, par le bouton « Revenir ».

## Ce qui a été réparé le 2026-08-07, et pourquoi ça se voyait mal

- **Le repas ne se terminait jamais.** `DogView` faisait un `StopAllCoroutines()`
  partagé : une caresse pendant le repas avalait le rappel, et c'est ce rappel qui vide
  la gamelle, compte le soin et relance la promenade. La gamelle restait pleine et
  refusait toute nouvelle croquette, le chien restait en pause pour toujours.
- **Aucun trait ne s'appliquait.** Mesuré en jeu : la table portait ses quinze traits et
  en exposait zéro, cache vide gardé toute la session de l'éditeur. Aucun chien n'avait
  de passé, et la console prenait un avertissement par chien et par image.
- **Le bain était un cul-de-sac.** Sans frottage à 100 %, aucune sortie. Et la
  progression forçait une tache fantôme quand aucune n'était posée, ce qui rendait la
  fin mathématiquement inatteignable — piège garanti.
- **La balle ne faisait rien.** Elle jouait une caresse et remplissait une jauge.
  Voir J1-11 ci-dessous.

## À faire, par ordre d'importance

1. **Le zoom arrache la caméra hors de la pièce.** `CameraRig` borne la hauteur entre 4
   et 14 m alors que les points de vue sont à 2,6 m : pincer sort du décor. C'est le
   dernier réglage resté calé sur la vue d'ensemble d'avant. Le plus rentable à reprendre.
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
