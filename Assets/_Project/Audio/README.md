# Sons de la pension

Quinze sons, tous **CC0**, donc utilisables dans un jeu commercial sans crédit ni
condition. Ils viennent des paquets audio de Kenney (kenney.nl), pris le 8 août 2026 :
*Interface Sounds*, *UI Audio*, *Impact Sounds*, *RPG Audio* et *Music Jingles*.

Le crédit n'est pas exigé par la licence. Le mettre quand même dans les remerciements du
jeu coûte une ligne et se fait.

## Ce qu'il y a

| Fichier | Où il sert | Fichier d'origine |
|---|---|---|
| `Interface/ui_tape.ogg` | toute tape de bouton | `click_001` |
| `Interface/ui_ouvre.ogg` | ouverture d'un écran, dépliage de la fiche | `open_004` |
| `Interface/ui_ferme.ogg` | fermeture | `close_001` |
| `Interface/ui_tache_cochee.ogg` | une tâche du séjour vient d'être remplie | `confirmation_001` |
| `Interface/ui_refus.ogg` | action impossible, pas assez de prestige | `error_002` |
| `Interface/ui_selection.ogg` | on choisit un chien | `select_002` |
| `Interface/pieces.ogg` | encaissement, achat | `handleCoins` |
| `Jeu/gamelle_pose.ogg` | la gamelle qu'on remplit | `metalPot1` |
| `Jeu/brosse.ogg` | un coup de brosse | `cloth2` |
| `Jeu/pas_herbe.ogg` | pas dans le jardin | `footstep_grass_000` |
| `Jeu/reception_herbe.ogg` | réception d'un saut d'agrès | `footstep_grass_003` |
| `Jeu/agility_parfait.ogg` | tape parfaite sur le parcours | `confirmation_003` |
| `Jeu/agility_bien.ogg` | tape correcte | `pluck_001` |
| `Jeu/agility_rate.ogg` | refus d'obstacle | `error_004` |
| `Jeu/medaille.ogg` | fin de parcours | jingle |

## Ce qui manque, et pourquoi

**Aucun son de chien.** Ni aboiement, ni couinement, ni halètement. Kenney n'en fait pas,
et c'est justement la famille la plus importante du jeu : une pension pour chiens muette
sonne faux quoi qu'on mette ailleurs.

**Aucun son d'eau.** Ni frottement mouillé, ni éclaboussure, ni ébrouement — donc toute la
scène du bain est sans son.

**Aucun son de mastication.** Le chien mange en silence.

Ces trois familles sont sur Freesound, en CC0, mais leur téléchargement demande un compte :
il faudra soit s'en créer un, soit passer par un générateur. La génération par coplay a été
essayée le 8 août et rend `401 Unauthorized`, sa clé d'API n'étant pas configurée.

`brosse.ogg` est un pis-aller : c'est un froissement de tissu, pas du poil. Il tiendra le
temps qu'on trouve mieux.

## Rien n'est encore joué

Ces fichiers sont **posés, pas branchés**. Aucun `AudioSource` n'existe dans le jeu, et le
ticket J1-20 demande la règle du GDD §3.3 : aucune interaction ne se termine sans un
retour visuel **et** sonore.
