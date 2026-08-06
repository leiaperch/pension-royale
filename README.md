# Pension Royale

Jeu mobile de gestion d'une pension pour chiens, avec un volet élevage.
Unity 6 · URP · Android · **paysage**.

Projet personnel, offert à Lou qui en est la co-conceptrice. Pas de publication sur un
store, pas de monétisation : l'objectif est un APK installable sur son téléphone.

---

## Documentation

| Document | Contenu |
|---|---|
| [docs/GDD.md](docs/GDD.md) | Game design : boucles, mécaniques, économie, direction artistique, contraintes techniques |
| [docs/BACKLOG.md](docs/BACKLOG.md) | 4 jalons, tickets avec critères d'acceptation |
| [docs/DECISIONS.md](docs/DECISIONS.md) | Décisions tranchées, avec les mesures qui les justifient |

Les deux idées structurantes, si vous ne lisez qu'une chose :

- **Deux catégories de chiens.** Les pensionnaires sont transitoires et rapportent des
  pièces ; les résidents sont permanents et servent la collection et l'élevage.
- **Un seul rig canin partagé** par les 18 races, ce qui rend l'ajout d'une race presque
  gratuit. Vérifié, voir [D-008](docs/DECISIONS.md).

---

## Mise en route

### 1. Assets requis, non inclus

Le dépôt ne contient **pas** les packs Synty : ce sont des assets payants, non
redistribuables, et ils pèsent plus de 500 Mo en Git LFS.

| Pack | Prix | Rôle |
|---|---|---|
| [POLYGON Dog Pack](https://syntystore.com/products/polygon-dog) | 99,99 $ | 18 races, 77 animations |
| [POLYGON Town Pack](https://syntystore.com/products/polygon-town-pack) | 49,99 $ | Pension, jardin, mobilier, personnages |

Importer les deux `.unitypackage` dans le projet. Ils se déposent sous `Assets/Synty/`,
qui est ignoré par Git.

> **Licence à l'achat unique uniquement.** L'abonnement SyntyPass ne donne aucun droit
> perpétuel : à sa résiliation on ne peut plus faire évoluer le projet. Voir
> [D-007](docs/DECISIONS.md).

### 2. Génération du contenu

Une fois les packs importés, dans l'éditeur, menu **Pension Royale** :

1. `Générer les races du jalon 1` — crée les 4 races et leur catalogue
2. `Construire la coque de chien` — assemble le prefab `Dog` à partir de `SK_Dog_ALL_01`
3. `Construire l'écran titre` — reconstruit la scène de menu
4. `Construire le banc d'essai chiens` — scène de vérification des performances

Tous ces outils sont rejouables sans effet de bord : ils recréent ce qu'ils produisent.

---

## Organisation du code

```
Assets/_Project/
  Scripts/Dogs/      données et runtime des chiens
  Scripts/Menu/      écran titre
  Scripts/Editor/    outils de génération (aucun code de jeu)
  ScriptableObjects/ races et catalogue
  Scenes/            MainMenu, Pension, BancChiens
  Settings/          URP, volume, contrôleurs d'animation
```

Le contenu est **data-driven** : ajouter une race ou une déco se fait dans l'inspecteur,
sans écrire de C#.

---

## Pièges déjà rencontrés

Notés ici parce qu'ils coûtent chacun une heure quand on retombe dessus.

- **`AssetDatabase.FindAssets("nom t:GameObject")` remonte le FBX autant que le prefab.**
  Instancier le FBX donne un objet tout gris : ses matériaux ne sont pas extraits. Filtrer
  sur `t:Prefab` et vérifier l'extension.
- **Les clips Synty portent du root motion.** Assigner un contrôleur fait décoller le
  chien du sol dans l'éditeur. Porter la position sur un objet d'ancrage parent.
- **Charger un asset avant `EditorSceneManager.NewScene`** invalide la référence : le
  contrôle de nullité passe, puis l'affectation écrit un null silencieux.
- **Le projet est en New Input System seul.** `StandaloneInputModule` lève une
  `InvalidOperationException` dès la première frame ; utiliser `InputSystemUIInputModule`.
- **`git filter-branch` réécrit aussi le répertoire de travail.** Sortir `Assets/Synty`
  de l'historique a supprimé les fichiers du disque, et le projet s'est retrouvé sans
  aucun modèle. Réimporter les deux packages suffit à réparer, mais il faut le savoir
  avant de lancer la commande.
- **Un Quad Unity montre sa face du côté -Z.** `Quaternion.LookRotation(normale)` pointe
  son +Z le long de la normale, donc la face visible regarde vers l'intérieur de l'objet
  et le back-face culling la supprime. Il faut `LookRotation(-normale)`. Symptôme
  trompeur : le décor a l'air vide alors que les objets sont bien là, à la bonne place et
  à la bonne taille.
- **`SkinnedMeshRenderer.BakeMesh` rend des positions dans l'espace du renderer**, pas
  dans celui de la racine de l'objet, et le maillage est animé. Il faut convertir en
  monde puis rattacher à l'os le plus proche, sinon les décorations restent figées dans
  la pose de cuisson.
- **Un générateur qui réutilise son résultat précédent ment.** `BuildBench` ne
  reconstruisait la coque que si elle manquait : un composant ajouté à `BuildShell`
  n'arrivait jamais sur un prefab déjà généré. Ces outils recréent toujours ce qu'ils
  produisent.

---

## Tests

```bash
"C:\Program Files\Unity\Hub\Editor\6000.0.51f1\Editor\Unity.exe" -batchmode -runTests -projectPath . -testPlatform EditMode -testResults TestResults.xml
```

Les tests couvrent la dégradation des besoins : plancher après une longue absence,
plafond de rattrapage, équivalence entre un grand pas et beaucoup de petits, horloge qui
recule, et relecture d'une sauvegarde antérieure à l'ajout d'un besoin.

---

## État

Jalon 1 en cours. Voir les tickets du dépôt pour le détail.
