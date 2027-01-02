# Fonts

Jost and Inter are variable fonts with Latin and Cyrillic, under the SIL Open Font License 1.1 (the
`-OFL.txt` beside each), from Google Fonts' repository (github.com/google/fonts).

- **Jost** (`Jost.ttf`, `ofl/jost/Jost[wght].ttf`), weights 100 to 900, © 2020 The Jost Project
  Authors (indestructible type*): the screens' titles and lines (#406). Today's game uses it too.
- **Inter** (`Inter.ttf`, `ofl/inter/Inter[opsz,wght].ttf`), weights 100 to 900 and optical sizes
  14 to 32, © 2020 The Inter Project Authors (Rasmus Andersson): the screens' smaller words and
  hints (#406).

## Instrument glass

Roboto and Roboto Mono are unmodified variable fonts from
[Google Fonts at d50d12f1](https://github.com/google/fonts/tree/d50d12f162efc7bde4ce60f64b03949c56c9f317/ofl)
under the SIL Open Font License 1.1 in the adjacent `-OFL.txt` files.
The meter, GPS watch and tracker display use `roboto/Roboto[wdth,wght].ttf`
at widths 75, 88 and 100. The radio uses `robotomono/RobotoMono[wght].ttf`.
The original segmented digits and the player's HUD and menus are independent.

## Kathmandu sign painting

[kt_signs.svg](../textures/kt_signs.svg) contains original marks and lettering shaped
with HarfBuzz and converted to vector outlines. No additional font files are required.
The pharmacy, photo studio, oxygen supplier and travel offices use outlines
of Overpass, Archivo Black, Mukta and Khand from the same Google Fonts revision
as the instruments. The other Latin and Devanagari lettering uses Jost and these SIL Open Font
License families from [Google Fonts](https://github.com/google/fonts/tree/ba5b6e57f9ba58c967fbe54dafb5eaa12fcc77c9/ofl).

- Alfa Slab One, Anton, Baloo 2, Bebas Neue, Berkshire Swash, Bree Serif, Cinzel,
  Courgette, Kalam, Khand, Lilita One, Lobster, Modak, Mukta, Oswald, Pacifico,
  Rozha One, Rye, Teko and Yatra One. Each family directory contains its authors and licence.

Each SVG group names its business. The wide boards occupy four columns of 1024 × 128.
The projecting boards occupy sixteen columns of 256 × 256 starting at y = 1280.
Keep the same number on both faces of a business. Leave six pixels of bleed and
keep the outlined paths so the lettering survives import without system fonts.

## Asan's boards and price cards

[asan_signs.jpg](../textures/asan_signs.jpg) is a picture of made-up shop names and prices, painted by
[paint-asan-signs.mjs](../tools/paint-asan-signs.mjs) in Yatra One, Kalam, Khand, Baloo 2, Rozha One
and Mukta (SIL Open Font License 1.1, from the [Fontsource](https://fontsource.org) packages). No
font file is added to the game.

## The city's shop boards

[city_signs.jpg](../textures/city_signs.jpg) is a picture of made-up shop names for the newer streets,
painted by [paint-city-signs.mjs](../tools/paint-city-signs.mjs) in Yatra One, Kalam, Khand, Baloo 2,
Rozha One, Mukta and Teko (SIL Open Font License 1.1, from the [Fontsource](https://fontsource.org)
packages). No font file is added to the game.

## The boards round the Boudhanath Stupa

[boudha_signs.jpg](../textures/boudha_signs.jpg) is a picture of made-up shop names in Nepali, Tibetan and
English, painted by [paint-boudha-signs.mjs](../tools/paint-boudha-signs.mjs) in Yatra One, Kalam, Khand,
Baloo 2, Rozha One, Mukta, Teko, Laila, Oswald, Playfair Display and Noto Serif Tibetan (SIL Open Font
License 1.1, from the [Fontsource](https://fontsource.org) packages). No font file is added to the game.
[Where each word was found](../../docs/kathmandu-boudha-boards.md).

## The labels on the shops' goods

[shop_goods.jpg](../textures/shop_goods.jpg) and [shop_walls.jpg](../textures/shop_walls.jpg) are
pictures of made-up brands, book titles, posters and cloth patterns, painted by
[paint-shop-goods.mjs](../tools/paint-shop-goods.mjs) and
[paint-shop-walls.mjs](../tools/paint-shop-walls.mjs) in Yatra One, Khand,
Baloo 2, Rozha One, Mukta, Oswald, Playfair Display, Lobster, Bebas Neue, Abril Fatface, Archivo
Black, Courier Prime and Poppins (SIL Open Font License 1.1, from the
[Fontsource](https://fontsource.org) packages). No font file is added to the game.

## Kathmandu wayfinding and interior lettering

The terminal, street and parcel signs, arrivals counters, shop interiors and gate
plaques use the following unmodified faces from [Google Fonts at d50d12f1](https://github.com/google/fonts/tree/d50d12f162efc7bde4ce60f64b03949c56c9f317/ofl).
Each has its SIL Open Font License 1.1 and copyright notice in the adjacent
`-OFL.txt` file. The build includes these in the Windows credits.

| Local family | Source file under ofl | Use |
|---|---|---|
| ArchivoBlack | archivoblack/ArchivoBlack-Regular.ttf | Raised terminal capitals |
| Mukta | mukta/Mukta-ExtraBold.ttf | Nepali terminal name, bilingual boards and tickets |
| Overpass | overpass/Overpass[wght].ttf | Route and terminal directions, weight 730 |
| Khand | khand/Khand-Bold.ttf | Counter numbers, shop fittings and readouts |
| YatraOne | yatraone/YatraOne-Regular.ttf | Plaque headings and painted lettering |
| Laila | laila/Laila-SemiBold.ttf | Gate text, book and craft labels, parcel desk |
| Kalam | kalam/Kalam-Bold.ttf | Handwritten menus and school boards |

### Sign references

The [terminal photograph](https://english.ratopati.com/story/12449/Flights)
informed the raised gold lettering on brick. The two lines are stacked to
fit the game's shorter frontage. The airport approach follows the hierarchy
of the [Department of Roads drawings, sheets 03-02 to 03-04](https://www.dor.gov.np/home/guideline/force/traffic-sign-manual-2018--volume-2#page=81).
The locations, paired destinations, arrows and cabinet dimensions follow the
game's compressed route. The drawings specify Milan and Transport Heavy.
Mukta and Overpass are open-license adaptations for the game.

[wayfinding.py](../tools/wayfinding.py) shapes both scripts with HarfBuzz and
writes the original pictograms, borders and letter outlines into
[wayfinding.svg](../textures/wayfinding.svg). Regenerate with
`uv run godot/tools/wayfinding.py` from the repository root. Every panel
has eight pixels of bleed. Keep its crop in sync with Wayfinding.cs.
