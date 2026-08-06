# Pension Royale — Game Design Document

Titre de travail. Clone de Dog Hotel, mobile en priorité, avec un volet élevage.
Unity 6 / URP / Android d'abord, iOS ensuite.

Source du concept : échange avec Lou (juillet 2026). Ses demandes brutes sont reprises
telles quelles en annexe, chacune tracée vers la mécanique qui la couvre.

**Diffusion : APK privé, offert à Lou. Pas de Play Store, pas de monétisation, pas de
publicité.** Ça a trois conséquences qui traversent tout le document : les licences non
commerciales redeviennent utilisables (voir [D-005](DECISIONS.md)), le jalon 4 se réduit
à un APK signé et installable, et la seule utilisatrice du jeu est aussi sa
co-conceptrice. On optimise pour qu'elle y joue, pas pour un public.

---

## 1. Pitch

Tu diriges une pension pour chiens. Des chiens arrivent, chacun avec son histoire et ses
lubies. Tu t'en occupes, ils repartent heureux, ils te paient. Avec l'argent tu agrandis
et tu décores la pension, ce qui attire des chiens plus rares et plus exigeants.

En parallèle tu montes ton propre chenil : tes chiens à toi, permanents, que tu fais
grandir, dresser et se reproduire pour compléter la collection des races.

**Fantasme joueur** : « ma pension est belle, mes chiens sont heureux, et j'ai toutes les
races. »

---

## 2. La décision structurante : deux catégories de chiens

C'est le point le plus important du document. Lou a demandé deux choses qui se
contredisent si on ne les sépare pas : « quand tu finis les trucs à faire ils partent »
et « faire des bébés de telle race ». Un chien qui part ne peut pas être élevé.

D'où deux catégories, avec des règles différentes :

| | **Pensionnaires** | **Résidents** |
|---|---|---|
| Origine | Arrivent seuls, en file d'attente | Adoptés, achetés, ou nés au chenil |
| Durée de vie | 1 à 3 séjours puis partent | Permanents |
| Rôle | Source de revenu et de variété | Collection, élevage, progression longue |
| Ce qu'ils apportent | Pièces, décos, réputation | Génétique, races du Dex, aide au travail |
| Nombre simultané | Limité par les chambres | Limité par le chenil |

Un pensionnaire particulièrement attaché à toi (affinité max) peut demander à rester :
il devient résident. C'est la passerelle entre les deux systèmes, et la meilleure
récompense émotionnelle du jeu.

### 2.1 Les résidents ne doivent jamais culpabiliser

Un résident **ne rapporte pas d'argent**, et on s'en occupe **autant qu'on veut**.
Précisé le 2026-08-06 parce que c'est le point où ce genre de jeu se casse le plus
souvent.

Le piège : si un résident a des jauges qui tombent et qu'on les traite comme celles d'un
pensionnaire, chaque chien adopté devient une corvée récurrente qui ne paie rien. On
finit par ne plus oser en garder, et la collection, qui devait être la récompense, devient
la punition. C'est ce qui tue la moitié des jeux d'élevage.

Trois garde-fous, à respecter à la lettre :

1. **Aucune sanction.** Un résident n'a ni durée, ni note de satisfaction, ni pénalité.
   Ses besoins descendent, et se posent bien plus haut que ceux d'un pensionnaire. Ne rien
   faire pendant une semaine ne doit produire aucun reproche, aucune icône rouge, aucune
   notification.
2. **Uniquement du bonus.** S'occuper d'un résident donne de l'**affinité**, et l'affinité
   est la monnaie de tout le volet long : elle conditionne l'accouplement (§4.6) et
   l'aide au travail. On gagne à s'en occuper, on ne perd rien à ne pas le faire.
3. **Une limite de place, pas un coût courant.** Le chenil a une capacité. Pas de frais
   d'entretien quotidien : une dépense récurrente transformerait chaque adoption en dette,
   ce qui revient à la culpabilité par un autre chemin.

### 2.2 L'aide au travail

C'est ce qui empêche le chenil d'être une vitrine. Un résident à forte affinité peut
donner un coup de main avec les pensionnaires : tenir compagnie à un chien qui déteste la
solitude, calmer un dominant dans la zone de jeu, servir de camarade de jeu.

L'effort mis dans ses propres chiens revient donc dans la boucle qui paie, sans que les
résidents rapportent une seule pièce directement. C'est plus élégant qu'un salaire, et ça
donne une raison de choisir *quel* chien on garde.

---

## 3. Boucles de jeu

### 3.1 Micro (2 à 10 secondes)

`Geste tactile → réaction immédiate du chien → jauge de besoin qui monte`

Un swipe de brosse, un lancer de balle, poser une gamelle. Chaque geste doit rendre
quelque chose tout de suite : le chien tourne la tête, remue la queue, un son, des
particules. Sans ce retour immédiat le jeu est mort, quelle que soit la profondeur du
reste.

Règle de feedback : aucune interaction ne se termine sans un retour visuel **et** sonore.
Intensité proportionnelle à l'enjeu (un coup de brosse = discret, un besoin rempli =
fanfare courte, un séjour parfait = célébration plein écran).

### 3.2 Cœur (2 à 5 minutes) — le séjour

```
Chien arrive  →  Fiche : nom, race, background, 3 à 5 besoins
      ↓
Tu l'installes dans une chambre (taille, calme, compatibilité)
      ↓
Tu remplis ses besoins (laver, nourrir, jouer, brosser, sortir, dresser)
      ↓
Jauge de satisfaction du séjour
      ↓
Il repart  →  Pièces + affinité + parfois une déco ou une photo d'album
```

Le background n'est pas de la déco narrative : il **détermine** les besoins. Un chien
décrit comme « craintif, vient d'un refuge » refuse la chambre bruyante et met deux
séjours à accepter le bain. Un chien « boule d'énergie, propriétaire absent la semaine »
sature son besoin de jeu trois fois plus vite. C'est ce lien texte → règle qui fait qu'on
lit les fiches au lieu de taper au hasard.

### 3.3 Méta (une session, 15 à 30 minutes) — la pension

`Pièces → déco et nouvelles chambres → capacité et prestige ↑ → chiens plus rares et
plus exigeants → revenus ↑`

Le prestige est la monnaie de progression réelle. Il monte avec les décos posées, les
séjours réussis, les chambres débloquées. Il débloque des paliers de clientèle :
au prestige 1 tu accueilles des bâtards adorables, au prestige 8 des chiens de concours
qui exigent un toilettage complet et un parcours d'agility.

### 3.4 Long terme (semaines) — le chenil et le Dex

`Deux résidents compatibles → portée → chiot → élevage → adulte → nouvelle race au Dex`

C'est la boucle collection. Elle ne rapporte presque pas d'argent, elle rapporte de la
complétion et des races impossibles à obtenir autrement.

---

## 4. Mécaniques

### 4.1 Besoins

Six types, chacun avec son geste :

| Besoin | Geste | Durée | Remarque |
|---|---|---|---|
| Propreté | Baignoire, savon au doigt, rinçage | 30 s | Certains chiens détestent l'eau |
| Faim | Choisir la bonne gamelle | instantané | Régimes et allergies par race |
| Jeu | Lancer la balle, tirer sur la corde | 20 s | Se remplit aussi en socialisation |
| Toilettage | Brossage au swipe, taille des griffes | 30 s | Poil long = plus long, plus rentable |
| Sortie | Envoyer en zone extérieure, temps réel | 2 à 10 min | Progression hors ligne |
| Social | Regrouper avec un chien compatible | passif | Voir 4.2 |

Les besoins se dégradent lentement, y compris hors ligne, mais **plafonnent** : revenir
après trois jours ne donne jamais une pension en ruine. Pas de punition pour absence,
c'est un jeu de bien-être.

### 4.2 Socialisation, la mécanique qui fait la différence

Demande de Lou : « les chiens doivent jouer ensemble ». Traduite en système et pas en
animation décorative.

Chaque chien a un **tempérament** (3 axes : énergie, sociabilité, dominance) et deux ou
trois **affinités/aversions** issues de son background (« a peur des grands chiens »,
« adore les chiots »).

Dans la zone de jeu commune, tu poses jusqu'à 4 chiens :
- paire compatible → les deux remplissent leur besoin social **et** leur besoin de jeu, sans intervention de ta part
- paire incompatible → chamaillerie, satisfaction du séjour qui baisse, il faut séparer
- chien isolé alors qu'il est sociable → besoin social qui stagne

Résultat : le vrai gameplay de gestion n'est pas « taper sur des jauges », c'est
**décider qui va avec qui, et dans quelle chambre**. C'est un puzzle de placement qui se
complexifie à mesure que la pension grandit. C'est ce qui empêche le jeu de devenir un
tap-fest.

### 4.3 Dressage et parcours

- **Dressage** : mini-jeu de séquence (assis, couché, pas bougé) sur quelques tours.
  Débloque des tours qui font gagner du temps sur les besoins et augmentent la valeur du
  chien. Persiste chez les résidents, remis à zéro chez les pensionnaires qui repartent.
- **Parcours d'agility** : mini-jeu de rythme et de timing sur un tracé d'obstacles.
  Source principale de tickets de concours et de récompenses cosmétiques rares.

### 4.4 Chambres

Une chambre a : une taille de chien acceptée (S/M/L), un niveau de calme, un nombre de
slots de déco, une capacité. Débloquées par prestige puis achetées en pièces.

Le placement compte : mettre un chien anxieux dans une chambre à côté de la zone de jeu
fait chuter sa satisfaction. Adjacence = contrainte de design, pas cosmétique.

### 4.5 Décoration

Boutique avec rotation. Chaque objet apporte du **confort** (bonus passif sur un besoin
dans la chambre) et du **prestige**. Certains sont purement cosmétiques et assumés comme
tels. Les décos rares ne s'achètent pas : elles tombent en récompense de séjour parfait
ou de concours.

Éditeur libre : placement, rotation, murs et sols. Pas de grille rigide visible.

### 4.5bis Le vestiaire

Le pack livre des accessoires attachables déjà montés sur le squelette commun, donc
habiller un chien ne coûte ni asset ni instanciation : c'est le même mécanisme que le
changement de race, on allume un maillage.

**Ce qui existe vraiment** (inventaire du 2026-08-06) :

| Famille | Déclinaison | Utilisable en pension |
|---|---|---|
| Collier | 10 races | oui |
| Gilet HighVis, Rescue | par race **et** par gabarit | oui, en manteaux |
| Gilet Police | idem | oui, en déguisement |
| Gilet Military, War, Saddle | idem | non, mauvais univers |
| Collerette de vétérinaire | 3 gabarits | oui, et c'est le meilleur |
| Lunettes, muselière | 3 gabarits | oui |
| Masque à gaz, casques, armures | 3 gabarits | non |

Soit environ **six familles réellement exploitables**, pas un vestiaire infini. La
majorité du reste est du militaire et du post-apo que Synty réutilise entre ses packs.
Autant le dire tout de suite plutôt que promettre une garde-robe qui n'existe pas.

**Deux schémas de résolution**, qui tombent bien sur des données qu'on a déjà : les
pièces de corps se déclinent par race (`meshObjectName`), les pièces de tête par gabarit
(`DogSize`).

#### À qui appartient un accessoire

**À la pension, pas au chien.** Un pensionnaire repart au bout de trois jours ; s'il
emportait son collier, on perdrait l'objet acheté. Le vestiaire est donc un stock de la
pension, prêté le temps d'un séjour et récupéré au départ.

Ça a un effet de jeu bienvenu : le vestiaire est limité, et décider quel chien porte quoi
devient un petit arbitrage de plus, dans la même famille que le placement en chambre.

#### Cosmétique, sauf deux exceptions

Tout est cosmétique par défaut. Donner un bonus chiffré à chaque accessoire
transformerait un plaisir d'habillage en tableur à optimiser, ce qui n'est pas le jeu
qu'on fait.

Deux exceptions, parce qu'elles racontent quelque chose plutôt que d'ajouter un chiffre :

- **La collerette** arrive avec le chien, pas depuis le vestiaire. Un pensionnaire en
  convalescence la porte, elle bloque le bain et ralentit le toilettage, et elle disparaît
  quand il va mieux. C'est un état, pas un vêtement.
- **La muselière** calme un chien dominant dans la zone de jeu, au prix d'une baisse de
  satisfaction. Un vrai arbitrage : la paix contre le bien-être.

#### Périmètre

Pas au jalon 1, et c'est délibéré : §9 dit qu'aucune feature de jalon 3 ne passe avant
que le jalon 1 soit jouable. Une seule chose entre tout de suite parce qu'elle coûte une
ligne et se voit immédiatement : **la collerette pilotée par un trait de background**,
sans vestiaire ni boutique ni interface. Le vestiaire complet arrive au jalon 2.

### 4.6 Élevage et génétique

Deux résidents adultes, sexes opposés, affinité suffisante, dans le chenil.
Portée de 1 à 5 chiots après un délai réel (12 à 24 h, réductible).

Modèle génétique volontairement simple et lisible :
- **Race** : même race × même race = la race. Races différentes = croisement, qui peut
  donner une race dérivée si le couple figure dans la table des croisements, sinon un
  bâtard unique (et les bâtards sont désirables, ils ont des combinaisons de robe
  impossibles autrement).
- **Robe** : deux gènes par parent, dominant/récessif. Assez pour que « je veux un
  chiot noir » devienne un objectif à plusieurs générations.
- **Tempérament** : moyenne des parents plus une variation aléatoire.

Un chiot passe par trois stades (chiot, jeune, adulte) avec un modèle 3D mis à l'échelle
et des proportions différentes. Le stade chiot a ses propres besoins, plus fréquents.

**Missions d'élevage** (demande explicite de Lou) : des clients passent commande, « je
cherche un husky à robe claire ». C'est ce qui donne un but à la génétique au lieu d'en
faire un bac à sable vide. Détail en §4.6bis.

### 4.6bis Comment marchent les missions d'élevage

Précisé le 2026-08-06. Quatre décisions, dont une qui porte tout le reste.

#### La commande est tirée de **ton** chenil, pas d'un catalogue

C'est la décision structurante. Le jeu regarde tes résidents et demande quelque chose
d'**atteignable en une à trois portées à partir d'eux**, parfois d'un cran au-delà de ce
que tu as déjà.

Sans cette règle, on obtient des quêtes impossibles : on te réclame une race que tu ne
possèdes pas, et il n'y a rien à faire qu'attendre. Avec elle, la mission devient un
guide : elle te montre le prochain croisement intéressant à tenter.

Trois niveaux, qui apprennent la génétique dans l'ordre :

| Niveau | Exemple | Ce que ça enseigne |
|---|---|---|
| Simple | « un shiba, peu importe la robe » | accoupler deux chiens de même race |
| Moyen | « un husky à robe claire » | dominant et récessif sur la robe |
| Difficile | « un croisement husky × berger » | la table des croisements |

La récompense suit le nombre de portées plausibles, pas le hasard du tirage.

#### Pas de compte à rebours

Une portée demande des heures réelles. Un chronomètre par-dessus produirait exactement
l'angoisse que §2.1 interdit. **Les missions n'expirent pas.** Elles restent au tableau,
trois à la fois, et on peut en écarter une pour faire de la place.

#### Livrer un chiot ne se paie jamais d'un regret

Deux garde-fous :

- **La fiche du Dex est acquise pour toujours.** Livrer le seul dalmatien qu'on ait
  jamais eu ne referme pas sa case. On ne perd jamais de progression.
- **Refuser est toujours possible**, y compris avec le bon chien sous la main. Une mission
  est une proposition, pas une dette.

#### Livrer, c'est faire de la place

Le chenil a une capacité (§2.1). Une fois plein, il faut bien que des chiens partent, et
c'est là que le système devient élégant : **on ne se débarrasse pas d'un chien, on le
confie à une famille qui voulait exactement celui-là.**

La mission est donc la soupape du chenil. Elle transforme le geste le plus désagréable
d'un jeu d'élevage, se séparer d'une bête, en le plus gratifiant. C'est aussi ce qui donne
une raison de faire des portées plutôt que de garder trois chiens et s'arrêter.

Optionnel si le temps le permet : le client repasse quelques jours plus tard donner des
nouvelles. Rien de mécanique, juste une phrase.

### 4.7 Dex des races

Une fiche par race : silhouette, origine, tempérament type, où l'obtenir. Se remplit en
accueillant ou en élevant. Objectif de complétion à long terme, et c'est la réponse
directe au « AVEC PLEIN DE RACES !!!!! ».

---

## 5. Économie

**Sources** : fin de séjour (base × satisfaction × multiplicateur de prestige), concours,
vente de chiots, bonus de séjour parfait, récompense quotidienne.

**Puits** : décos, nouvelles chambres, améliorations d'équipement (baignoire plus rapide,
gamelle automatique), nourriture premium, frais de saillie, accélération de portée.

Règle de tenue : les puits doivent absorber les sources, sinon l'argent perd son sens
en trois jours. Concrètement, le coût des chambres suit une courbe exponentielle douce
(×1,6 par palier) pendant que les revenus par séjour suivent une courbe linéaire par
palier de prestige.

**Deux monnaies maximum.** Pièces (abondantes, tout achat courant) et Tickets de concours
(rares, cosmétiques exclusifs et frais de saillie de races rares). Pas de troisième
monnaie, pas d'énergie, pas de timer bloquant. Ce n'est pas un free-to-play, on ne
construit pas de friction artificielle.

---

## 6. Session type

`Hook (un nouveau chien attend) → montée (installer, soigner, socialiser) → pic (un
départ réussi, un concours) → retombée (décorer, réorganiser) → accroche (une portée
arrive dans 4 h, un chien rare demain)`

Cible : 8 à 15 minutes, avec des points d'arrêt propres après chaque départ. Aucune
action ne doit être perdue si le joueur ferme l'app en plein milieu.

---

## 6bis. Direction artistique

Stylisé bas-poly, style POLYGON de Synty : facettes visibles, couleurs plates, pas de
texture détaillée, tout l'univers mappé sur des atlas de couleurs. Voir
[D-006](DECISIONS.md).

Ce choix n'est pas qu'esthétique, il porte trois décisions de production :

- **Le décor devient possible.** Une boutique de décoration a besoin de dizaines de
  meubles et d'objets. En puisant tout chez le même éditeur, la pension, les chambres, les
  chiens et les props partagent un style et une convention technique. C'était le trou le
  plus béant du projet.
- **La performance cesse d'être un sujet.** Modèles légers, atlas partagé, matériaux
  mutualisés, donc très peu de draw calls. Le budget de §7.2 devient large.
- **Les variantes de robe deviennent triviales**, un décalage d'UV sur l'atlas au lieu
  d'une texture 2048² à repeindre.

Contrepartie assumée : ce ne sont pas des chiens réalistes. **Validation de Lou requise
avant achat**, c'est elle qui joue.

### 6bis.1 L'expressivité passe par les oreilles et la queue

Le pack fournit des animations séparées d'oreilles (alerte, craintif, triste), de queue
(neutre, haute, basse, qui bat), de tête, d'yeux et de gueule, superposables en couches
additives sur n'importe quelle animation de corps.

C'est le canal principal du retour émotionnel de §3.1, et il faut le traiter comme un
système à part entière, pas comme du décor. L'humeur d'un chien doit être lisible d'un
coup d'œil, sans ouvrir sa fiche : oreilles basses et queue rentrée quand il vient
d'arriver, oreilles alertes et queue qui bat quand il est bien. C'est ce qui rendra Lou
attachée à ses pensionnaires.

---

## 7. Contraintes techniques

### 7.1 Le rig unique, condition de survie du projet

« Un maximum de races » est incompatible avec un set d'animations par race. La règle est
donc : **un seul squelette canin partagé par toutes les races**. Une race est décrite par
un mesh skinné sur ce rig, un jeu de blendshapes (museau, oreilles, longueur de patte,
corpulence), une texture, une palette de robes, des données de tempérament.

Conséquence : ajouter une race coûte quelques heures d'art, pas quelques jours
d'animation. Toute proposition d'asset qui casse cette règle est refusée, même si le
modèle est plus beau.

Trois gabarits de proportions au maximum (petit, moyen, grand), gérés par échelle et
blendshapes sur le même rig.

Le principe a été validé sur un cas réel le 2026-08-05 (rig Rigify partagé à 55 os chez
RetroStyle Games, voir [D-001](DECISIONS.md)), et il reste le critère de sélection. Le
pack retenu est désormais Synty POLYGON Dog, voir [D-006](DECISIONS.md) : son partage de
rig entre les 18 modèles est **à vérifier avant achat**, au même protocole.

### 7.3 Orientation et interface

**Paysage, verrouillé.** Décidé le 2026-08-06 après comparaison avec Dog Hotel. On regarde
*dans* une chambre en 3D, le portrait l'écraserait. C'est aussi ce qui a été retenu pour
l'identité visuelle.

Le vocabulaire d'interface est celui du jeu mobile casual assumé : turquoise verni,
contours blancs épais, or pour les jauges, boutons ronds aux coins, plateau d'outils en
bas. Le décor Synty reste mat et à facettes, et ce contraste est volontaire.

**Le plateau d'outils ne remplace pas la fiche du pensionnaire.** Les deux coexistent, et
la distinction est nette :

- le **plateau du bas** contient les *actions* disponibles dans la chambre (brosser,
  nourrir, laver, nettoyer) ;
- la **fiche** contient le *background* du chien et la *liste des tâches du séjour*, avec
  ce qui reste à faire et pourquoi.

Le plateau dit ce que je peux faire maintenant, la fiche dit ce que ce chien attend de moi.
Fusionner les deux ferait disparaître le background, et c'est précisément lui qui rend
chaque pensionnaire différent (§3.2). Une pastille sur l'icône de fiche signale quand une
tâche vient d'être remplie.

### 7.2 Budget mobile

- Cible : 60 fps sur un Android milieu de gamme de 2023, 30 fps plancher.
- 8 chiens visibles simultanément au maximum.
- Budget à réétalonner sur le pack Synty une fois acheté. Le style bas-poly à atlas
  partagé rend cette contrainte très large : c'est le nombre de matériaux distincts et de
  draw calls qu'il faudra surveiller, pas le nombre de triangles.
- Un atlas 1024×1024 par pack de races, textures compressées ASTC.
- URP Forward, pas d'ombres temps réel sur les chiens hors du chien sélectionné, ombres
  de contact en blob pour les autres.
- Chargement des races par Addressables : seuls les packs des races présentes sont en
  mémoire.

### 7.3 Données

Tout ce qui est contenu est data-driven en ScriptableObjects : races, décos, chambres,
besoins, tables de croisement, paliers de prestige. Objectif : Lou doit pouvoir ajouter
une race ou une déco depuis l'inspecteur Unity sans écrire une ligne de C#.

Sauvegarde JSON locale, versionnée, avec migration. Sauvegarde à chaque événement
significatif, pas seulement en quittant.

---

## 8. Périmètre par jalon

| Jalon | Contenu | Objectif |
|---|---|---|
| **J1 — Slice verticale** | 1 pension, 3 chambres, 4 races, 1 à 3 pensionnaires, 4 besoins, boutique de 8 décos, économie, sauvegarde | Prouver que la boucle cœur est amusante |
| **J2 — Vie sociale** | Tempéraments, zone de jeu, compatibilité, dressage, parcours, 12 races, prestige | Prouver que le placement crée du gameplay |
| **J3 — Élevage** | Chenil, résidents, génétique de robe, portées, stades de croissance, missions d'élevage, Dex | Boucle longue |
| **J4 — Finition** | Audio, VFX, onboarding, progression hors ligne, équilibrage, APK signé | Livraison à Lou |

Hors périmètre, assumé : multijoueur, visites d'amis, achats intégrés, personnalisation
d'avatar, chats, et **tout ce qui relève de la publication sur un store** (fiche, captures
marketing, politique de confidentialité, conformité RGPD, tranche d'âge). Si le projet
devait un jour sortir en public, il faudrait rouvrir D-004 et D-005 en entier.

---

## 9. Risques

| Risque | Impact | Parade |
|---|---|---|
| Le pack d'assets acheté n'a pas un rig commun | Bloquant, tout le budget art explose | Valider le rig **avant** l'achat, ticket J1-01 |
| Boucle cœur ennuyeuse une fois les jauges remplies | Le jeu ne tient pas | La socialisation arrive en J2, à tester tôt sur papier |
| Génétique trop obscure pour être lisible | Élevage ignoré | Deux gènes visibles maximum, prévisualisation du croisement |
| Trop de races, pas assez de profondeur | Collection creuse | Chaque race doit apporter un besoin ou un tempérament distinct, pas juste une texture |
| Scope qui gonfle | Projet jamais fini | Aucune feature de J3 avant que J1 soit jouable de bout en bout |

---

## Annexe A — Traçabilité des demandes de Lou

| Demande | Couverte par |
|---|---|
| « Les chiens doivent jouer ensemble » | 4.2 Socialisation, zone de jeu |
| « Missions d'élevage genre faire des bébés de telle race » | 4.6 Missions d'élevage |
| « Collecter de nouvelles décos pour l'hôtel » | 4.5 Décoration, récompenses de séjour |
| « Débloquer de nouvelles chambres pour les chiens » | 4.4 Chambres, prestige |
| « Faire des bébés, les laver, jouer avec » | 4.1 Besoins, 4.6 Élevage |
| « Leur faire faire du dressage et du parcours » | 4.3 Dressage et parcours |
| « Chaque chien qui arrive a un petit background et des trucs à faire » | 3.2 Séjour, background → besoins |
| « Quand tu finis les trucs à faire ils partent » | 2. Pensionnaires |
| « AVEC PLEIN DE RACES !!!!! » | 4.7 Dex, 7.1 rig unique |
