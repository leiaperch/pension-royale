# Dog Hotel, la référence

Ce que fait réellement le jeu qu'on prend pour modèle, par opposition à ce qu'on croyait
qu'il faisait. Sert de base à la [boucle de comparaison](GAUNTLET.md).

**Identification.** *Dog Hotel* est de **Tivola Games GmbH** (`com.tivola.doghotel`,
environ 10 millions de téléchargements), publié sur iOS sous Trophy Games Development.
Ni Tapps ni Foxie, contrairement à ce qu'on avait supposé. Titres successifs de la même
application : *DogHotel – My Boarding Kennel*, puis *Play with dogs*, puis *Play with
pets*. Une version *Premium* payante retire les publicités et débloque les races.

À ne pas confondre avec *Pet Shop Fever*, *Dog Hotel Tycoon* ou *Pet World*, qui sont
des jeux différents.

> **Sur la fiabilité de ce document.** Il n'existe aucun wiki ni guide chiffré pour ce
> jeu. Les chiffres de rythme (vitesses de décroissance, durées) ne sont **pas
> documentés publiquement**. Ce qui suit distingue systématiquement le vérifié du
> déduit, et les trous sont listés en fin de page plutôt que comblés à l'estime.

---

## 1. Ce qui nous concerne le plus

Trois constats qui remettent en cause des choix qu'on a déjà faits.

### Le jeu tourne par journées, pas en temps continu

**Vérifié.** Le joueur fait le tour de ses chiens, remplit leurs tâches, puis appuie sur
un bouton pour **clore la journée** et encaisser. Tout terminer avant de clore donne de
meilleures récompenses.

Notre modèle est différent : des besoins qui descendent en temps réel, y compris hors
ligne. Ce n'est pas forcément un défaut, c'est même plus doux pour une joueuse de dix
ans qui ne se connecte pas tous les jours. Mais **il faut le décider sciemment**, et pas
découvrir dans six mois qu'on a divergé sans le vouloir. À trancher en tant que décision
de conception, pas en tant que détail.

### L'élevage n'existe pas dans Dog Hotel

**Vérifié par l'absence.** Tous les chiens sont des chiens de passage, confiés puis
rendus. Aucune source ne mentionne de reproduction, de chiots, ni de chien permanent
appartenant au joueur.

Donc toute la partie élevage de Pension Royale, et le chenil, et Ravioli, sont de
**l'invention pure**. Il n'y a rien à cloner là-dessus, et la boucle de comparaison n'a
aucune autorité sur cette partie du jeu. C'est aussi ce que Lou a demandé en premier, ce
qui rend la chose plutôt rassurante : notre valeur ajoutée est exactement là où la
référence est muette.

### Le premier reproche des joueurs est le mur payant sur les races

**Vérifié**, massivement, dans les avis. Des enfants qui n'obtiennent jamais la deuxième
race parce que leurs parents refusent de payer. Plusieurs notes de 1 sur 5 ne portent
que là-dessus.

On n'a aucune monétisation et on livre un APK privé : on gagne ce point gratuitement.
Le corollaire compte quand même, à savoir que **le nombre de races accessibles est ce
qui fait ou défait le plaisir**. Lou l'avait dit avant tout le monde, en majuscules.

---

### La caméra est dans la pièce, pas au-dessus de la maison

**Vérifié sur les captures officielles**, téléchargées dans `refs/doghotel/`.

On ne survole pas un bâtiment ouvert comme une maison de poupée. On est **à l'intérieur
d'une pièce fermée**, caméra à hauteur d'homme en trois-quarts, tout près du chien, qui
occupe facilement un tiers de l'image. Les murs sont pleins et tapissés, le sol est
carrelé ou en parquet, et on aperçoit le jardin **à travers les fenêtres**.

C'est l'écart le plus lourd entre notre jeu et la référence, et il explique la remarque
« la vue du jeu n'est pas bonne, la maison doit être close ». Notre vue d'ensemble
survole quatre chambres à la fois, ce qui rend chaque chien minuscule et chaque geste
imprécis.

Le reste suit de là. La palette mesurée sur les captures est faite de bois chauds, de
crèmes et de kakis : **aucune couleur vive ne couvre plus de 3 % de l'image**. Nos aplats
beige et vert saturés sont hors sujet. L'interface, elle, confirme ce qu'on avait déduit
des captures de Léïa : barre du haut avec expérience, niveau, **compteur de journée** et
pièces, boutons turquoise à gros contour blanc, bandeau vertical de catégories à droite.

## 2. La boucle

**Vérifié.** Un propriétaire dépose son chien. Le chien arrive avec **son histoire et sa
mission propre** : le carlin de Mamie Édith doit maigrir, Lucky le labrador veut entrer
chez les pompiers, Lizzy la caniche doit apprendre ses premiers tours. Le joueur remplit
ses besoins et sa mission sur plusieurs journées, puis le rend, et c'est à ce moment
qu'il touche les pièces.

Minute par minute : consulter les fiches dans le hall pour savoir qui a besoin de quoi,
aller dans l'enclos concerné, remplir les gamelles, nettoyer, brosser, laver, sortir sur
la pelouse. **Il faut visiter chaque enclos, il n'existe aucun automate.** La presse
allemande le décrit comme chronophage.

Notre système d'histoires et de tâches par séjour est donc juste. Le hall qui sert de
tableau de bord, en revanche, n'existe pas chez nous.

## 3. Les chiens

**Vérifié.** **Onze races** : chihuahua, beagle, labrador, berger australien, carlin,
bouledogue anglais, berger allemand, cocker, dalmatien, husky, jack russell.
**Huit chiens simultanés** au maximum, chacun dans son enclos.

On en a quatre et on vise douze. Le pack Synty en contient dix-huit, donc la cible est
atteignable, et c'est le levier le plus rentable du projet.

## 4. Les gestes de soin

C'est le point le plus important et le moins documenté. Ce qui est réellement sourcé :

| Soin | Geste | État chez nous |
|---|---|---|
| Nourrir, abreuver | **Glisser-déposer** la nourriture dans la gamelle, dans l'enclos | Fait, et conforme |
| Laver | Écran de baignoire dédié, savon à faire partir en **frottant en va-et-vient**. Un succès demande un bain en moins de 45 s | Fait, et conforme |
| Brosser | Action dédiée, **geste non documenté** | Notre brossage par passes est une invention plausible |
| Caresser | Action distincte, **geste non documenté** | Fait, au toucher |
| Nettoyer l'enclos | Obligatoire chaque journée, **geste non documenté** | Absent |
| Dressage au clicker | **Tracer au doigt une forme affichée à l'écran**, le plus précisément possible. Débloque assis, couché, debout | Absent, ticket J2-05 |
| Parcours d'agility | Mini-jeu de réaction : le chien court, le jeu affiche l'action, on **glisse ou tape au bon moment** | Absent, ticket J2-06 |
| Frisbee, balle | Mini-jeu de précision sur la pelouse | Absent, ticket J1-11 |
| Jeu libre au jardin | On lâche **plusieurs chiens ensemble** avec des jouets, ce qui monte leur satisfaction | Absent, ticket J2-02 |

Le deuxième grief des joueurs porte précisément sur ces gestes : le glissement de
l'agility rate souvent, et le bain plante ou laisse le savon collé. **Un geste raté est
pire qu'un bouton**, ce qui vaut comme avertissement pour tout ce qu'on remplace par un
geste.

## 5. Besoins et jauges

**Vérifié**, mais maigre : une barre de progression des tâches par chien, et une jauge
d'énergie. Le chien perd de l'énergie à l'entraînement et la régénère lentement, et
cette régénération est explicitement un levier de monétisation. Chaque chien pondère ses
besoins différemment selon son histoire.

**Non documenté** : les noms des jauges, leur vitesse, et ce qui arrive quand une jauge
tombe à zéro. Aucune source ne mentionne la moindre sanction. Compte tenu du classement
tout public, il s'agit probablement d'une simple perte de récompense, mais **c'est une
déduction**.

Notre plancher de besoins et notre absence de sanction vont donc dans le même sens que
la référence, sans preuve formelle.

## 6. Progression et argent

**Vérifié.** Progression par niveaux, l'expérience venant des soins, des promenades et
des missions. L'agrandissement de l'enclos se débloque au niveau 5 et permet d'accueillir
plus de chiens. Pas de fin, pas de chapitres : une boucle ouverte.

Les **pièces** sont la seule monnaie citée. On en gagne par les missions, les récompenses
de fin de journée, en **ramassant des pièces disséminées dans l'hôtel**, et surtout à la
restitution du chien, avec la moitié en plus contre une publicité.

Le ramassage de pièces dans le décor n'existe pas chez nous, et c'est une raison de plus
de se promener dans les pièces.

## 7. Décoration

**Vérifié.** Objets et **sets thématiques** : rose, pirate, cirque. Paniers pirates,
douche magique, gamelles en forme de saucisse. Double obtention, par le soin réussi de
chiens **et** par achat réel.

Aucune source ne prête d'effet mécanique aux décorations. Nuance : la baignoire et la
douche décoratives réhabillent des équipements fonctionnels, mais rien n'indique
qu'elles améliorent quoi que ce soit. **Déduction : purement esthétique.**

Nos décorations, elles, agissent sur le confort. C'est un écart assumé et documenté en
[D-004](DECISIONS.md), pas un oubli.

## 8. Ce que les joueurs aiment

Par ordre d'importance dans les avis, sur une note globale de 4,44 sur 5 :

1. **La nostalgie**, massivement, sur une application qui a dix ans. « Je joue à ce jeu
   depuis toute petite. » C'est le premier moteur de rétention.
2. **Le chien qu'on n'a pas dans la vraie vie.**
3. **Le rituel quotidien.**

Et ce qu'ils reprochent, hors mur payant : le contenu jugé trop mince et répétitif, les
plantages avec perte de sauvegarde, les publicités après chaque activité, et l'absence
totale d'accessibilité.

La perte de sauvegarde nous concerne directement : notre écriture atomique avec fichier
temporaire et copie de secours n'est pas du zèle, c'est le troisième grief du jeu qu'on
copie.

---

## Ce qu'on ne sait pas, et qu'il ne faut pas inventer

1. Vitesse de décroissance et noms exacts des jauges.
2. Conséquence d'un besoin au plancher.
3. Durée d'une journée de jeu, et durée d'un séjour en journées.
4. Durée de chaque soin, sauf le repère du bain sous 45 secondes.
5. Gestes exacts du brossage, de la caresse et du nettoyage d'enclos.
6. Nombre de paliers d'enclos et coûts.
7. Existence d'une seconde monnaie. Aucune source ne mentionne de gemmes.

Le seul moyen fiable de combler ces trous serait d'installer le jeu et de mesurer.

## Sources

Fiches App Store et Google Play, flux d'avis App Store, [check-app.de](https://www.check-app.de/2016/02/17/zu-gast-im-doghotel/),
[Androidmag](https://androidmag.de/app-reviews/spiele/rollenspiele/doghotel-meine-hundepension/),
[Level Winner](https://www.levelwinner.com/doghotel-cheats-tips-and-tricks/).
