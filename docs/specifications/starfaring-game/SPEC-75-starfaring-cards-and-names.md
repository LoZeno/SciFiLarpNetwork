# SPEC-75: Starfaring cards and names

Status: proposed, waiting for the user's approval.

## Purpose and scope

The game comes with its own vector cards. On a new page of the Management application, game masters rename the game, rename each card and change its picture, so that the game suits their setting.

## Dependencies

- The default art in [`assets/cards/`](assets/cards) and [`assets/dice/`](assets/dice).
- Saving and version checks as in [SPEC-55](../SPEC-55-game-settings.md).
- The picture checks of the media library ([SPEC-35](../SPEC-35-shared-media-library.md)), as a model. Card pictures are not library media.

## Default cards

- The default pictures are the 63 SVG files in `assets/cards`: 62 faces and the back. The six dice faces are in `assets/dice`.
- During implementation they move to one shared folder of the repository, and the links here follow. The backend ships them and serves them. Both applications read them from the API, so there is one copy.
- Without any change by game masters, players see exactly these files. No internet connection is needed.

### Card keys

A card's key is the name of its default file without `.svg`. It never changes, whatever the card is called.

| Keys | Cards |
|---|---|
| `matter-01-beacon-of-worlds` … `matter-10-flagship-of-ships` | +1 to +10, three Courses |
| `antimatter-01-beacon-of-worlds` … `antimatter-10-flagship-of-ships` | −1 to −10, three Courses |
| `void-00-singularity-alpha`, `void-00-singularity-omega` | the two zero cards |
| `card-back` | the back; it has a picture and no name |

### Default names

A default name is built from three words: *Matter Comet of Worlds*, in Italian *Cometa dei Mondi di Materia*.

| Value | English | Italian |
|---:|---|---|
| 1 | Beacon | Faro |
| 2 | Twins | Gemelli |
| 3 | Triad | Triade |
| 4 | Quadrant | Quadrante |
| 5 | Cluster | Ammasso |
| 6 | Constellation | Costellazione |
| 7 | Comet | Cometa |
| 8 | Gate | Portale |
| 9 | Navigator | Navigatore |
| 10 | Flagship | Ammiraglia |

| Word | English | Italian |
|---|---|---|
| Positive cards | Matter | Materia |
| Negative cards | Antimatter | Antimateria |
| Courses | Worlds, Stations, Ships | Mondi, Stazioni, Navi |
| Zero cards | Singularity Alpha, Singularity Omega | Singolarità Alfa, Singolarità Omega |

## What can be changed

| Part | Limit | Empty means |
|---|---|---|
| Name of the game | 1–40 characters | Starfaring |
| Name of each of the 62 cards | 1–60 characters | its default name |
| Picture of each card and of the back | see [Pictures](#pictures) | its default picture |
| Words of the rules | 1–40 characters each | their default words |

- A custom name is one text, shown in both languages. A default name follows the player's language.
- Names are plain text on one line. Spaces at the ends are removed. Control characters are refused.
- Two cards may not have the same name in the same language, ignoring case, defaults included.
- Nothing here changes a card's value, Course, or the ranking.
- A change applies at once, also in a match going on.

### Words of the rules

If only cards could be renamed, the rules would still speak of another setting. So these words can be changed too:

| Group | Words |
|---|---|
| Deck | Matter, Antimatter, Singularity, Singularities, Course, Courses, Worlds, Stations, Ships |
| Table | Star Pot, nav dice, anchor card |
| Dice | gate, lantern, arrow, cargo, sunrise, wing |
| Hands | the 13 of Lantern Rock Station, and Stargazer's Row, Short Hop, Pair and Moon |
| Rule sets | Lantern Rock Station, Meridian Sky Casino |
| House rules | the 11 names in the rules |
| Places and people | planet Veyra; Aerie Nine; planet Cirrus; Frostline Lodge; Imre Vale; Joss Arden |

Changing a deck word also changes the default card names built from it. A card with its own name keeps it. Ordinary words, such as stand, gain, credit and draw pile, stay as they are.

## Management screen

A new entry **Card game** (Italian: **Gioco di carte**) in the navigation, next to **Game settings**. Readers see everything; administrators change it. It works while the game is switched off, so that a theme can be prepared.

| Tab | Italian | Content |
|---|---|---|
| **Cards** | **Carte** | The name of the game above a grid of the 63 pictures, each with its name and value. Filters: Matter, Antimatter, zero cards, changed only. |
| **Words** | **Termini** | The words of the rules by group, each beside its default |

Choosing a card opens it beside the grid:

- the large picture, with the value as players see it;
- the name field, with the default name as its hint;
- **Change picture** (**Cambia immagine**), **Restore picture** (**Ripristina immagine**), **Restore name** (**Ripristina nome**).

Names and words are saved together, with **Save** and **Discard changes** as in Game settings. A picture is saved as soon as it is chosen and confirmed. **Restore everything** (**Ripristina tutto**) brings back all names, words and pictures after a confirmation.

## Pictures

| Rule | Value |
|---|---|
| Formats | SVG, PNG, JPEG, WebP; the type is read from the content, never from the name |
| Size | SVG up to 512 KB; the others up to 1 MB |
| Pixels | up to 4096 on each side |
| Shape | 3:4 is best. Another shape is shown whole, centred on the card, never cut or stretched. |

The media library and network backgrounds go on refusing SVG. Only this feature accepts it, under these rules:

- The file is parsed as XML with document types and entities forbidden.
- Only elements and attributes on a list are accepted: shapes, groups, `defs`, `use`, gradients, clip paths, masks, patterns, `text`, `tspan`, `title`, `desc`, and their drawing attributes, `style` excluded. The default art passes this check.
- A reference may only point inside the same file (`#name`). Scripts, event attributes, `foreignObject`, `image`, `a`, animation and outside addresses are refused.
- At most 5,000 elements, 20 levels deep, and 20,000 elements once every `use` is expanded. A `use` that leads back to itself is refused.
- A `viewBox`, or a width and height, is required.
- A refused file is refused whole. The server never repairs one.
- Pictures are served with their exact type, `X-Content-Type-Options: nosniff` and `Content-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; sandbox`.
- The web application shows a card picture only through `<img>`, never inside the page's own markup.

A picture's address contains a hash of its content, so it can be cached for a long time and changes when the picture does.

## Persistence

- One event stream with a fixed id holds the name of the game, the card names and the words. Each save stores only what differs from the default.
- A second stream holds which card has which picture. The files go in the same kind of store as the media files, outside the library. A replaced file is deleted once no card uses it.
- Backups cover both, like the media files.
- Each stream has its own version. An outdated one is refused with `errors.staleVersion`.

## API

| Call | Who | Does |
|---|---|---|
| `GET /api/v1/card-game/theme` | readers | Everything, with defaults, limits, version and actions |
| `PUT /api/v1/card-game/theme/names` | administrators | Saves the name of the game, all card names and all words at once |
| `PUT /api/v1/card-game/theme/pictures/{key}` | administrators | Replaces one picture |
| `DELETE /api/v1/card-game/theme/pictures/{key}` | administrators | Brings back one default |
| `DELETE /api/v1/card-game/theme` | administrators | Brings back everything |
| `GET /api/v1/device/card-game/pictures/{key}/{hash}` | signed-in characters | One picture |

Every change that the page can make can also be made by a program through this API, with the same sign-in, rights and checks. No other way in is added.

| Code | English | Italian |
|---|---|---|
| `errors.cardGameNameInvalid` | Write a name within the limit, on one line. | Scrivi un nome entro il limite, su una sola riga. |
| `errors.cardGameNameTaken` | Two cards cannot have the same name. | Due carte non possono avere lo stesso nome. |
| `errors.cardGamePictureFormat` | Choose an SVG, PNG, JPEG or WebP picture. | Scegli un'immagine SVG, PNG, JPEG o WebP. |
| `errors.cardGamePictureTooLarge` | The picture is too large. | L'immagine è troppo grande. |
| `errors.cardGamePictureUnsafe` | This SVG contains something that is not allowed: {0}. | Questo SVG contiene qualcosa che non è permesso: {0}. |

## Acceptance criteria

- A new installation shows the 63 default pictures and default names in both languages.
- A game master can rename the game, any card and any word, and replace any picture; players see it at the next refresh of their page.
- Each change can be undone alone, and all of them together.
- An SVG with a script, an outside address or an entity is refused, and nothing is stored.
- A reader can look but not change; the server refuses it too.

## Verification

- Tests for names: limits, duplicates in either language, defaults built from changed words.
- Tests for SVG: every default file is accepted; one test for each refused element, attribute, reference and limit.
- API tests for rights, versions, headers and unknown keys.
- Management view model tests, and a check of the page in both languages.
- A picture changed during a match appears without changing the match.
