# Passation

État au 2026-08-07, 44 commits. À lire avant de reprendre.

## L'objectif tel qu'il est maintenant posé

Un **clone de Dog Hotel**, plus le chenil et l'élevage, avec les assets Synty qu'on a.
Les écarts avec la référence se corrigent par la [boucle de comparaison](docs/GAUNTLET.md),
pas au jugé.

## Ce qui vient de changer, et qui change tout

**La caméra est dans la pièce.** Les 18 captures officielles téléchargées dans
`refs/doghotel/` ont tranché : Dog Hotel ne survole pas un bâtiment ouvert. On est à
l'intérieur d'une pièce fermée, caméra à hauteur d'homme en trois-quarts, et le chien
occupe un bon tiers de l'image.

`Menu/RoomTour.cs` promène la caméra sur dix points de vue : accueil, quatre chambres,
salle de bain, deux chenils, jardin. Toute la conception qui précède cette découverte
supposait une vue d'ensemble, donc **méfiance sur tout ce qui date d'avant**.

## À faire, par ordre d'importance

1. **Naviguer entre les pièces.** `RoomTour` sait changer de vue, mais **rien ne l'appelle
   encore**. Il faut des flèches, ou un glissé horizontal, ou une carte. Sans ça le jeu
   est bloqué sur l'accueil. C'est le point bloquant.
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
6. Tickets restants : J1-11 balle, J1-18 glisser-déposer de la décoration, J1-20 audio,
   J1-21 build Android, puis le jalon 2.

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
- L'arrivée d'un client à l'accueil n'a **jamais été observée** en jeu.
- Le geste de brossage et le passage vers la scène du bain non plus.
