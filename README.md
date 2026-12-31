<p align="center"><img src="docs/images/banner.jpg" alt="Pension Royale: a dog in front of the boarding house and its garden" width="100%"></p>

<h1 align="center">Pension Royale</h1>

<p align="center">A dog boarding house to run from your phone, with a breeding side.<br>
Made with Unity 6 for Android, co-designed with my sister Lou.<br>
<a href="https://altaxia.fr/projets/downloads/pension-royale.apk">Download the APK (60 MB)</a> · <a href="https://www.altaxia.fr/projets/pension-royale/">Project page</a> · <a href="README.fr.md">Lire en français</a></p>

A client drops off a dog, with its story and its quirks. You feed it, groom it, wash it and play with it, then hand it back and get paid. The coins go into rooms, kennels and decoration, which bring in more demanding dogs.

Lou asked for two things that contradict each other: dogs that leave once they are happy, and puppies to raise. So the game has two kinds of dogs. **Boarders** come and go and bring in coins. **Residents** stay, grow up, train and have litters.

| | |
|---|---|
| ![Reception with its desk and waiting room](docs/images/reception.jpg) | ![Bedroom with a kennel, baskets and bowls](docs/images/bedroom.jpg) |
| **Reception**, where clients drop off their dogs. | **Bedrooms**, to unlock and decorate. |
| ![Bathroom with its tub](docs/images/bathroom.jpg) | ![Dog walk on the agility course](docs/images/agility.jpg) |
| **Bathroom**, where you scrub the dirt off with a finger. | **Agility course**, played on timing. |

## What is in the game

- Ten breeds, fifteen character traits and a personality for each dog
- Needs that go down over time, including while the game is closed, up to a limit
- Ten rooms and kennels, ten decorations and ten accessories to wear
- Litters of one to five puppies, with a coat inherited from both parents
- An agility course where the timing of each jump makes the score

## Genetics you can explain

Each parent carries two coat genes and passes on one of them. The first one drawn shows, the other travels. A coat can skip a generation and come back in a grandchild, which gives a reason to raise more than one litter.

```mermaid
flowchart LR
    M["Mother<br>two coat genes"] -- "one gene" --> P["Puppy"]
    F["Father<br>two coat genes"] -- "one gene" --> P
    P --> V["Visible coat"]
    P --> H["Hidden gene"]
    H -. "next litter" .-> G["Grandchild"]
```

Everything is drawn from a seed. Closing and reopening the app gives the same puppies, so there is no point in rolling the dice again.

## How it is built

- **One skeleton for every breed.** Animations, accessories and dirt spots are set up once and work on all dogs.
- **Scenes built by code.** Rooms, garden, agility course and menus come out of editor tools, in the *Pension Royale* menu. 55 of the 189 C# scripts are such tools.
- **Content in data files.** A breed, a trait, a room or a decoration is a ScriptableObject, added without writing code.
- **Tests on the rules.** Needs, payments, saves, genetics and scoring are covered by EditMode tests.

![The whole boarding house and its garden, seen from the editor](docs/images/overview.jpg)

## Open the project

The art comes from two paid Synty packs. Their licence does not allow sharing the files, so they are **not in this repository** and the scenes will look empty without them.

1. Install Unity 6000.0.51f1 with Android support.
2. Import [POLYGON Dog Pack](https://syntystore.com/products/polygon-dog) and [POLYGON Town Pack](https://syntystore.com/products/polygon-town-pack). They go into `Assets/Synty`.
3. Run *Pension Royale > Tout reconstruire* to rebuild the scenes.
4. Run *Pension Royale > Construire l'APK* to build the Android app.

The code comments and the [design document](docs/GDD.md) are in French.

## Credits and rights

Code and game design: Léïa Percherancier. The five music tracks were made for the game. Co-design and testing: Lou. The idea started from the mobile game *Dog Hotel*.

Models and animations: [Synty Studios](https://syntystore.com). Sound effects: [Kenney](https://kenney.nl) (CC0). Font: Nunito (SIL Open Font License).

No open source licence. You are welcome to read the code; please ask before reusing anything, music included.
