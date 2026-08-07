# La boucle de comparaison

Procédure répétable pour rapprocher Pension Royale de sa référence, Dog Hotel, sans
corriger au jugé.

Le problème qu'elle résout est concret : jusqu'ici chaque passe visuelle partait d'une
impression (« ça fait vide », « l'UI est horrible »), et la correction partait d'une
autre impression. Deux jugements subjectifs bout à bout ne convergent pas. Il faut des
cadrages fixes, des critères qu'on peut trancher par oui ou non, et une règle d'arrêt.

---

## Ce qui compose la boucle

| Pièce | Où | Rôle |
|---|---|---|
| Les cadrages | `Assets/_Project/Scripts/Editor/GauntletCapture.cs` | Sept vues toujours identiques |
| Les sorties | `Gauntlet/<horodatage>/` | Une passe par dossier, hors dépôt |
| La référence | [REFERENCE_DOGHOTEL.md](REFERENCE_DOGHOTEL.md) | Ce que fait le jeu de référence |
| La grille | plus bas | Les critères, tranchés par oui ou non |
| Le journal | plus bas | Ce qui a été corrigé, passe par passe |

---

## Un tour de boucle

1. **Prendre les vues.** Menu `Pension Royale > Gauntlet - prendre les vues`. Puis, en
   mode Play, `Gauntlet - capturer l'interface` : l'interface est en surimpression
   écran et n'apparaît pas sur un rendu hors exécution, alors que c'est là que la
   ressemblance se joue le plus.

2. **Noter la grille.** Chaque critère vaut **oui** ou **non**, jamais « à peu près ».
   Un critère qu'on n'arrive pas à trancher sur une capture est un critère mal écrit :
   le reformuler plutôt que de l'estimer.

3. **Prendre le pire écart, un seul.** Celui qui échoue et qui se voit le plus. Un seul,
   parce que corriger trois choses à la fois rend impossible de savoir laquelle a aidé.

4. **Corriger, puis reprendre au point 1.**

## Quand s'arrêter

- Deux passes de suite sans qu'aucun critère ne bascule de non à oui, **ou**
- tous les critères de priorité 1 au vert.

Sans règle d'arrêt une boucle de comparaison ne s'arrête jamais : il reste toujours un
écart avec la référence, et à un moment cet écart cesse d'avoir de la valeur pour Lou.

## Ce que la boucle ne juge pas

Elle ne regarde que ce qui se voit sur une image fixe. Elle ne dit rien du **geste**,
qui est pourtant le cœur du jeu : nourrir, brosser, laver. Ça se vérifie manette en
main, et les tests EditMode couvrent les règles. Ne pas confondre « ça ressemble » et
« ça se joue bien ».

Elle ne juge pas non plus la performance, ni le rendu sur un vrai téléphone. Le ticket
J1-21 s'en charge.

---

## La grille

> Les critères sont renseignés à partir de [REFERENCE_DOGHOTEL.md](REFERENCE_DOGHOTEL.md).
> Priorité 1 = ce qui saute aux yeux d'un joueur de Dog Hotel en trois secondes.
> Priorité 2 = ce qui compte mais ne se remarque qu'après.

### Vue 01, l'ensemble

| # | Critère | Prio | Passe |
|---|---|---|---|
| E1 | Aucune zone de fond uni de plus d'un huitième de l'image | 1 | |
| E2 | Chaque pièce visible contient au moins six objets distincts | 1 | |
| E3 | Le regard trouve un point d'intérêt dans chaque tiers de l'image | 2 | |
| E4 | Aucun objet ne traverse un mur ni ne flotte au-dessus du sol | 1 | |

### Vue 02, un box

| # | Critère | Prio | Passe |
|---|---|---|---|
| B1 | Le chien occupe au moins un huitième de la hauteur de l'image | 1 | |
| B2 | La gamelle et l'écuelle sont identifiables sans zoomer | 1 | |
| B3 | Le mobilier diffère visiblement d'un box à l'autre | 2 | |

### Vue 07, l'interface

| # | Critère | Prio | Passe |
|---|---|---|---|
| I1 | Les panneaux ont un contour clair épais et une ombre pleine | 1 | |
| I2 | Les jauges sont segmentées, pas lisses | 1 | |
| I3 | Une seule action principale par écran, et elle est la plus visible | 1 | |
| I4 | Le texte est gras et arrondi, jamais une police système fine | 1 | |
| I5 | Toute cible tactile fait au moins 44 points de côté | 1 | |
| I6 | Les outils de soin sont des objets reconnaissables, pas des mots | 2 | |

*(Les vues 03 à 06 reçoivent leurs critères à la première passe, une fois la référence
collectée.)*

---

## Journal des passes

### Passe 0, 2026-08-07 — mise en place

Premiers cadrages pris. La boucle a immédiatement montré son intérêt : le gros plan sur
un box révèle deux défauts que la vue d'ensemble masquait complètement.

- **Le mobilier du pack Town est à l'échelle d'une maison, pas d'un chien.**
  `SM_Prop_BedsideTable_01` et `SM_Prop_Cabinet_01` occupent un quart de la chambre et
  écrasent tout le reste. À reprendre : les mesurer et n'en garder que ce qui tient à
  côté d'un panier.
- **Le tapis se lit comme une feuille de papier.** `SM_Prop_BathroomRug_01` est un aplat
  beige sans relief ni motif, posé sur un sol beige. Il disparaît.
- **Les gamelles sont trop petites pour un gros plan.** Lisibles en vue d'ensemble parce
  qu'on sait où regarder, quasi invisibles autrement.

Le cadrage 02 a été corrigé au passage : il tombait sur une cloison et montrait deux
demi-chambres.

**Limite constatée :** les vues hors exécution ne contiennent aucun chien, puisque les
chiens n'apparaissent qu'au démarrage de la partie. Le critère B1 n'est donc pas
mesurable sur une capture d'éditeur ; il faut la vue 07, en mode Play.

| Passe | Date | Note | Écart corrigé |
|---|---|---|---|
| 0 | 2026-08-07 | mise en place | — |
