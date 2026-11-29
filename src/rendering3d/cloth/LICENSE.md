# The climbers' cloth

`cloth.jpg` is made from four photoscanned fabrics from [Poly Haven](https://polyhaven.com/),
released under [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/): no rights reserved,
free for any use. With thanks to their authors:

| Layer                  | Poly Haven asset                                           | Authors                  | Width scanned |
| ---------------------- | ---------------------------------------------------------- | ------------------------ | ------------- |
| 0: a down suit's nylon | [Bi Stretch](https://polyhaven.com/a/bi_stretch)           | colormass, Rico Cilliers | 26.4 cm       |
| 1: a softshell's twill | [Denim Fabric 06](https://polyhaven.com/a/denim_fabric_06) | Greg Zaal, Rico Cilliers | 25.4 cm       |
| 2: a pack's cordura    | [Rough Linen](https://polyhaven.com/a/rough_linen)         | colormass, Rico Cilliers | 27.1 cm       |
| 3: a glove's leather   | [Brown Leather](https://polyhaven.com/a/brown_leather)     | Rob Tuytel               | 40 cm         |

How it was made (#324), from each asset's 1k JPEGs, its colour (`diff` or `albedo`) and its
OpenGL normal map (`nor_gl`):

- Each layer is 512 × 512 texels; the file stacks the four, layer 0 at the top.
- Red and green are the normal's sideways parts over its upright part, `x / z` and `y / z`, times
  the layer's gain (`ClothMaps.GAINS`), stored as `0.5 + 0.5 × value`.
- Blue is the colour's lightness over its mean, halved.
- The nylon gains a ripstop's heavier threads, 44 to the layer's width, as raised ridges.
- Each layer is flipped upside down, so that its rows run up the texture as three.js reads a
  data texture's rows.
- The file is a JPEG at quality 80, its colours not subsampled.
