# Sons et musique

Tout est ici, et pas ailleurs, parce que `Resources` est le seul dossier qu'on peut lire
sans qu'un constructeur de scène ait à déclarer quoi que ce soit. C'est un écart assumé à
la règle du projet : il y a **six scènes**, et une seule oubliée donnerait une pièce
muette sans qu'aucune erreur ne le dise. Le son est exactement le genre de chose dont
l'absence ne se remarque pas en relisant du code.

Coût mesuré : 9,7 Mo chargés au lancement et jamais déchargés, dont 9,5 pour la musique.

## Les sons

Quatorze effets, tous **CC0**, pris chez Kenney le 8 août 2026 (*Interface Sounds*,
*UI Audio*, *Impact Sounds*, *RPG Audio*, *Music Jingles*). Utilisables commercialement
sans crédit ; le mettre quand même dans les remerciements coûte une ligne.

Ils se jouent par `GameAudio.Play(GameSound.X)`, jamais par leur nom de fichier.

| Son | Ce qui le déclenche |
|---|---|
| `ui_tape` | **tout** bouton du jeu, posé une seule fois dans `UIKit.PillButton` |
| `ui_ouvre` / `ui_ferme` | la fiche du chien qu'on déplie ou replie |
| `ui_tache_cochee` | une ligne du séjour **achevée**, pas incrémentée |
| `ui_refus` | une chambre qu'on ne peut pas encore ouvrir |
| `ui_selection` | libre, pas encore branché |
| `pieces` | fin de séjour et déblocage de chambre |
| `gamelle_pose` | la gamelle qu'on remplit |
| `brosse` | un coup de brosse, au plus un toutes les 0,3 s |
| `reception_herbe` | la retombée d'un saut d'agrès |
| `agility_parfait` / `_bien` / `_rate` | les trois jugements du parcours |
| `medaille` | le bilan de fin de parcours |

Deux règles valent d'être retenues, elles ont chacune une raison :

- **Le son de tape est posé dans la fabrique de boutons**, pas à chaque appel. Tous les
  boutons du jeu passent par elle, donc aucun ne peut être oublié. Et il part **avant**
  l'action : une action qui change de scène ne rend jamais la main, et le bouton du bain
  serait resté muet.
- **La tâche ne sonne qu'à l'achèvement.** « Le nourrir 10 fois » sonnerait dix fois pour
  une seule case cochée. `PensionGame.ReportCare` vaut vrai à la dernière fois et pas aux
  neuf précédentes : c'est exactement le signal qu'il fallait.

## La musique

Cinq morceaux, écrits par l'utilisatrice à partir des prompts du 8 août. Ils suivent la
scène tout seuls : `GameMusic` lit le nom de la scène active et fond d'un morceau à
l'autre en 1,5 s.

| Fichier | Où | Tempo |
|---|---|---|
| `menu` | MainMenu | valse jouet, 96 |
| `pension` | Pension | marimba clairsemé, 84 |
| `jardin` | le jardin, et le parcours en attendant mieux | guitare, 100 |
| `bain` | Bain | célesta, 72 |
| `nurserie` | Elevage | boîte à musique, 66 |

Le jardin est le seul cas où le morceau change **sans** changer de scène : c'est une pièce
de la pension. `RoomTour` le signale au changement de point de vue, en le reconnaissant à
son nom, faute d'identité de pièce sur les points de vue.

## Ce qui manque

- **Le morceau du parcours d'agility**, à **90 BPM** : ses portes de slalom sont espacées
  de 673 ms, soit 89 tapes par minute. À 90, la joueuse tape sur le temps. En attendant,
  c'est celui du jardin qui tourne.
- **Aucun son de chien** : ni aboiement, ni couinement, ni halètement. Kenney n'en fait
  pas, et c'est la famille qui manque le plus — une pension pour chiens muette sonne faux
  quoi qu'on mette ailleurs.
- **Aucun son d'eau** : toute la scène du bain est sans effet, seulement sa musique.
- **Aucune mastication** : le chien mange en silence.
- `brosse.ogg` est un froissement de tissu, pas du poil. Pis-aller assumé.
