# Décisions

## D-001 — Pack d'assets chiens (résout J1-01)

**Date** : 2026-08-05
**Testé** : `rsg_dogspack_germanshepherd.unitypackage` (19,8 Mo), soit le produit
« German Shepherd 3D Model » de **RetroStyle Games**, variante HDRP.

### Ce qui a été mesuré

Archive extraite et FBX parsés directement, pas de supposition.

| Point | Mesure |
|---|---|
| Squelette | **55 os**, rig Rigify de quadrupède (préfixe `DEF-`, `spine.001` à `spine.011`, `front_thigh`, `thigh`, `jaw`, `tongue`) |
| Squelette mesh vs squelette animations | **Strictement identique**, 55 os des deux côtés, aucun écart |
| Maillage | 1 255 sommets, 6 816 indices, soit **≈ 3 400 triangles** |
| Textures | 3 cartes PNG en 2048×2048 (albedo, normale, MaskMap HDRP) |
| Animations | 8 clips + 8 AnimatorControllers à état unique |
| LODGroup | **Absent** |
| Shader | **HDRP/Lit**, aucune variante URP ni Built-in dans le paquet |

### La preuve du rig partagé

Le squelette du berger allemand contient ces os :

```
DEF-AustralianShepherd_ear01.L / .R
DEF-Border-collie_ear01.L / .R
DEF-Border-collie_ear02.L / .R
```

Des os d'oreilles de **berger australien** et de **border collie** sont présents dans le
fichier du berger allemand, inutilisés ici (le berger allemand a les oreilles dressées et
rigides, il n'a pas besoin d'os d'oreille).

Conclusion : RetroStyle Games exporte toute sa gamme de chiens depuis **un seul rig
maître**, un squelette surensemble qui embarque les os spécifiques de chaque race. C'est
exactement la condition posée en §7.1 du GDD.

**Le risque numéro un du projet est levé.** Une animation écrite une fois marche sur
toutes les races de la gamme.

### Ce qui ne passe pas

**1. Les animations ne couvrent pas le jeu.** Les 8 clips livrés sont
`A_Breathing`, `A_Idle_Playing`, `A_Walk`, `A_Walk_Turn_Left/Right`, `A_Run`,
`A_Run_Lean_Left/Right`. C'est un jeu de locomotion, pensé pour un chien qui se déplace
dans une scène.

Il manque **tout** ce dont une pension a besoin : assis, couché, dormir, manger, boire,
se secouer, aboyer, se faire brosser, donner la patte, entrer dans le bain.
Le critère d'acceptation de J1-01 sur les animations est donc en échec.

Ce n'est pas rédhibitoire, et c'est même supportable précisément parce que le rig est
partagé : on écrit ces clips **une seule fois** dans Blender sur le rig Rigify, et ils
s'appliquent à toute la gamme. C'est du travail en plus, mais du travail qui ne se
répète pas par race. Nouveau ticket J1-01c.

**2. Le paquet est HDRP, le projet est URP.** Les matériaux sont à refaire. Attention,
ce n'est pas un simple changement de shader : la MaskMap HDRP empaquette
métallique/occlusion/détail/lissage dans R/G/B/A, là où URP attend le métallique en R et
le lissage en A d'une autre carte. Il faut repacker les canaux. Nouveau ticket J1-01b.

**3. Pas de LOD.** À 3 400 triangles c'est moins grave que prévu, un seul niveau
supplémentaire suffira probablement. À revoir au ticket J4-04.

**4. Un produit par race.** RetroStyle Games vend ses chiens à l'unité (« German Shepherd
3D Model », « Dog - Border Collie »). Le coût de la promesse « plein de races » est donc
linéaire. À chiffrer avant de s'engager.

### Verdict

**Gamme RetroStyle Games retenue sous réserve du point 4.** Le rig tient, la densité de
maillage est confortable pour du mobile, la qualité est réaliste et cohérente entre
races.

Alternative à évaluer avec exactement le même protocole avant d'acheter en volume :
**Dogs Big Pack**, annoncé à 14 races et 74 animations par race incluant manger, boire,
dormir et creuser. Si son rig est partagé lui aussi, il supprime le ticket J1-01c en
entier et coûte un seul achat. Ça vaut une heure de vérification.

### Impact sur le GDD

- §7.1 : la règle du rig unique est confirmée par un cas réel, rig Rigify à 55 os.
- §7.2 : le budget LOD0 passe de 12 000 à **4 000 triangles**, la mesure réelle étant à
  3 400. Le budget initial était trop généreux, on récupère de la marge pour afficher
  plus de chiens à l'écran.

---

## D-003 — Chiffrage des deux scénarios d'assets

**Date** : 2026-08-05
**Donnée d'entrée** : 23 € la race chez RetroStyle Games, prix relevé par l'utilisatrice
sur la page du produit.

### Scénario A — gamme RetroStyle Games, une race à la fois

| Palier | Races | Coût assets |
|---|---|---|
| J1, slice verticale | 4 | 92 € |
| J2, vie sociale | 12 | 276 € |
| Cible de sortie | 24 | 552 € |

À quoi s'ajoute le travail : J1-01b (conversion URP, une fois) et surtout **J1-01c**,
l'écriture des 8 clips de soin, estimée à 3 ou 4 jours. Le rig étant partagé, ce travail
ne se répète pas par race, mais il faut le faire avant de pouvoir laver ou nourrir un
chien.

Risque non vérifié : **on ne sait pas si RetroStyle Games publie seulement 5 races ou 30.**
Si le catalogue est court, la promesse « plein de races » meurt avec ce fournisseur.

### Scénario B — Dogs Big Pack (4toon Studio, asset 194698)

14 races livrées d'un bloc : berger, husky, akita, golden retriever, labrador, pitbull,
toy-terrier, jack russell, bull-terrier, doberman, corgi, carlin, border collie,
dalmatien. 74 animations par race, incluant manger, boire, dormir, creuser. 4 LOD fournis.
7 500 à 10 000 triangles, 50 à 52 os.

Prix constaté à 50 $ en promotion en 2023, plein tarif non confirmé. Même à 100 $, ça
fait **environ 6 € la race contre 23 €**.

Ce que ça supprime : le ticket **J1-01c disparaît entièrement**, les animations de soin
sont déjà là. Les LOD aussi.

Ce que ça coûte : les modèles sont 2 à 3 fois plus lourds, et la fourchette « 50 à 52 os »
indique que le squelette **varie d'une race à l'autre**. Ce n'est pas le rig surensemble
de RetroStyle Games. Sans conséquence pour ces 14 races, puisque chacune arrive avec ses
propres animations, mais ça veut dire qu'ajouter une quinzième race venue d'ailleurs ne
sera pas gratuit. Problème de jalon 3, pas de jalon 1.

### Décision

**Dogs Big Pack en base.** Moins cher par race, débloque J1 tout de suite, et surtout il
élimine la plus grosse inconnue restante du projet, les animations de soin. Le berger
allemand RetroStyle Games déjà téléchargé reste comme référence de qualité visuelle et
comme candidat pour des races rares haut de gamme plus tard.

**À vérifier avant d'acheter**, dans cet ordre :
1. Le pack fournit-il des matériaux URP, ou seulement Built-in ? Si Built-in seulement,
   le ticket J1-01b reste, appliqué à 14 races d'un coup.
2. La liste réelle des 74 animations contient-elle bien assis, couché, se secouer et se
   faire brosser, ou seulement le trio manger/boire/dormir ?
3. Le prix plein tarif du jour.

Si le point 2 est décevant, le scénario A redevient défendable malgré son coût, parce que
son rig partagé rend l'ajout d'animations rentable sur le long terme.

### Impact sur le GDD

§7.2, budget LOD0 **remonté de 4 000 à 8 000 triangles**. Je l'avais descendu à 4 000 sur
la mesure du berger allemand ; le pack retenu est plus lourd, mais il fournit ses 4 LOD,
donc les 8 chiens à l'écran restent tenables.

---

## D-004 — Évaluation de 9 modèles Sketchfab gratuits

**Date** : 2026-08-06
Neuf fichiers testés au même protocole que D-001 : parsing direct des GLB, glTF et FBX.

| Fichier | Auteur | Licence | Triangles | Os | Animations |
|---|---|---|---|---|---|
| doberman__stylized_animated | AnimalMesh 3D | CC-BY-4.0 | 3 203 | 48 | **14** |
| wolf_with_animations | 3DHaupt | **CC-BY-NC-SA-4.0** | 2 760 | 49 | 5 |
| german_shepherd_rig | Puppies4life | CC-BY-4.0 | 17 913 | 43 | 0 |
| gurichan | dgnl | CC-BY-4.0 | 35 052 | 0 | 0 |
| terrier | InaweofGod | CC-BY-4.0 | 177 728 | 0 | 0 |
| border_collie_mesh | Artessa | CC-BY-4.0 | 200 000 | 0 | 0 |
| carmina.glb | Garma_Z | **CC-BY-NC-SA-4.0** | 476 156 | 0 | 0 |
| Carmiña.usdz | Garma_Z | **CC-BY-NC-SA-4.0** | — | 0 | 0 |
| siberian-husky | **pas de license.txt** | **inconnue** | ~1 300 | 0 | 0 |

### Trois blocages

**1. Deux modèles sont interdits commercialement.** Le loup et Carmiña sont en
CC-BY-**NC**-SA : usage non commercial seulement. Le Play Store est un usage commercial,
même pour un jeu gratuit avec une seule publicité. Le SA aggrave le cas, il contaminerait
le reste des assets du jeu. Ces deux-là sortent, et Carmiña.usdz est de toute façon le
même modèle que carmina.glb, exporté au format AR d'Apple.

Le husky n'a **aucun fichier de licence** dans son archive. Sans provenance, il sort aussi.

**2. Aucun rig partagé, et aucun compatible avec un autre.** Seuls deux modèles sont
riggés, et leurs squelettes n'ont rien à voir :
- le dobermann est sur un rig Reallusion à 48 os (`RL_BoneRoot`, `Bip01_Pelvis`) ;
- le berger allemand est sur un Rigify à 43 os (`spine.001` à `spine.009`) ;
- le pack RetroStyle Games de D-001 est sur un Rigify à 55 os.

Trois familles incompatibles. La stratégie du §7.1 du GDD, une animation écrite une fois
qui marche sur toutes les races, s'effondre dès qu'on mélange des sources Sketchfab.

**3. Aucune animation de soin, nulle part.** Le dobermann est le mieux doté avec ses 14
clips, mais leur contenu est `Attack`, `Die`, `DieLoop`, `Hit`, `Barking`, `Sniff`,
`Restless`, `GetUp`, `Idle`, `Walk`, `Run`, `Tpose`. C'est un chien de garde hostile,
pas un pensionnaire. Le loup a un `05_site` (assis), et c'est tout ce qu'on trouve d'utile
sur les neuf fichiers.

### Sur les polycounts

De 2 760 à 476 156 triangles selon le fichier, soit un facteur 170. Le border collie et le
terrier, dont les noms promettaient le plus, sont des maillages statiques à 200 000 et
177 000 triangles, entre 20 et 50 fois le budget mobile de §7.2, et sans squelette. Les
rigger et les retopologiser coûterait plus cher que le pack payant entier.

### Décision

**Ces modèles ne remplacent pas l'achat d'un pack.** Assembler 24 races à partir de
sources Sketchfab hétérogènes veut dire, pour chaque race : retopologie, rigging,
skinning, animation, harmonisation d'échelle et de convention de texture. C'est des
semaines par race, contre 6 € par race chez 4toon.

**Un seul usage retenu** : le dobermann d'AnimalMesh 3D sert de **modèle bouchon** pour
développer les systèmes du jalon 1 sans attendre la décision d'achat. 3 200 triangles,
riggé, animé, CC-BY-4.0 donc commercialement propre à condition de créditer l'auteur.
Suffisant pour coder les besoins, les chambres et l'économie pendant que la question du
pack se règle.

Détail qui mérite d'être creusé : ses clips sont préfixés `HoundALL_`, ce qui suggère que
cet auteur publie plusieurs races sur un jeu d'animations commun. Si c'est le cas, sa
gamme mérite le même test que D-001.

**Obligation si on garde du CC-BY** : écran de crédits listant auteur, titre, licence et
lien source pour chaque modèle. Ce n'est pas optionnel, c'est la condition de la licence.
Ticket J4-06.

---

## D-005 — Diffusion privée, et ce que ça change vraiment

**Date** : 2026-08-06
Le jeu est un APK offert à Lou. Pas de store, pas de pub, pas de monétisation.

### Ce que ça débloque

Le volet licences de [D-004](#d-004--évaluation-de-9-modèles-sketchfab-gratuits) tombe en
grande partie. **NC veut dire non commercial**, et offrir un APK gratuit à sa sœur est un
usage non commercial. Le loup de 3DHaupt et Carmiña de Garma_Z redeviennent utilisables.

Le ShareAlike ne contamine pas le code du jeu : intégrer un modèle dans un jeu est une
agrégation, pas une œuvre dérivée du modèle. Il ne s'appliquerait qu'à une version
modifiée du modèle lui-même, si elle était redistribuée à part.

L'attribution reste due sur tous les CC-BY et CC-BY-NC-SA, y compris en privé. Un écran de
crédits coûte une heure, autant le faire.

Le seul qui reste écarté est le **husky**, sans aucun fichier de licence. Pas de
provenance, pas de raison de le garder alors qu'il n'apporte rien techniquement.

### Ce que ça ne change pas

Les deux autres blocages de D-004 sont techniques, et ils se moquent de savoir à qui on
distribue :

- **Trois rigs incompatibles** (48 os Reallusion, 43 os Rigify, 55 os Rigify) parmi les
  seuls modèles riggés. La stratégie du rig unique du GDD §7.1 ne survit pas au mélange
  de sources.
- **Aucune animation de soin** sur les neuf fichiers. Le loup apporte un `05_site`, et
  c'est tout. Il manque toujours laver, manger, boire, se secouer, se faire brosser.

### Arbitrage révisé

L'enjeu financier a beaucoup baissé, mais le vrai coût du projet n'a jamais été l'argent,
c'est le temps. Partir des modèles gratuits veut dire, par race : retopologie, rigging,
skinning, animation. Des semaines de Blender pour un jeu qui doit être fini et jouable.

**Dogs Big Pack reste la recommandation**, environ 90 € une fois, pour 14 races
entièrement animées et 4 LOD. C'est le seul achat du projet, et il remplace un mois de
travail. La gamme RetroStyle Games à 23 € la race n'a plus d'intérêt : elle coûte plus
cher **et** laisse les animations à écrire.

Si tu préfères ne rien dépenser du tout, la voie honnête est : **une seule race jouable**,
le dobermann d'AnimalMesh 3D, plus les animations de soin écrites à la main dans Blender
sur son rig Reallusion. Le jeu marche, la boucle est complète, mais la promesse « plein de
races » saute, et c'est celle que Lou a écrite en majuscules.

### Impact

- GDD §8 : le jalon 4 devient « APK signé et installable », plus de fiche store.
- Ticket J4-06 réécrit.
- Le ticket J1-01c (écrire les animations de soin) redevient bloquant **uniquement** dans
  le scénario gratuit à une race.

---

## D-006 — Synty POLYGON Dog Pack

**Date** : 2026-08-06 · **Prix** : 99,99 $, environ 92 €
**Page** : https://syntystore.com/products/polygon-dog

### Contenu

18 modèles : dalmatien, dobermann, berger allemand, golden retriever, lévrier, husky,
labrador, pointer, ridgeback, shiba, loup, renard, coyote, plus un chien robot, un chien
SF, un chien des enfers et deux dobermann/berger zombies.

Soit **10 vraies races**, 3 canidés sauvages et 5 fantaisies.

77 animations, dont **exactement celles qui manquaient partout ailleurs** :
`Eat`, `Drink`, `Shake`, `Dig`, `Beg`, `Sniff`, `Sleep`, `Sit`, `Bark`, `Howl`, `Yawn`,
`ToyShake`, `TailWag`, `Cower`.

Unity 2022.3+, **URP nativement supporté**.

### Ce que ça règle, dans l'ordre d'importance

**1. Les animations de soin sont là.** C'était le dernier gros risque du projet.
`Eat` et `Drink` pour la gamelle, `Shake` pour la sortie du bain, `ToyShake` et `Beg` pour
le jeu, `Sleep` et `Sit` pour la chambre. Le ticket **J1-01c disparaît**.

**2. Il y a une couche d'expression modulaire, et c'est le vrai trésor du pack.**
Au-delà des animations de corps, le pack livre des animations séparées d'**oreilles**
(alerte, craintif, triste), de **queue** (neutre, haute, basse, gauche, droite, qui bat),
de **tête** (haut, bas, gauche, droite), d'**yeux** (clignement) et de **gueule** (ouverte,
fermée, langue).

C'est un vocabulaire d'humeur superposable en couches additives sur n'importe quelle
animation de base. Un chien anxieux garde les oreilles craintives et la queue basse
pendant qu'il mange ; le même chien deux séjours plus tard mange avec les oreilles alertes
et la queue qui bat. **C'est le système de retour émotionnel du §3.1 du GDD, livré tout
fait.** Aucun autre pack évalué ne propose ça.

**3. URP natif.** Le ticket **J1-01b disparaît** aussi, plus de conversion HDRP ni de
repack de MaskMap.

**4. Et surtout : ça règle la moitié décoration du jeu, que rien d'autre ne réglait.**
Le jeu a besoin d'un hôtel, de chambres et d'une boutique avec des dizaines de meubles et
d'objets. Je n'avais aucune réponse à ça. Synty publie des dizaines de packs POLYGON
(intérieurs, boutiques, ville, nature) qui partagent tous **le même style et la même
approche d'atlas de texture**. L'univers entier du jeu peut venir d'une seule source
cohérente.

Avec des chiens réalistes, il aurait fallu trouver 100 props de mobilier ailleurs, dans un
autre style, et le résultat aurait été un patchwork.

**5. Les recolorations sont triviales.** Les modèles Synty sont mappés sur un atlas de
couleurs unique. Faire des variantes de robe, la stratégie retenue en D-002, revient à
décaler des UV ou à échanger un atlas. C'est bien plus simple que sur un modèle réaliste
texturé en 2048².

### Ce que ça coûte

**Le style change.** On passe de chiens réalistes à du POLYGON Synty, à facettes, plat,
stylisé. Ce n'est pas un compromis technique, c'est une direction artistique différente.
**C'est l'arbitrage de Lou, pas le mien** : c'est elle qui joue.

Mon avis : pour un jeu de pension mignon sur téléphone, le stylisé est probablement
meilleur. Il vieillit mieux, il tourne sur n'importe quel téléphone, il reste cohérent, et
un projet stylisé fini vaut mieux qu'un projet réaliste abandonné à mi-chemin.

**10 vraies races contre 14** pour Dogs Big Pack. Moins sur le papier, mais les variantes
de robe faciles et les autres packs animaux de Synty compensent.

**Le rig partagé n'est pas confirmé** par la page. Les 77 animations sont annoncées pour
le pack et non par modèle, ce qui le suggère fortement, mais ça se vérifie au même
protocole que D-001.

### Les 5 modèles fantaisie ne sont pas du déchet

Robot, SF, chien des enfers et zombies : à garder comme **pensionnaires ultra-rares
déblocables** en fin de progression. Un client mystérieux qui dépose quelque chose qui
n'est pas tout à fait un chien, c'est un pic de session parfait, et Lou adorera. Le loup,
le renard et le coyote servent la même idée à un palier plus bas.

### Décision

**Synty POLYGON Dog Pack retenu**, sous réserve que Lou valide le style stylisé.
Il bat Dogs Big Pack sur les animations, sur l'expressivité, sur l'intégration URP et sur
la cohérence avec le décor. Il perd sur le nombre de races et sur le réalisme.

Annule et remplace la recommandation de [D-003](#d-003--chiffrage-des-deux-scénarios-dassets).
Les tickets J1-01b et J1-01c sont supprimés.

**À vérifier avant l'achat** :
1. Montrer trois captures du pack à Lou et obtenir son avis sur le style. Bloquant.
2. Le rig est-il partagé entre les 18 modèles ? Même test que D-001.
3. Quel pack Synty fournit le mobilier et la déco de l'hôtel, et à quel prix. Ça peut
   doubler le budget assets, et ça reste le bon investissement.

---

## D-007 — Quels packs Synty acheter, et surtout comment

**Date** : 2026-08-06 · Style validé par Lou, on peut acheter.

### Le piège de l'abonnement SyntyPass

Synty pousse un abonnement **SyntyPass** à 40 $/mois (3 mois minimum) ou 30 $/mois à
l'année, qui donne accès à 150 packs. Pour un projet à 92 € le pack, c'est tentant.

**C'est un piège pour ce projet précis.** L'EULA de l'abonnement ne donne aucun droit
perpétuel :

> « Upon termination of this Agreement […] or expiry of the Subscription Period, you must
> cease using our Assets in any new Intellectual Property created following the date of
> termination or expiry. »

Après résiliation, on ne garde que le droit de corriger des bugs mineurs, à condition que
le projet ne soit pas « substantiellement développé ou amélioré » ensuite. Toute évolution
réelle exige un abonnement actif.

Or Pension Royale est un cadeau à Lou qu'on va faire vivre : ajouter des races, des décos,
des mécaniques, pendant des mois voire des années. Un abonnement résilié gèlerait le jeu.
La licence à l'achat unique, elle, est perpétuelle.

**Décision : achats à l'unité uniquement. Pas de SyntyPass.**

### Ce qu'il faut acheter maintenant

| Pack | Prix | Ce qu'il apporte |
|---|---|---|
| **POLYGON Dog Pack** | 99,99 $ | 18 modèles, 77 animations, la couche oreilles/queue |
| **POLYGON Town Pack** | 49,99 $ | La pension elle-même et son monde |

**Environ 150 $, soit 138 €.** C'est tout le budget du projet.

Le Town Pack est le bon choix d'environnement, et pour des raisons thématiques plus que
budgétaires : 125 bâtiments, **412 props**, 99 éléments d'environnement, **9 personnages
humains**, 8 véhicules, et un **kit de maison modulaire** avec ses escaliers et ses
rampes. Une pension pour chiens, c'est une maison de banlieue avec un jardin, pas une tour
de bureaux ni une boutique de centre commercial.

Les 9 personnages règlent au passage une question que le GDD n'avait pas posée : **les
maîtres qui déposent leur chien**. Voir un humain arriver avec son chien, le confier, puis
revenir le chercher, ça donne beaucoup plus de poids au séjour qu'une fiche qui apparaît
toute seule.

### Ce qu'il ne faut PAS acheter maintenant

La boutique de décoration demandera plus de props d'intérieur que le Town Pack n'en
fournit. C'est réel, mais **on ne sait pas encore combien**. Le jalon 1 n'a besoin que de
8 objets, et les 412 props du Town Pack les couvrent largement.

> **Mesuré après import, le 2026-08-06.** Le Town Pack contient **702 prefabs** : 143
> bâtiments, 340 props, 72 items, 97 éléments d'environnement, 33 génériques, 8 véhicules
> et 9 personnages (une famille complète plus un commerçant). Le mobilier d'intérieur est
> bien là : lits simples, doubles et superposés, tables de chevet, bibliothèques, tapis,
> lavabos, et **`SM_Prop_Bath_01/02`**, la baignoire du ticket J1-09.
> L'inquiétude ci-dessus était surdimensionnée. La question ne se reposera probablement
> pas avant le jalon 3.

Acheter un pack de mobilier aujourd'hui, c'est dimensionner sur une intuition. On rouvrira
la question **après le jalon 1**, quand la boutique existera et qu'on comptera ce qui
manque vraiment.

Candidats à évaluer à ce moment-là, et pas avant :
- **POLYGON Shops Pack**, 199,99 $, 967 props de commerce dont comptoirs, étagères,
  meubles et sièges. De loin le plus riche, mais cher et **actuellement en rupture**.
- **POLYGON City Pack**, qui contient un ensemble d'appartements modulaires.

À surveiller aussi : Synty fait des soldes régulières et passe par des Humble Bundles.
Si la déco n'est pas urgente, attendre une promo divise la facture.

### Note technique

Chaque pack Synty a son propre atlas de texture. Deux packs se mélangent visuellement sans
problème puisque le style est identique, mais ils ne partagent pas leur matériau. Ça fait
un matériau de plus par pack, ce qui reste négligeable. À surveiller seulement si on
finissait par empiler cinq ou six packs.

### À vérifier au premier import

Le partage de rig entre les 18 chiens n'est toujours pas confirmé. Protocole de D-001 :
charger deux races, leur jouer la même AnimationClip, comparer les squelettes. Si le rig
est partagé, ajouter une race est gratuit. Sinon, on reste à 10 races et on compense par
les variantes de robe.

---

## D-008 — Vérification du pack Dog après import : rig partagé confirmé

**Date** : 2026-08-06 · Pack importé dans le projet, FBX parsé directement.

**Le rig est partagé à 100 %, et mieux que prévu.** Il n'y a pas 18 modèles, il y a
**un seul fichier**, `Unity_SK_Animals_Dog_01.fbx`, qui contient les 18 maillages de race
skinnés sur **un unique squelette de 82 os**. Chaque race est un mesh du même fichier.

Conséquence : les 88 clips d'animation s'appliquent à toutes les races sans retargeting,
et le §7.1 du GDD n'est plus une contrainte à surveiller, c'est un fait acquis.
**J1-01 est clos.**

### Ce que l'import révèle en plus

**3 variantes de matériau par race** (`PolygonDog_Husky_01/02/03`, etc.), soit une
trentaine de robes déjà prêtes pour les 10 vraies races. La stratégie « variantes de
couleur » de D-002 est livrée avec le pack.

**88 clips**, rangés en Locomotion, Actions_Standing, Actions_Sitting, Sit, Sleep, Death,
Attack, Eyes, Transitions, Advanced. Les gestes de soin sont bien tous là en fichiers
réels : `Eat`, `Drink`, `Shake`, `ShakeToy`, `Beg`, `Dig`, `Sniff`, `TailWag`, `Yawn`,
`Bark`, `Howl`, `Cower`, et même `Peeing` et `Pooping`, qui feront rire Lou et qui peuvent
tout à fait devenir un besoin à gérer.

Un `Animation_Dog.controller` est déjà construit, et deux masques d'avatar
(`Dog_Snarl.mask`, `Dog_Tongue.mask`) confirment que le pack est pensé en couches
additives. C'est la base du ticket J1-01d.

**Des accessoires attachables** que je n'avais pas anticipés : colliers par race, muzzle,
et surtout **`SM_Chr_Attach_HeadCone`** en trois tailles, la collerette de vétérinaire.
Un pensionnaire qui arrive en convalescence avec sa collerette, c'est une histoire toute
faite. Il y a aussi 6 types de gilets déclinés par race (HighVis, Rescue, Police,
Military, Saddle, War), réutilisables en manteaux et accessoires cosmétiques.

**Shader** : `Generic_Basic.shadergraph`, un Shader Graph, donc compatible URP. Pas de
conversion à prévoir, à confirmer visuellement au premier rendu.

### Reste ouvert

Le pack **Town n'est pas importé**. Unity n'honore qu'un seul `-importPackage` par
lancement, et surtout **il n'y a plus assez d'espace disque** (3,4 Go libres sur C).
L'import du pack Dog en a consommé environ 3,8 Go entre les assets et les artefacts de
Library. Le pack Town est plus riche en assets distincts et en demandera au moins autant.

À faire avant de relancer : libérer de l'espace. Le cache `AppData\Local\Unity\cache`
pèse 2,6 Go et ne contient que des paquets UPM retéléchargeables.

---

## D-009 — Ce que la simulation d'économie révèle

**Date** : 2026-08-06 · Entrée du ticket J4-02.
Mesuré par `EconomySimulator`, 20 heures de jeu, joueuse attentive.

```
heure ; pièces ; prestige ; chiens servis ; gagné ; dépensé ; chambres ; décos
0     ; 35     ; 3        ; 0             ; 0     ; 165     ; 2        ; 3
4     ; 11     ; 6        ; 1             ; 131   ; 320     ; 2        ; 5
10    ; 126    ; 10       ; 4             ; 706   ; 780     ; 3        ; 7
18    ; 60     ; 14       ; 5             ; 900   ; 1040    ; 3        ; 8
20    ; 557    ; 14       ; 6             ; 1397  ; 1040    ; 3        ; 8
```

### Problème 1 : le catalogue est vidé en 18 heures

Les 8 décorations sont toutes achetées avant la fin de la première journée. Il ne reste
plus rien à viser, et le prestige plafonne du même coup.

Ce n'est pas grave en soi, c'est le catalogue du jalon 1 qui est court. Mais ça dit que
**les prix sont calibrés trop bas par rapport aux revenus**, et il ne faudra pas se
contenter d'ajouter des objets : la courbe de prix doit monter plus vite.

### Problème 2, plus sérieux : la durée du séjour est payée mais pas servie

Le paiement vaut `tarif de base × jours demandés × satisfaction`. Or un chien repart dès
que **ses tâches sont finies**, ce qui prend quelques heures, pas trois jours.

Conséquence : accepter un chien qui demande cinq jours rapporte cinq fois plus qu'un
chien qui en demande deux, **pour exactement le même travail**. La stratégie optimale
devient « refuser tous les séjours courts », ce qui est à la fois ennuyeux et contraire à
l'esprit du jeu.

Trois sorties possibles, à trancher au J4-02 :

1. **Payer au travail fourni** : le tarif suit le nombre de tâches, pas les jours. Simple,
   mais la durée demandée ne veut plus rien dire.
2. **Faire dépendre le nombre de tâches de la durée**, ce qui est déjà partiellement le
   cas pour les repas et les jeux. Le plus naturel : cinq jours = plus de repas, plus de
   sorties, donc plus de travail pour plus d'argent.
3. **Empêcher le départ anticipé** : le chien ne part qu'à la date prévue. Ça contredit
   la formulation de Lou, « quand tu finis les trucs à faire ils partent ».

Ma préférence va à la **2** : elle conserve la phrase de Lou, elle rend la durée lisible,
et elle ne demande qu'un réglage du générateur de tâches.

> **Tranché le 2026-08-06 : option 2, validée par Lou**, avec une précision d'elle qui
> compte : « comme dans Dog Hotel, elles peuvent être répétitives aussi en soi ». Les
> tâches ne sont pas une liste de courses à cocher une fois, on nourrit, on brosse et on
> sort encore et encore.
>
> Concrètement, **toutes** les tâches montent désormais avec la durée : deux repas et un
> jeu par jour, un bain et un brossage tous les deux jours, une sortie par jour. Avant,
> seuls les repas et le jeu suivaient, ce qui était précisément la faille.
>
> Deux tests gardent le correctif : le travail total croît proportionnellement à la durée,
> et le **travail par jour reste stable à moins de 40 % d'écart** entre un séjour de deux,
> trois et cinq jours. Aucune durée n'est donc abusivement rentable.

### Ce que la simulation a corrigé au passage

Deux vrais défauts trouvés en écrivant les tests, pas en jouant :

- **Deux meneurs sociables et de même énergie ressortaient « indifférents »** : les bonus
  de sociabilité et d'énergie annulaient exactement la pénalité de dominance. Il y a
  désormais une notion d'incompatibilité rédhibitoire qui ne se compense pas.
- **La simulation n'était pas reproductible** : elle tirait son aléa de l'identifiant du
  chien, qui est un GUID neuf à chaque exécution. Deux lancements identiques donnaient des
  résultats différents, ce qui aurait rendu tout l'équilibrage ininterprétable.

---

## D-002 — Techno et outillage

**Date** : 2026-08-05

Unity 6 + URP, Android d'abord. Tickets en markdown dans ce dossier, pas de GitHub
Project tant que la spec bouge. Assets chiens achetés puis dérivés en variantes de robe,
pas de modélisation maison par race.

---

## D-00X — L'échelle du monde reste stylisée, chien compris

**Date** : 2026-08-07

**Mesuré** : un golden ou un husky fait **2,05 m de long et 1,23 m de haut** à son échelle
de jeu, en cuisant le maillage à la pose réelle. Un vrai golden fait environ 1,10 m et
0,60 m au garrot. Nous sommes donc à peu près au double.

**Décision : on ne change rien.** C'est un parti pris assumé, pas un défaut.

Le raisonnement : les props Synty sont eux aussi surdimensionnés — la baignoire
`SM_Prop_Bath_01` fait 2,51 m contre 1,70 m pour une vraie. Le monde entier est gros et
cohérent avec lui-même. Réduire le chien seul le rendrait minuscule dans un décor géant,
et réduire l'ensemble supposerait une passe de mesure sur tous les props déjà posés, ce
qui décalerait la salle de bain et les chambres qu'on vient de construire.

La référence va dans le même sens : Dog Hotel montre le chien très près et très grand à
l'écran, occupant un bon tiers de l'image.

**Conséquence à ne pas oublier** : toute pièce et tout meuble doivent être pensés pour un
chien de deux mètres. Une baignoire de 2,51 m est donc à peine assez large — c'est
mesuré, le plus grand chien y tient à 10 cm près de chaque bord.

**Ne pas « corriger » `BreedDefinition.GetScale()`** (0,75 / 1,00 / 1,15) en croyant à un
bug. C'en est la trace.
