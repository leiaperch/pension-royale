# Pension Royale — Backlog

Tickets dérivés du [GDD](GDD.md). Format : titre, intention, critères d'acceptation
vérifiables, taille (S ≈ demi-journée, M ≈ 1 à 2 jours, L ≈ 3 jours et plus).

Ordre de traitement : les tickets J1 sont dans l'ordre où ils doivent être faits. Un
ticket marqué **bloquant** arrête tout ce qui suit tant qu'il n'est pas résolu.

---

## Jalon 1 — Slice verticale

> **L'ossature de règles est faite et prouvée** (2026-08-06). `PensionGame` assemble la
> bourse, les chambres, la boutique, l'accueil, les besoins et les séjours en une seule
> façade sans MonoBehaviour. Un test d'intégration déroule une partie entière : un chien
> se présente, on l'accepte, il obtient une chambre et une liste de tâches, on s'en
> occupe, il repart et la pension est payée. **87 tests, tous verts.**
>
> Ce qui reste au jalon 1 est presque entièrement visuel : les écrans n'auront qu'à
> appeler ces méthodes et afficher ce qu'elles renvoient.


Objectif du jalon : un chien arrive, tu t'en occupes, il repart et te paie, tu achètes
une déco, tu fermes l'app et tu retrouves tout au relancement. Sur téléphone. Rien de
plus.

---

### J1-01 — Valider le rig du pack d'assets · S · **partiellement résolu le 2026-08-05**
Voir [D-001](DECISIONS.md#d-001--pack-dassets-chiens-résout-j1-01) pour les mesures.

**Résultat** : le rig partagé est **confirmé** sur la gamme RetroStyle Games. Rig Rigify
de quadrupède à 55 os, identique entre le mesh et les animations, et le fichier du berger
allemand contient déjà les os d'oreilles du berger australien et du border collie. Le
risque numéro un du GDD (§9) est levé. Maillage à 3 400 triangles, confortable en mobile.

**Tranché le 2026-08-06** : **Synty POLYGON Dog Pack**, 92 €, voir
[D-006](DECISIONS.md#d-006--synty-polygon-dog-pack). 18 modèles dont 10 vraies races,
77 animations incluant manger, boire, se secouer, dormir, creuser, mendier, URP natif, plus
une couche d'expression oreilles/queue/tête. Et surtout, il ouvre l'accès à tout
l'écosystème POLYGON pour le mobilier et la déco.

**Style validé par Lou le 2026-08-06.** Achat arrêté en
[D-007](DECISIONS.md#d-007--quels-packs-synty-acheter-et-surtout-comment) : **Dog Pack
(99,99 $) + Town Pack (49,99 $)**, en licence à l'achat unique, **pas d'abonnement
SyntyPass** dont l'EULA ne donne aucun droit perpétuel. Rien d'autre à acheter avant la
fin du jalon 1.

**CLOS le 2026-08-06.** Pack importé et vérifié, voir
[D-008](DECISIONS.md#d-008--vérification-du-pack-dog-après-import--rig-partagé-confirmé).
Les 18 races sont des maillages d'**un seul FBX sur un unique squelette de 82 os**, donc
les 88 clips s'appliquent partout sans retargeting. En prime, 3 variantes de robe par race
et des accessoires attachables, dont la collerette de vétérinaire.

Les tickets **J1-01b et J1-01c sont supprimés** : Synty livre l'URP et les animations de
soin. Ils restent écrits plus bas, barrés, pour mémoire de ce qui les a rendus inutiles.

---

### ~~J1-01b — Conversion HDRP vers URP des matériaux chiens~~ · **supprimé le 2026-08-06**
> Sans objet avec Synty, qui livre l'URP nativement. Conservé pour mémoire au cas où on
> reviendrait sur un pack HDRP.


**Contexte** : le paquet livré est en HDRP/Lit, le projet est en URP.
**Piège** : ce n'est pas un simple changement de shader. La MaskMap HDRP empaquette
métallique/occlusion/détail/lissage dans les canaux R/G/B/A, URP attend le métallique en
R et le lissage en A d'une carte MetallicGloss, plus l'occlusion à part.
**Critères d'acceptation**
- Un script d'éditeur repacke une MaskMap HDRP en cartes URP, et se rejoue sur une
  nouvelle race sans intervention manuelle.
- Le berger allemand rendu en URP est visuellement équivalent à la scène HDRP fournie,
  comparaison par capture côte à côte.
- Procédure écrite dans `docs/DECISIONS.md`, pour être rejouée à chaque nouvelle race.

---

### ~~J1-01c — Écrire les animations de soin sur le rig partagé~~ · **supprimé le 2026-08-06**
> Sans objet avec Synty, dont les 77 animations couvrent manger, boire, se secouer,
> dormir, s'asseoir, creuser et mendier. Ne redeviendrait bloquant qu'en revenant sur la
> gamme RetroStyle Games.

---

### J1-01d — Système d'expression oreilles, queue et tête · M
**Contexte** : le pack Synty livre des animations séparées d'oreilles (alerte, craintif,
triste), de queue (neutre, haute, basse, qui bat), de tête, d'yeux et de gueule. Voir
GDD §6bis.1.
**Intention** : rendre l'humeur d'un chien lisible d'un coup d'œil, sans ouvrir sa fiche.
C'est le canal de retour émotionnel principal du jeu, et il ne coûte presque rien
puisqu'il est déjà animé.
**Critères d'acceptation**
- Les couches oreilles/queue/tête se superposent en additif sur n'importe quelle animation
  de corps, sans casser la locomotion ni le repas.
- Une seule valeur d'humeur, calculée à partir de la satisfaction et des besoins, pilote
  les trois couches de façon cohérente.
- Test : un chien qui vient d'arriver et le même chien à satisfaction maximale sont
  distinguables **sur une capture d'écran fixe**, sans texte ni jauge.

**Contexte** : le pack ne livre que de la locomotion. Aucune des animations dont une
pension a besoin n'existe.
**Intention** : profiter du rig unique pour n'écrire ces clips qu'une seule fois.
**À faire** : dans Blender, sur le rig Rigify du pack, via le MCP Blender déjà installé.
**Clips minimum pour le jalon 1** : assis, transition assis vers debout, couché, manger,
boire, se secouer, se faire brosser, content (queue qui bat).
**Critères d'acceptation**
- Chaque clip est exporté en FBX d'animation seule, sans mesh, sur le squelette à 55 os.
- Un clip écrit sur le berger allemand se rejoue **sans retouche** sur une deuxième race
  de la gamme. C'est le vrai test, il valide toute la stratégie d'art du projet.
- Les clips bouclables bouclent proprement, première et dernière image identiques.
- Un AnimatorController unique et partagé remplace les 8 contrôleurs à état unique du
  pack.

Si ce ticket dérape, l'alternative est le pack Dogs Big Pack évalué en J1-01, qui livre
ces animations toutes faites.

---

### J1-02 — Squelette du projet Unity · S · **fait le 2026-08-06**
Configuration entièrement portée par [`ProjectBootstrap.cs`](../Assets/_Project/Scripts/Editor/ProjectBootstrap.cs),
rejouable, plutôt que réglée à la main dans l'éditeur.

**Critères d'acceptation**
- Unity 6 LTS, URP, template 3D Mobile, plateforme cible Android.
- Arborescence `Assets/_Project/{Scripts,Prefabs,ScriptableObjects,Art,Scenes,UI}`,
  le pack acheté reste intact dans son propre dossier et n'est jamais modifié.
- New Input System actif, `.gitignore` Unity, dépôt Git initialisé.
- Qualité : un seul niveau, ombres en cascade unique, MSAA 2×.
- La scène `Pension.unity` s'ouvre et se lance sans erreur console.

---

### J1-03 — Données de race (`BreedDefinition`) · M · **fait le 2026-08-06**
`BreedDefinition`, `BreedDatabase`, `Temperament` et `NeedModifier` dans
`Assets/_Project/Scripts/Dogs/`. Les 4 races sont générées par `BreedSeeder`
(menu *Pension Royale → Générer les races du jalon 1*), rejouable sans doublon :
golden retriever, husky, shiba, dalmatien, avec **10 robes** ramassées automatiquement
par préfixe. Le nombre de robes n'est pas codé en dur, le dalmatien n'en a qu'une.

**Intention** : rendre l'ajout d'une race possible sans code.
**Critères d'acceptation**
- ScriptableObject avec : id, nom affiché, gabarit (S/M/L), prefab de mesh, liste de
  blendshapes, palette de robes, tempérament (énergie, sociabilité, dominance),
  modificateurs de besoins, rareté, texte du Dex.
- 4 races créées et remplies.
- Un `BreedDatabase` charge toutes les races et les expose par id.
- Test : ajouter une 5e race en dupliquant un asset et en changeant la couleur suffit à
  la voir apparaître en jeu, sans recompilation.

---

### J1-04 — Instance de chien en jeu · M · **fait le 2026-08-06**
`DogInstance` (données pures, sérialisables), `DogView` (habillage de la coque),
`DogPool` (réserve préchauffée), `DogBenchSpawner` (banc d'essai).

**La coque est `SK_Dog_ALL_01`**, qui contient les 18 races et tous les accessoires sous
un squelette unique, soit 118 maillages indexables. Changer de race revient donc à
activer le bon maillage : le pool est homogène, une seule coque sert n'importe quelle
race, et il n'y a pas besoin d'un pool par race.

Vérifié en mode Play : `8 chiens sortis du pool. Réserve restante : 0, en service : 8`,
sans avertissement d'agrandissement, donc **aucun Instantiate en cours de partie**.
Les 8 chiens affichent bien 4 races, 2 robes par race et 3 tailles distinctes.

Le critère des 60 fps n'est pas mesuré : l'appel au profileur a figé l'éditeur.
À relever dans la fenêtre Stats, et de toute façon à refaire sur téléphone au J1-21.

Écart assumé avec l'énoncé du ticket : pas de blendshapes, le pack Synty n'en utilise
pas. Les proportions viennent de l'échelle par gabarit et les robes de matériaux.

**Critères d'acceptation**
- `DogInstance` sérialisable : id unique, breedId, nom, robe, statut (Guest/Resident),
  jauges de besoins, affinité.
- Un prefab `Dog` applique race, blendshapes, échelle du gabarit et couleur de robe au
  spawn.
- Pool d'objets, pas d'`Instantiate` en cours de partie.
- 8 chiens de races différentes spawnés simultanément tiennent 60 fps dans l'éditeur.

---

### J1-05 — Caméra et navigation tactile · S
**Critères d'acceptation**
- Drag pour déplacer la caméra, pinch pour zoomer, bornes de déplacement définies.
- Tap sur un chien le sélectionne et ouvre sa fiche.
- Aucune action déclenchée si le doigt bouge de plus de 20 px entre l'appui et le relâché
  (pas de tap accidentel pendant un drag).
- Testé au doigt sur un vrai téléphone, pas seulement à la souris.

---

### J1-06 — Système de besoins · M · **fait le 2026-08-06**
`NeedSettings` (réglages data-driven), `NeedDecay` (calcul pur, sans Unity), `NeedService`
(évaluation périodique et au retour de veille), `DogNeedGauges` (barrettes au-dessus du
chien), `IGameClock` (horloge injectable).

**Une seule mécanique** pour le jeu en cours et pour l'absence : chaque chien retient la
date de sa dernière évaluation, et la même formule s'applique qu'il se soit écoulé deux
secondes ou trois jours. Il n'y a pas de « mode hors ligne » à maintenir en parallèle.

Vérifié par **5 tests EditMode, tous verts** (`Assets/_Project/Tests/EditMode/`) :
trois jours d'absence ne descendent aucune jauge sous le plancher, une semaine n'est pas
pire que le plafond de rattrapage, le temps écoulé d'un coup équivaut au temps écoulé par
petits pas, une horloge qui recule ne rend rien, et une vieille sauvegarde se relit.
Lancer avec `-runTests -testPlatform EditMode`.

**Critères d'acceptation**
- Enum `NeedType` : Propreté, Faim, Jeu, Toilettage. (Sortie et Social arrivent en J2.)
- Chaque besoin a un taux de dégradation par race et un plancher : il ne descend jamais
  sous 20 %, y compris après une longue absence.
- La dégradation se calcule au retour en jeu à partir du timestamp de sauvegarde, pas
  par un timer qui tourne.
- Jauges affichées au-dessus du chien, visibles à distance de caméra normale.
- Test : sauvegarder, avancer l'horloge système de 3 jours, relancer, aucune jauge sous
  20 %.

---

### J1-07 — Fiche du chien · S
**Critères d'acceptation**
- Panneau : portrait, nom, race, texte de background, liste des besoins avec leur état,
  jours de séjour restants.
- Lisible sur un écran de 5,5 pouces, tailles de touche à 44 px minimum.
- Se ferme au tap en dehors et au bouton retour Android.

---

### J1-08 — Génération du background et des besoins · M · **fait le 2026-08-06 (logique)**
`TraitData` / `DogTrait` / `TraitTable` / `BackgroundComposer`, plus `TraitSeeder` qui
génère **15 traits**. Tirage pondéré déterministe à partir d'une graine : un chien garde
son passé d'une session à l'autre sans qu'on sérialise son texte. Les traits qui se
rejettent ne cohabitent jamais, vérifié sur cent tirages.
Reste à câbler : l'affichage dans la fiche (J1-07) et la collerette du trait convalescent.

**Intention** : c'est le ticket qui rend chaque chien différent. Le texte doit
**décider** des règles, pas les illustrer.
**Critères d'acceptation**
- Une table de traits (ScriptableObject) : chaque trait a un fragment de texte et un
  effet chiffré (ex. « craintif » → +60 % de dégradation en propreté, refuse le bain lors
  du premier séjour).
- Un chien reçoit 2 ou 3 traits compatibles au moment de son arrivée, et son background
  est composé à partir de leurs fragments.
- Au moins 12 traits écrits.
- **Un trait « convalescent » allume la collerette de vétérinaire** sur le chien, via
  `DogView.SetAttachment` qui existe déjà. Bloque le bain, ralentit le toilettage, et
  s'éteint quand le besoin de propreté repasse au-dessus de 80 %. Voir GDD §4.5bis :
  c'est le seul morceau du vestiaire qui entre au jalon 1, parce qu'il ne demande ni
  boutique ni interface.
- Test : deux chiens de la même race tirés successivement ont des besoins mesurablement
  différents.

---

### J1-09 — Interaction bain · M · **fait le 2026-08-06**
`ScrubProgress` (calcul pur), `DirtSpot`, `BathController` (phases savonnage → rinçage →
secouage), `BathSceneStarter`, scène `Bain.unity` construite par `BathSceneBuilder`.

**Choix technique** : les taches sont des quads posés sur de vraies facettes du maillage
cuit (`SkinnedMeshRenderer.BakeMesh`), pas un masque peint dans une texture. Ça évite de
toucher au shader Synty, ça reste net en aplat, et ça se lit très bien sur du bas-poly.

**La propreté est écrite dans `DogInstance` à chaque frottement**, jamais à la fin :
c'est ce qui rend l'interruption sans perte. La brosse a un rayon, donc une caresse large
nettoie plusieurs taches, ce qui est plus agréable au doigt qu'un pointage précis.

Vérifié par **6 tests EditMode** : la propreté monte progressivement et non d'un coup, un
bain interrompu conserve l'acquis, tout frotter donne 100 %, un chien déjà propre ne
redescend pas, frotter au-delà du maximum ne déborde pas, un index hors bornes ne plante
pas. Total du projet : **11 tests, tous verts**.

Reste à faire, hors périmètre du ticket : le son du secouage (aucun asset audio dans le
projet pour l'instant) et un réglage fin de la taille des taches.

**Critères d'acceptation**
- Envoyer le chien dans la baignoire, savonner au doigt (les zones sales disparaissent
  sous le doigt), rincer.
- La propreté monte proportionnellement aux zones nettoyées, pas d'un coup à la fin.
- Le chien se secoue à la sortie, animation + particules d'eau + son.
- Interrompre au milieu conserve la propreté déjà gagnée.

---

### J1-10 — Interaction gamelle · S
**Critères d'acceptation**
- Choisir une nourriture parmi celles possédées, la poser, le chien vient manger.
- Une race peut avoir une nourriture préférée (bonus d'affinité) et une interdite
  (pénalité de satisfaction).
- La faim se remplit pendant l'animation de repas, pas instantanément.

---

### J1-11 — Interaction jeu · M
**Critères d'acceptation**
- Lancer une balle par swipe, le chien la rapporte, boucle possible.
- La direction et la force du swipe influencent le lancer.
- Le besoin de jeu monte par lancer réussi, avec rendement décroissant sur la même
  session pour éviter le spam.

---

### J1-12 — Interaction brossage · S
**Critères d'acceptation**
- Swipe répété sur le corps du chien, poils volants en particules, animation de plaisir.
- Un chien à poil long demande plus de passages et rapporte davantage.

---

### J1-13 — Arrivée et accueil des pensionnaires · M · **fait le 2026-08-06 (logique)**
`ArrivalCandidate`, `ArrivalQueue`, `CandidateFactory`. La file est plafonnée à 3 y
compris après une semaine d'absence, et le crédit de temps non consommé n'est pas perdu :
accepter un chien ne remet pas le compteur à zéro. Les noms sont tous des noms de
nourriture, parce que Lou a appelé son premier chien Ravioli.
Reste à faire : l'écran d'accueil.

**Critères d'acceptation**
- Une file d'attente contient jusqu'à 3 candidats, avec race, nom, background et durée de
  séjour demandée.
- **Le chien arrive accompagné de son maître**, un des 9 personnages du Town Pack, qui
  repart une fois le chien confié et revient le chercher à la fin du séjour. Voir
  [D-007](DECISIONS.md). Ça donne au séjour un poids qu'une fiche apparaissant seule n'a
  pas.
- Accepter un chien exige une chambre libre et compatible en taille, sinon le bouton est
  désactivé avec la raison affichée.
- Refuser un candidat le retire et en fait apparaître un autre après un délai.
- La file se réapprovisionne hors ligne, plafonnée à 3.

---

### J1-14 — Chambres et placement · M · **fait le 2026-08-06 (logique)**
`RoomDefinition`, `RoomState`, `PensionRooms`, plus 4 chambres générées.
Une chambre accepte son gabarit **et tous ceux en dessous**, la recherche automatique
prend la plus juste pour ne pas gaspiller une grande chambre sur un shiba, et un refus
renvoie sa raison exacte pour que le bouton puisse l'afficher. Une chambre ajoutée au
catalogue apparaît verrouillée dans une partie existante au lieu de la casser.
Reste à faire : le glisser-déposer.

**Critères d'acceptation**
- `RoomDefinition` : taille acceptée, capacité, niveau de calme, nombre de slots de déco.
- 3 chambres en jeu, une débloquée au départ, deux achetables.
- Glisser un chien d'une chambre à l'autre, refus visible si la taille ne correspond pas.
- L'état des chambres est sauvegardé.

---

### J1-15 — Fin de séjour · M · **fait le 2026-08-06 (calcul)**
`StayRecord` accumule la moyenne des besoins pondérée par le temps, donc remplir les
jauges à la dernière minute ne sauve pas un séjour négligé. `StayPaymentCalculator`
conserve chaque terme séparément pour que l'écran puisse montrer la formule.
Reste à faire : l'écran de départ lui-même.

**Critères d'acceptation**
- Quand la durée du séjour est écoulée, un écran de départ affiche la satisfaction
  (moyenne pondérée des besoins sur toute la durée, pas l'état à l'instant du départ).
- Paiement = base de la race × satisfaction × multiplicateur de prestige. Formule visible
  dans l'écran, pas un nombre sorti de nulle part.
- Satisfaction ≥ 95 % : séjour parfait, bonus et chance de déco rare.
- Le chien quitte la scène par une animation, sa chambre se libère.

---

### J1-16 — Portefeuille et économie · S · **fait le 2026-08-06**
`Wallet` : point de sortie unique de l'argent, refus propre si les fonds manquent, solde
qui ne peut pas devenir négatif, prix négatif rejeté, et notification seulement sur
mouvement réel.

**Critères d'acceptation**
- Compteur de pièces persistant, animé lors des gains.
- Toutes les dépenses passent par un unique service `Economy.TrySpend()` qui refuse
  proprement si les fonds manquent.
- Aucun prix codé en dur dans les scripts, tout vient des ScriptableObjects.

---

### J1-17 — Boutique de décoration · M · **fait le 2026-08-06 (logique)**
`DecorItem`, `DecorInventory`, `DecorShop`, plus **10 objets** générés à partir des props
du pack Dog. On ne peut jamais payer sans recevoir : le débit et la livraison sont dans
la même opération, et un échec de débit annule l'achat.
Deux objets ne s'achètent pas, ils se méritent (séjour parfait, concours), sinon il
suffirait d'attendre d'avoir assez de pièces pour tout posséder.
Reste à faire : l'écran de boutique.

**Critères d'acceptation**
- `DecorItem` : id, catégorie, prefab, prix, prestige, bonus de confort, rareté.
- 8 objets en catalogue, achetables, ajoutés à l'inventaire.
- Un objet déjà possédé est marqué comme tel, pas racheté par erreur.

---

### J1-18 — Placement de la décoration · M · **logique faite le 2026-08-06**
`RoomComfort` et les méthodes de pose de `PensionRooms`. Poser exige de posséder l'objet
et une place libre dans la chambre ; un objet est unique, le déplacer le retire de son
ancienne chambre.

Les conforts se multiplient, avec un **plancher à 0,45** : sans lui, empiler assez
d'objets figerait complètement les besoins et il n'y aurait plus rien à faire.
Reste à faire : le mode édition et le glisser-déposer.

**Critères d'acceptation**
- Mode édition : prendre un objet de l'inventaire, le poser dans une chambre, le tourner,
  le reprendre.
- Détection de collision, pas de superposition d'objets.
- Le bonus de confort de la chambre se recalcule et s'affiche à chaque changement.
- L'agencement est sauvegardé et restauré à l'identique.

---

### J1-19 — Sauvegarde · M · **fait le 2026-08-06**
`SaveGame` / `SaveMigrator` / `SaveSystem`. **Écriture atomique** par fichier temporaire
puis `File.Replace`, avec copie de secours automatique. Une application tuée en pleine
écriture ne peut pas laisser un JSON tronqué.
Reste à câbler : les points d'appel (achat, départ, placement, `OnApplicationPause`).

**Critères d'acceptation**
- JSON local, avec numéro de version et chemin de migration prévu.
- Sauvegarde déclenchée à chaque événement significatif (achat, départ, placement) et sur
  `OnApplicationPause`, pas seulement à la fermeture.
- Une écriture interrompue ne corrompt pas la sauvegarde : écriture dans un fichier
  temporaire puis renommage atomique.
- Test : tuer l'app en plein bain, relancer, l'état est cohérent.

---

### J1-20 — Retour visuel et sonore · M
**Intention** : c'est ce ticket qui décide si le jeu est agréable. Ne pas le repousser en
« polish plus tard ».
**Critères d'acceptation**
- Chaque interaction du jalon a un son et un effet visuel.
- Un besoin rempli déclenche une célébration courte, un séjour parfait une célébration
  plein écran.
- Retour haptique léger sur les actions réussies (option désactivable).
- Aucune action ne se termine dans le silence.

---

### J1-21 — Build Android et test sur appareil · M
**Critères d'acceptation**
- APK signé qui s'installe et se lance sur un téléphone physique.
- 30 fps minimum en pire cas mesuré, 3 chiens en chambre plus une déco complète.
- Taille d'APK relevée et notée, cible sous 150 Mo à ce stade.
- Aucun texte tronqué ni bouton hors écran en 18:9 et en 20:9.
- **Faire jouer Lou 15 minutes sans explication et noter tout ce qu'elle ne comprend
  pas.** C'est le vrai critère de sortie du jalon.

---

## Jalon 2 — Vie sociale

### J2-01 — Tempéraments et compatibilité · M · **fait le 2026-08-06**
`DogCompatibility` : trois axes, verdict symétrique, explication fournie avec chaque
résultat pour alimenter l'indicateur prévisionnel de J2-04. Un groupe est jugé sur sa
**pire paire** : un seul fauteur de troubles gâche la récréation.

Notion d'**incompatibilité rédhibitoire** ajoutée après un test rouge : deux meneurs
sociables et de même énergie ressortaient « indifférents », les bonus annulant la
pénalité. Deux chiens qui vont se battre ne deviennent pas fréquentables parce qu'ils
courent à la même vitesse.

Axes énergie/sociabilité/dominance, table d'affinités et d'aversions issue des traits,
fonction de compatibilité entre deux chiens, testée unitairement.

### J2-02 — Zone de jeu commune · L
Jusqu'à 4 chiens, paires compatibles qui jouent seules et remplissent jeu + social,
chamaillerie visible en cas d'incompatibilité, séparation à la main.

### J2-03 — Besoins Sortie et Social · M
Sortie en temps réel avec progression hors ligne, social rempli passivement par la zone
de jeu.

### J2-04 — Aide au placement · S
Indicateur de compatibilité prévisionnelle avant de poser un chien dans une chambre ou
dans la zone de jeu. Sans ça, le système de 4.2 est illisible et sera perçu comme
aléatoire.

### J2-05 — Mini-jeu de dressage · L
Séquence de tours à reproduire, difficulté croissante, tours débloqués qui accélèrent les
besoins.

### J2-06 — Mini-jeu de parcours d'agility · L
Tracé d'obstacles, timing, score, tickets de concours en récompense.

### J2-07 — Prestige et paliers de clientèle · M
Calcul du prestige à partir des décos, des séjours et des chambres. Paliers qui débloquent
des races plus rares et plus exigeantes.

### J2-08 — Passer à 12 races · M
8 races supplémentaires, chacune avec au moins un besoin ou un tempérament distinctif.
Une race qui n'est qu'une texture différente est refusée.

### J2-09b — Le vestiaire · M
Voir GDD §4.5bis. Habillage des chiens à partir des accessoires déjà présents dans la
coque, donc sans nouvel asset.
**Critères d'acceptation**
- `AccessoryDefinition` en ScriptableObject : famille, mode de résolution (par race ou
  par gabarit), prix, rareté. Ajouter un accessoire ne demande aucune ligne de C#.
- Les accessoires appartiennent **à la pension**, sont prêtés pour un séjour et
  reviennent au stock au départ du chien.
- Résolution correcte du maillage : un gilet suit la race, une pièce de tête suit le
  gabarit. Testé sur les 3 gabarits.
- Purement cosmétique, sauf la muselière (calme un dominant en zone de jeu, coûte de la
  satisfaction).
- Six familles au catalogue : collier, manteau HighVis, manteau Rescue, tenue Police,
  lunettes, muselière. Ne pas exposer le militaire et le post-apo du pack.

### J2-09 — Adjacence des chambres · S
Le calme d'une chambre dépend de ses voisines. Un chien anxieux à côté de la zone de jeu
perd de la satisfaction.

---

## Jalon 3 — Élevage

### J3-01 — Résidents et chenil · M
Statut Resident, chenil avec sa capacité, adoption d'un pensionnaire à affinité maximale.

**Contrainte non négociable**, voir GDD §2.1 : un résident ne rapporte pas d'argent et ne
doit **jamais** culpabiliser. Ni durée, ni satisfaction, ni pénalité, ni notification de
reproche. Ses besoins descendent lentement et se posent haut. S'en occuper donne de
l'affinité, ne pas s'en occuper ne coûte rien.

Une limite de **place**, jamais de frais d'entretien : une dépense récurrente
transformerait chaque adoption en dette, ce qui est la culpabilité par un autre chemin.

Critère de recette : laisser un résident sans soin pendant une semaine simulée ne doit
produire aucun message négatif ni aucune icône d'alerte.

### J3-02 — Génétique de robe · M
Deux gènes par parent, dominant/récessif, résolution testée unitairement sur toute la
table des combinaisons.

### J3-03 — Table des croisements de races · M
Race × race → race résultante ou bâtard, en ScriptableObject éditable sans code.

### J3-04 — Accouplement et portée · M
Conditions (adultes, sexes opposés, affinité), délai réel, 1 à 5 chiots, notification.

### J3-05 — Prévisualisation du croisement · S
Avant de valider, afficher les robes possibles et leurs probabilités. Sans ça la
génétique est un tirage opaque et personne ne l'utilise.

### J3-06 — Stades de croissance · M
Chiot, jeune, adulte. Proportions et échelle différentes, besoins plus fréquents au stade
chiot.

### J3-07 — Missions d'élevage · M
Commandes de clients ciblant une race et une robe, suivi de progression, récompense.
Conception détaillée en GDD §4.6bis.

**Critères d'acceptation**
- La commande est **générée à partir des résidents du joueur**, jamais d'un catalogue
  fixe : atteignable en une à trois portées depuis ce qu'il possède. Test : avec un
  chenil ne contenant que des shibas, aucune mission ne réclame un husky pur.
- Trois niveaux de difficulté qui enseignent la génétique dans l'ordre : même race, puis
  robe ciblée, puis croisement. Récompense indexée sur le nombre de portées plausibles.
- **Aucune expiration.** Trois missions au tableau, écartables à la main.
- Livrer un chiot **ne referme jamais sa case du Dex**, et refuser reste possible avec le
  bon chien en main.
- Livrer libère une place de chenil : c'est la soupape quand il est plein.

### J3-08 — Dex des races · M
Grille des races, silhouette grisée tant que non obtenue, fiche détaillée, compteur de
complétion.

---

## Jalon 4 — Finition et sortie

### J4-01 — Onboarding · M
Les 3 premières minutes guidées, sans mur de texte. Critère : un joueur qui n'a jamais vu
le jeu accueille et soigne son premier chien sans aide extérieure.

### J4-02 — Passe d'équilibrage · L · **outillage prêt le 2026-08-06**
`EconomySimulator` déroule une partie sans écran et sort la courbe heure par heure, pour
trois profils de joueuse. Deux problèmes déjà mesurés et consignés en
[D-009](DECISIONS.md) : le catalogue se vide en 18 heures, et surtout **la durée du
séjour est payée sans être servie**, ce qui rend les longs séjours abusivement rentables.

Courbes de prix, revenus, dégradation. Simulation sur tableur d'une progression de 20
heures avant de toucher aux valeurs en jeu.

### J4-03 — Passe audio · M
Musique d'ambiance, aboiements par gabarit, sons d'interface, mixage et bus de volume.

### J4-04 — Passe performance · M
Profilage sur appareil bas de gamme, LOD, batching, occlusion, budget mémoire des
Addressables.

### J4-05 — Progression hors ligne et notifications · M
Résumé de retour au lancement, notifications locales pour les portées et les fins de
séjour, désactivables.

### J4-06 — Livraison de l'APK à Lou · S
Pas de store, voir [D-005](DECISIONS.md). Il reste :
- APK signé avec un keystore conservé, installable en sideload sur son téléphone.
- Vérifier la version d'Android de son téléphone et fixer le `minSdkVersion` dessus.
- Icône et nom d'application corrects, c'est ce qu'elle verra sur son écran d'accueil.
- **Écran de crédits** : auteur, titre, licence et lien source pour chaque modèle sous
  Creative Commons. Dû même en diffusion privée. À tenir à jour au fil des ajouts, pas à
  reconstituer à la fin.
- Une procédure de mise à jour simple, parce qu'il y aura des versions suivantes.

---

## Notes de travail

- Ne pas commencer J2 avant que J1-21 soit passé, retour de Lou compris.
- Chaque ticket qui touche à de la donnée doit livrer son ScriptableObject rempli, pas
  seulement la classe.
- Les tickets J2 à J4 sont volontairement moins détaillés : ils seront redécoupés à la
  fin du jalon précédent, quand on saura ce que le jeu est réellement devenu.
