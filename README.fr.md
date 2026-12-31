<p align="center"><img src="docs/images/banner.jpg" alt="Pension Royale : un chien devant la pension et son jardin" width="100%"></p>

<h1 align="center">Pension Royale</h1>

<p align="center">Une pension pour chiens à gérer sur son téléphone, avec un volet élevage.<br>
Faite avec Unity 6 pour Android, conçue avec ma sœur Lou.<br>
<a href="https://altaxia.fr/projets/downloads/pension-royale.apk">Télécharger l'APK (60 Mo)</a> · <a href="https://www.altaxia.fr/projets/pension-royale/">Page du projet</a> · <a href="README.md">Read in English</a></p>

Un client dépose un chien, avec son histoire et ses lubies. On le nourrit, on le brosse, on le lave, on joue avec lui, puis on le rend et on est payé. Les pièces servent à ouvrir des chambres et des chenils et à décorer, ce qui attire des chiens plus exigeants.

Lou a demandé deux choses qui se contredisent : des chiens qui repartent une fois heureux, et des chiots à élever. Le jeu a donc deux sortes de chiens. Les **pensionnaires** passent et rapportent des pièces. Les **résidents** restent, grandissent, s'entraînent et ont des portées.

| | |
|---|---|
| ![Accueil avec son comptoir et sa salle d'attente](docs/images/reception.jpg) | ![Chambre avec une niche, des paniers et des gamelles](docs/images/bedroom.jpg) |
| **L'accueil**, où les clients déposent leur chien. | **Les chambres**, à débloquer et à décorer. |
| ![Salle de bain et sa baignoire](docs/images/bathroom.jpg) | ![Passerelle du parcours d'agility](docs/images/agility.jpg) |
| **La salle de bain**, où l'on frotte les taches au doigt. | **Le parcours d'agility**, qui se joue au bon moment. |

## Ce qu'il y a dans le jeu

- Dix races, quinze traits de caractère et un tempérament propre à chaque chien
- Des besoins qui baissent avec le temps, y compris jeu fermé, jusqu'à une limite
- Dix chambres et chenils, dix décorations et dix accessoires à porter
- Des portées de un à cinq chiots, dont la robe vient des deux parents
- Un parcours d'agility où le moment du saut fait le score

## Une génétique qui s'explique

Chaque parent porte deux gènes de robe et en transmet un. Le premier tiré se voit, l'autre voyage. Une robe peut sauter une génération et revenir chez un petit-enfant, ce qui donne une raison d'élever plus d'une portée.

```mermaid
flowchart LR
    M["Mère<br>deux gènes de robe"] -- "un gène" --> P["Chiot"]
    F["Père<br>deux gènes de robe"] -- "un gène" --> P
    P --> V["Robe visible"]
    P --> H["Gène caché"]
    H -. "portée suivante" .-> G["Petit-enfant"]
```

Tout est tiré d'une graine. Fermer et rouvrir l'application redonne les mêmes chiots, relancer les dés ne sert donc à rien.

## Comment c'est construit

- **Un seul squelette pour toutes les races.** Les animations, les accessoires et les taches se règlent une fois et marchent sur tous les chiens.
- **Des scènes construites par le code.** Les chambres, le jardin, le parcours et les menus sortent d'outils d'éditeur, dans le menu *Pension Royale*. Ces outils comptent pour 55 des 189 scripts C#.
- **Du contenu en fichiers de données.** Une race, un trait, une chambre ou une décoration est un ScriptableObject, ajouté sans écrire de code.
- **Des tests sur les règles.** Les besoins, les paiements, les sauvegardes, la génétique et le score sont couverts par des tests EditMode.

![Toute la pension et son jardin, vus depuis l'éditeur](docs/images/overview.jpg)

## Ouvrir le projet

Les modèles viennent de deux packs Synty payants. Leur licence interdit de partager les fichiers : ils ne sont **pas dans ce dépôt** et les scènes paraîtront vides sans eux.

1. Installer Unity 6000.0.51f1 avec la prise en charge d'Android.
2. Importer [POLYGON Dog Pack](https://syntystore.com/products/polygon-dog) et [POLYGON Town Pack](https://syntystore.com/products/polygon-town-pack). Ils se rangent dans `Assets/Synty`.
3. Lancer *Pension Royale > Tout reconstruire* pour refaire les scènes.
4. Lancer *Pension Royale > Construire l'APK* pour construire l'application Android.

Le [document de conception](docs/GDD.md) raconte les choix du jeu, demandes de Lou comprises.

## Crédits et droits

Code et game design : Léïa Percherancier. Les cinq morceaux ont été faits pour le jeu. Co-conception et essais : Lou. L'idée est partie du jeu mobile *Dog Hotel*.

Modèles et animations : [Synty Studios](https://syntystore.com). Bruitages : [Kenney](https://kenney.nl) (CC0). Police : Nunito (SIL Open Font License).

Pas de licence libre. Le code se lit librement ; pour réutiliser quoi que ce soit, musique comprise, me demander avant.
