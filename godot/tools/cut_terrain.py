# /// script
# requires-python = ">=3.12"
# dependencies = ["numpy", "scipy", "tifffile", "imagecodecs"]
# ///
"""Cut the real mountains round the Khumbu Icefall out of Copernicus's elevation model (#319).

Reads the Copernicus DEM GLO-30 tiles N27 E086 and N28 E086 (fetched from the AWS open data
bucket into a cache folder the first time) and writes, in godot/terrain/:

- survey.bin: two grids of heights on a local map in metres round Base Camp (east and north of
  28.0 N, 86.86 E), as little-endian 16-bit numbers, zlib-compressed: a near grid every 25 m and
  a far one every 120 m, row by row from the south-west corner;
- survey.json: where each grid lies, how its numbers turn into metres, and the glacier the game's
  own is fitted to: the Khumbu Glacier's line from below Base Camp up the Icefall and the Western
  Cwm to the foot of Lhotse's face, every 50 m along it, with its height, its heading, how far its
  ice reaches to each side and how high the ground stands there.

The game draws the walls from these (godot/src/Core/Peaks/). Run from the repository's root:
`uv run godot/tools/cut_terrain.py` (add `--tiles <folder>` to read tiles already downloaded).
"""

from __future__ import annotations

import argparse
import json
import urllib.request
import zlib
from pathlib import Path

import numpy as np
import tifffile
from scipy.ndimage import gaussian_filter, gaussian_filter1d, map_coordinates

TILES = ("N28_00_E086_00", "N27_00_E086_00")
BUCKET = "https://copernicus-dem-30m.s3.amazonaws.com"
ORIGIN = (28.0, 86.86)  # latitude, longitude of the map's (0, 0)
EARTH = 6371008.8
GRIDS = (
    # name, west, south, east, north, step (metres on the local map)
    ("near", -6000, -8000, 10000, 6000, 25),
    ("far", -30000, -25000, 13600, 25000, 120),
)
LOWEST, STEP = 2000.0, 0.125  # a grid's number n is LOWEST + n * STEP metres
# The glacier's line starts at the Western Cwm's head and runs down it by steepest descent, over
# the ground smoothed this much, until this far down the Khumbu Glacier.
CWM_HEAD = (4600.0, -2700.0)
SMOOTHING = 200.0
LINE_STEP = 50.0
# Places on the line, found by eye on its heights and on the map (east, north): the glacier's
# bend at Base Camp, the Icefall's foot where it steepens at about 5,400 m, its lip where the
# climb eases into the Cwm at about 5,980 m (the game's lip is fitted to it) and Camp 1. The
# survey gives each as how far along the line it is.
PLACES = {
    "base-camp": (82.0, 371.0),
    "icefall-foot": (580.0, 213.0),
    "lip": (1386.0, -959.0),
    "camp-1": (1789.0, -1517.0),
}


def mosaic(folder: Path) -> np.ndarray:
    """The two tiles one above the other: row 0 is 29 N, column 0 is 86 E, 3600 a degree."""
    rows = []
    for tile in TILES:
        path = folder / f"{tile}.tif"
        if not path.exists():
            folder.mkdir(parents=True, exist_ok=True)
            name = f"Copernicus_DSM_COG_10_{tile}_DEM"
            urllib.request.urlretrieve(f"{BUCKET}/{name}/{name}.tif", path)
        rows.append(tifffile.imread(path).astype(np.float64))
    return np.vstack(rows)


class Dem:
    def __init__(self, heights: np.ndarray) -> None:
        self.heights = heights
        self.kx = np.pi / 180 * EARTH * np.cos(np.radians(ORIGIN[0]))
        self.ky = np.pi / 180 * EARTH

    def at(
        self, east: np.ndarray, north: np.ndarray, field: np.ndarray | None = None
    ) -> np.ndarray:
        """Heights at points of the local map, read between the tile's four nearest samples."""
        lat = ORIGIN[0] + np.asarray(north, float) / self.ky
        lon = ORIGIN[1] + np.asarray(east, float) / self.kx
        row, col = (29 - lat) * 3600, (lon - 86) * 3600
        return map_coordinates(
            self.heights if field is None else field, [row, col], order=1, mode="nearest"
        )


def grid(dem: Dem, west: float, south: float, east: float, north: float, step: float) -> dict:
    columns = int(round((east - west) / step)) + 1
    rows = int(round((north - south) / step)) + 1
    es, ns = np.meshgrid(west + step * np.arange(columns), south + step * np.arange(rows))
    heights = dem.at(es, ns)
    numbers = np.clip(np.round((heights - LOWEST) / STEP), 0, 65535).astype("<u2")
    return {"west": west, "south": south, "step": step, "columns": columns, "rows": rows}, numbers


def glacier(dem: Dem) -> dict:
    """The Khumbu Glacier's line, from its lowest point here up to the Cwm's head."""
    step = 20.0
    west, south, east, north = -6000.0, -8000.0, 8000.0, 4000.0
    es, ns = np.meshgrid(np.arange(west, east, step), np.arange(south, north, step))
    smooth = gaussian_filter(dem.at(es, ns), SMOOTHING / step)
    slope_n, slope_e = np.gradient(smooth, step, step)

    def read(field: np.ndarray, e: float, n: float) -> float:
        return float(
            map_coordinates(field, [[(n - south) / step], [(e - west) / step]], order=1)[0]
        )

    e, n = CWM_HEAD
    points = []
    for _ in range(3000):
        points.append((e, n))
        ge, gn = read(slope_e, e, n), read(slope_n, e, n)
        length = float(np.hypot(ge, gn))
        if length < 1e-5 or not (west + 200 < e < east - 200 and south + 200 < n < north - 200):
            break
        e, n = e - ge / length * 15, n - gn / length * 15
    line = np.array(points[::-1])
    arc = np.concatenate([[0.0], np.cumsum(np.hypot(*np.diff(line, axis=0).T))])
    along = np.arange(0.0, arc[-1], LINE_STEP)
    xs = gaussian_filter1d(np.interp(along, arc, line[:, 0]), 3, mode="nearest")
    ys = gaussian_filter1d(np.interp(along, arc, line[:, 1]), 3, mode="nearest")
    de, dn = np.gradient(xs), np.gradient(ys)
    norm = np.hypot(de, dn)
    de, dn = de / norm, dn / norm
    heights = gaussian_filter1d(dem.at(xs, ys), 1.5, mode="nearest")
    # Each side's ice ends where the ground across the line has stood steeper than 22 degrees for
    # 60 m and more than 10 m over the line: the walls' foot.
    offs = np.arange(0.0, 2000.0, 10.0)
    reach = np.zeros((len(along), 2))
    foot = np.zeros((len(along), 2))
    for i in range(len(along)):
        for k, side in enumerate((-1.0, 1.0)):
            px = xs[i] + dn[i] * offs * side
            py = ys[i] - de[i] * offs * side
            h = dem.at(px, py)
            steep = np.convolve(np.degrees(np.arctan(np.gradient(h, 10.0))), np.ones(6) / 6, "same")
            hit = np.nonzero((steep > 22) & (h - heights[i] > 10))[0]
            j = int(hit[0]) if len(hit) else len(offs) - 1
            reach[i, k] = min(offs[j], 900.0)
            foot[i, k] = h[j]
    reach = gaussian_filter1d(reach, 3, axis=0, mode="nearest")
    foot = gaussian_filter1d(foot, 3, axis=0, mode="nearest")
    rounded = lambda values: [round(float(v), 1) for v in values]  # noqa: E731
    places = {
        name: round(float(along[np.argmin(np.hypot(xs - e, ys - n))]), 1)
        for name, (e, n) in PLACES.items()
    }
    return {
        "note": "Every 50 m up the Khumbu Glacier's line: east and north on the map, the ice's "
        "height, its heading (degrees from north, up the glacier), how far its ice reaches to the "
        "left and right going up, and how high the ground stands there, in metres.",
        "step": LINE_STEP,
        "places": places,
        "east": rounded(xs),
        "north": rounded(ys),
        "height": rounded(heights),
        "heading": rounded((np.degrees(np.arctan2(de, dn)) + 360) % 360),
        "left": rounded(reach[:, 0]),
        "right": rounded(reach[:, 1]),
        "leftHeight": rounded(foot[:, 0]),
        "rightHeight": rounded(foot[:, 1]),
    }


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--tiles", type=Path, default=Path.home() / ".cache" / "everest-terrain")
    parser.add_argument("--out", type=Path, default=Path("godot/terrain"))
    args = parser.parse_args()
    dem = Dem(mosaic(args.tiles))
    grids, blobs = [], []
    for name, *box in GRIDS:
        shape, numbers = grid(dem, *box)
        grids.append({"name": name, **shape})
        blobs.append(numbers.tobytes())
    args.out.mkdir(parents=True, exist_ok=True)
    (args.out / "survey.bin").write_bytes(zlib.compress(b"".join(blobs), 9))
    survey = {
        "note": "The mountains round the Khumbu Icefall from Copernicus DEM GLO-30 (#319), cut by "
        "godot/tools/cut_terrain.py: credits and licence in CREDITS.md.",
        "origin": {"latitude": ORIGIN[0], "longitude": ORIGIN[1]},
        "heights": {"lowest": LOWEST, "step": STEP},
        "grids": grids,
        "glacier": glacier(dem),
    }
    (args.out / "survey.json").write_text(json.dumps(survey, indent=1) + "\n")


if __name__ == "__main__":
    main()
