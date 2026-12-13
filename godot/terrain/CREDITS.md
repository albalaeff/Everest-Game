# Terrain

The real ground round the route (#319): `survey.bin` and `survey.json`, cut by
`tools/cut_terrain.py` from the Copernicus DEM GLO-30, a 30 m elevation model of the whole Earth
(tiles `N27_00_E086_00` and `N28_00_E086_00`, read from the public copy on AWS,
`s3://copernicus-dem-30m/`). The game draws the walls and the peaks round its glacier from it
(`src/Core/Peaks/`), a seventh of their real size.

The data is changed here: resampled onto a local map round Base Camp (every 25 m near the route,
every 120 m out to Cho Oyu and Makalu), heights rounded to an eighth of a metre, and the glacier's
line from Base Camp up the Western Cwm traced on it.

## Licence and attribution

Produced using Copernicus WorldDEM-30 © DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH
2014-2018 provided under COPERNICUS by the European Union and ESA; all rights reserved.

The organisations in charge of the Copernicus programme by law or by delegation do not incur any
liability for any use of the Copernicus WorldDEM-30.

The data is used and passed on under the licence for the Copernicus DEM GLO-30
([licence](https://documentation.dataspace.copernicus.eu/APIs/SentinelHub/Data/DEM/resources/license/License-COPDEM-30.pdf),
[product page](https://dataspace.copernicus.eu/explore-data/data-collections/copernicus-contributing-missions/collections-description/COP-DEM)):
anyone who receives it from this repository or with the game receives it on the same terms, and
nothing here means the European Union, ESA, DLR or Airbus endorse the game.
