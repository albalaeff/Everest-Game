# The night sky

The real night sky (#525): `stars.bin`, `milky-way.jpg` and `sky.json`, made by
`tools/make_sky.py` from the catalogues and maps below. The game draws the stars and the Milky Way
from them where they stand over Base Camp at the climb's date and hour (`src/Core/Sky/`,
`src/World/Heavens.cs`).

The data is changed here: the stars to V 7.5 moved by their proper motions to April 2026 and
written as directions, magnitudes and colours; the Milky Way's map re-laid from right ascension 0 h
at the left, its brightness set in V magnitudes a square arcsecond, the stars drawn as points
masked out of the Hipparcos and Tycho map before it was added in, and saved as a JPEG.

## Sources and attribution

- **The Hipparcos Main Catalogue** (ESA 1997, *The Hipparcos and Tycho Catalogues*, ESA SP-1200),
  catalogue I/239 of the CDS, Strasbourg, read through VizieR (Ochsenbein, Bauer and Marcout 2000,
  A&AS 143, 23) at its Harvard mirror: positions, proper motions, V magnitudes and colours of the
  stars brighter than V 9. This research has made use of the VizieR catalogue access tool, CDS,
  Strasbourg, France.
- **The Yale Bright Star Catalogue**, 5th revised edition (Hoffleit and Warren 1991), catalogue V/50
  of the CDS, and its copy at the Smithsonian Astrophysical Observatory's Telescope Data Center: the
  few naked-eye stars Hipparcos gives no position of their own.
- **Deep Star Maps 2020** (NASA's Scientific Visualization Studio, visualization 4851,
  <https://svs.gsfc.nasa.gov/4851>): the maps `milkyway_2020_4k.exr` and `hiptyc_2020_4k.exr`, the
  sky's light from the Gaia DR2, Hipparcos and Tycho-2 catalogues. Credit: NASA/Goddard Space
  Flight Center Scientific Visualization Studio. Gaia DR2: ESA/Gaia/DPAC. NASA's images are free of
  copyright (<https://www.nasa.gov/nasa-brand-center/images-and-media/>); this use doesn't mean NASA
  or ESA endorse the game.

The checks' reference positions (`tests/Sky/sky.json`) were worked out with astropy
(<https://www.astropy.org>, Astropy Collaboration 2013, 2018, 2022) by `tools/sky_reference.py`.
