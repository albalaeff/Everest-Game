# /// script
# requires-python = ">=3.12"
# dependencies = ["numpy", "scipy", "pillow", "OpenEXR"]
# ///
"""Make the real night sky's data (the night sky over Everest): the stars and the Milky Way.

Reads, from the folder given with --from:

- hip_main_v9.tsv: the Hipparcos Main Catalogue (ESA 1997, VizieR I/239/hip_main), every star
  brighter than V 9: HIP, Vmag, B-V, RAICRS, DEICRS (degrees, ICRS, epoch J1991.25), pmRA, pmDE
  (mas/yr), Plx, V-I, as VizieR's tab-separated text
  (asu-tsv?-source=I/239/hip_main&-out=HIP,Vmag,B-V,RAICRS,DEICRS,pmRA,pmDE,Plx,V-I&Vmag=<9);
- bsc5.tsv: the Yale Bright Star Catalogue, 5th revised edition (Hoffleit and Warren 1991, VizieR
  V/50/catalog: HR, Name, HD, Vmag, B-V, RAJ2000, DEJ2000, pmRA, pmDE), for the few naked-eye stars
  Hipparcos has no position for (double stars it measured as one, and the like), and bsc5.dat.gz,
  the same catalogue in its own layout, for which of its stars are variable;
- milkyway_2020_4k.exr and hiptyc_2020_4k.exr: NASA's Deep Star Maps 2020 (SVS 4851), the sky's
  light in ICRS right ascension and declination, plate carree, the first without the Hipparcos and
  Tycho stars (the Milky Way's faint stars, from Gaia DR2), the second those stars alone.

Writes, in godot/sky/:

- stars.bin: every star to V 7.5, brightest first, as little-endian 32-bit floats, zlib-compressed:
  x, y, z (its direction in ICRS, which the game turns into the sky of the hour, at the epoch
  sky.json gives, proper motion applied), V, B-V;
- milky-way.jpg: the light of every star fainter than those, the Milky Way, in ICRS, plate carree,
  right ascension from 0 h at the left edge growing to the right, declination +90 at the top, its
  values sRGB-encoded linear light, 1.0 being the radiance sky.json gives;
- sky.json: what the files hold, and how bright the Milky Way is.

The Milky Way's map is NASA's faint stars, with the Hipparcos and Tycho stars fainter than the
drawn ones added back (their own map with the drawn stars masked out): its brightness is set by
the brightest of the Milky Way's star clouds, round Sagittarius, at MILKY_WAY_BRIGHTEST, and the
added stars' by measuring how bright the Hipparcos stars are in their map. Run from the
repository's root: `uv run godot/tools/make_sky.py --from <folder>`.
"""

from __future__ import annotations

import argparse
import gzip
import json
import math
import zlib
from pathlib import Path

import numpy as np
import OpenEXR
from PIL import Image
from scipy.ndimage import gaussian_filter
from scipy.spatial import cKDTree

OUT = Path(__file__).resolve().parent.parent / "sky"
# The faintest star drawn as a point of its own: fainter ones go into the Milky Way's map.
FAINTEST = 7.5
# The epoch the stars' positions are moved to by their proper motions: April 2026, the climb's.
EPOCH = 2026.3
HIPPARCOS_EPOCH = 1991.25
BSC_EPOCH = 2000.0
# The brightest of the Milky Way, the star clouds of Sagittarius and Scutum, in V magnitudes a
# square arcsecond, all its stars' light together (Roach and Gordon, The Light of the Night Sky:
# the integrated starlight's brightest, about 1,500 S10(V) units, a 10th-magnitude star a square
# degree each); the map's 99.9th percentile is taken for it.
MILKY_WAY_BRIGHTEST = 19.9
ARCSEC = math.pi / (180 * 3600)
LUMINANCE = np.array([0.2126, 0.7152, 0.0722], np.float32)


def unit(ra_deg: np.ndarray, de_deg: np.ndarray) -> np.ndarray:
    ra, de = np.radians(ra_deg), np.radians(de_deg)
    return np.stack([np.cos(de) * np.cos(ra), np.cos(de) * np.sin(ra), np.sin(de)], 1)


def moved(ra_deg, de_deg, pm_ra_mas, pm_de_mas, years):
    """A position moved by its proper motion (mu_alpha* and mu_delta, mas a year) over `years`."""
    de = np.radians(de_deg)
    ra = ra_deg + pm_ra_mas / 3.6e6 * years / np.maximum(np.cos(de), 1e-6)
    return ra % 360.0, np.clip(de_deg + pm_de_mas / 3.6e6 * years, -90, 90)


def table(path: Path) -> list[list[str]]:
    rows = []
    header = None
    for line in path.read_text(encoding="utf-8").splitlines():
        if line.startswith("#") or not line.strip():
            continue
        cells = line.split("\t")
        if header is None:
            header = [cell.strip() for cell in cells]
            continue
        if cells[0].startswith("-") or not cells[0].strip() or not cells[0].strip()[0].isdigit():
            continue
        rows.append(dict(zip(header, (cell.strip() for cell in cells), strict=False)))
    return rows


def number(text: str) -> float:
    return float(text) if text.strip() else math.nan


def sexagesimal(text: str, hours: bool) -> float:
    if not text.strip():
        return math.nan
    sign = -1.0 if text.strip().startswith("-") else 1.0
    parts = [abs(float(part)) for part in text.replace("+", "").replace("-", "").split()]
    value = parts[0] + parts[1] / 60 + parts[2] / 3600
    return sign * value * (15.0 if hours else 1.0)


def hipparcos(folder: Path):
    rows = table(folder / "hip_main_v9.tsv")
    v = np.array([number(row["Vmag"]) for row in rows])
    bv = np.array([number(row["B-V"]) for row in rows])
    vi = np.array([number(row.get("V-I", "")) for row in rows])
    ra = np.array([number(row["RAICRS"]) for row in rows])
    de = np.array([number(row["DEICRS"]) for row in rows])
    pm_ra = np.nan_to_num(np.array([number(row["pmRA"]) for row in rows]))
    pm_de = np.nan_to_num(np.array([number(row["pmDE"]) for row in rows]))
    # A colour where B-V isn't given: from V-I (Caldwell et al. 1993's main sequence), or a Sun's.
    guessed = np.where(np.isfinite(vi), 0.07 + 0.83 * vi - 0.08 * vi * vi, 0.65)
    bv = np.where(np.isfinite(bv), bv, guessed)
    placed = np.isfinite(ra) & np.isfinite(de) & np.isfinite(v)
    ra, de = moved(ra[placed], de[placed], pm_ra[placed], pm_de[placed], EPOCH - HIPPARCOS_EPOCH)
    print(f"Hipparcos: {len(rows)} stars, {int((~placed).sum())} without a position")
    return unit(ra, de), v[placed], bv[placed]


def bright_star_catalogue(folder: Path):
    rows = table(folder / "bsc5.tsv")
    v = np.array([number(row["Vmag"]) for row in rows])
    bv = np.array([number(row["B-V"]) for row in rows])
    ra = np.array([sexagesimal(row["RAJ2000"], True) for row in rows])
    de = np.array([sexagesimal(row["DEJ2000"], False) for row in rows])
    pm_ra = (
        np.nan_to_num(np.array([number(row["pmRA"]) for row in rows]))
        * 1000
        * np.cos(np.radians(np.nan_to_num(de)))
    )
    pm_de = np.nan_to_num(np.array([number(row["pmDE"]) for row in rows])) * 1000
    names = [f"HR {row['HR']} {row['Name']}".strip() for row in rows]
    # Its variable stars, named as such, are given at their brightest, Miras at their maxima and
    # T Coronae Borealis in outburst: Hipparcos has them, fainter than V 9 most of the time. The
    # suspected ones (an NSV number, "Var?") vary too little to matter.
    with gzip.open(folder / "bsc5.dat.gz", "rt", encoding="ascii") as file:
        named = {int(line[0:4]): line[51:60].strip() for line in file}
    variable = {
        hr
        for hr, name in named.items()
        if name and not name.isdigit() and not name.startswith("Var")
    }
    steady = np.array([int(row["HR"]) not in variable for row in rows])
    placed = np.isfinite(ra) & np.isfinite(de) & np.isfinite(v) & steady
    ra, de = moved(ra[placed], de[placed], pm_ra[placed], pm_de[placed], EPOCH - BSC_EPOCH)
    bv = np.where(np.isfinite(bv[placed]), bv[placed], 0.65)
    return (
        unit(ra, de),
        v[placed],
        bv,
        [name for name, keep in zip(names, placed, strict=True) if keep],
    )


def catalogue(folder: Path):
    xyz, v, bv = hipparcos(folder)
    # The Bright Star Catalogue's stars with no Hipparcos star within an arcminute: those Hipparcos
    # couldn't place (Xi Ursae Majoris, Xi Scorpii, ...) and a few others.
    bxyz, bv_mag, bbv, names = bright_star_catalogue(folder)
    tree = cKDTree(xyz)
    distance, _ = tree.query(bxyz)
    missing = (distance > 2 * math.sin(math.radians(1 / 60) / 2)) & (bv_mag <= FAINTEST)
    print(
        "Added from the Bright Star Catalogue: "
        + ", ".join(f"{names[i]} (V {bv_mag[i]:.2f})" for i in np.where(missing)[0])
    )
    xyz = np.concatenate([xyz, bxyz[missing]])
    v = np.concatenate([v, bv_mag[missing]])
    bv = np.concatenate([bv, bbv[missing]])
    order = np.argsort(v, kind="stable")
    return xyz[order], v[order], bv[order]


def read_exr(path: Path) -> np.ndarray:
    with OpenEXR.File(str(path)) as file:
        return file.channels()["RGB"].pixels.astype(np.float32)


def relaid(image: np.ndarray) -> np.ndarray:
    """NASA's map, centred on 0 h with right ascension growing to the left, laid out from 0 h at
    the left edge growing to the right."""
    width = image.shape[1]
    return np.roll(image[:, ::-1], width // 2 + 1, axis=1)


def texel_solid_angles(height: int, width: int) -> np.ndarray:
    rows = (np.arange(height) + 0.5) / height
    return ((2 * math.pi / width) * (math.pi / height) * np.sin(rows * math.pi))[:, None]


def texel_of(xyz: np.ndarray, height: int, width: int):
    ra = np.degrees(np.arctan2(xyz[:, 1], xyz[:, 0])) % 360
    de = np.degrees(np.arcsin(np.clip(xyz[:, 2], -1, 1)))
    return ra / 360 * width - 0.5, (90 - de) / 180 * height - 0.5


def star_scale(stars: np.ndarray, xyz: np.ndarray, v: np.ndarray) -> float:
    """How much of the Hipparcos and Tycho map's light a star of V 0 is: measured on lone stars of
    V 6.5 to 8.5, each's light summed round it less the ground round it."""
    height, width = stars.shape[:2]
    luminance = stars @ LUMINANCE
    omega = texel_solid_angles(height, width)
    tree = cKDTree(xyz)
    xs, ys = texel_of(xyz, height, width)
    ratios = []
    for i in np.where((v > 6.5) & (v < 8.5) & (np.abs(xyz[:, 2]) < 0.75))[0]:
        if len(tree.query_ball_point(xyz[i], math.radians(0.6))) > 1:
            continue
        x, y = int(round(xs[i])), int(round(ys[i]))
        if x < 5 or x >= width - 5:
            continue
        box = luminance[y - 4 : y + 5, x - 4 : x + 5]
        ring = np.concatenate([box[0], box[-1], box[:, 0], box[:, -1]])
        ratios.append(((box - np.median(ring)) * omega[y - 4 : y + 5]).sum() / 10 ** (-0.4 * v[i]))
    scale = np.median(ratios)
    print(
        f"The Hipparcos and Tycho map's scale, from {len(ratios)} lone stars:"
        f" {scale:.4g} a V 0 star"
    )
    return float(scale)


def without_drawn(stars: np.ndarray, xyz: np.ndarray, v: np.ndarray) -> np.ndarray:
    """The Hipparcos and Tycho stars' map with the stars drawn as points masked out, each hole
    filled from the light round it."""
    height, width = stars.shape[:2]
    keep = np.ones((height, width), np.float32)
    xs, ys = texel_of(xyz, height, width)
    for x, y, magnitude in zip(xs, ys, v, strict=True):
        if magnitude > FAINTEST:
            continue
        radius = 1.8 + 0.6 * max(0.0, 9.0 - magnitude)
        stretch = 1 / max(math.sin((y + 0.5) / height * math.pi), 0.02)
        y0, y1 = int(math.floor(y - radius)), int(math.ceil(y + radius))
        x0, x1 = int(math.floor(x - radius * stretch)), int(math.ceil(x + radius * stretch))
        for row in range(max(y0, 0), min(y1, height - 1) + 1):
            for column in range(x0, x1 + 1):
                dx, dy = (column - x) / stretch, row - y
                if dx * dx + dy * dy <= radius * radius:
                    keep[row, column % width] = 0
    print(f"Masked {100 * (1 - keep.mean()):.2f} % of the map round the drawn stars")
    weight = gaussian_filter(keep, 3, mode=("nearest", "wrap"))
    filled = np.empty_like(stars)
    for channel in range(3):
        around = gaussian_filter(
            stars[..., channel] * keep, 3, mode=("nearest", "wrap")
        ) / np.maximum(weight, 1e-4)
        filled[..., channel] = np.where(keep > 0, stars[..., channel], around)
    return filled


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument(
        "--from", dest="source", type=Path, required=True, help="the folder with the downloads"
    )
    folder = parser.parse_args().source
    OUT.mkdir(exist_ok=True)

    xyz, v, bv = catalogue(folder)
    drawn = v <= FAINTEST
    records = np.concatenate([xyz[drawn], v[drawn, None], bv[drawn, None]], 1).astype("<f4")
    (OUT / "stars.bin").write_bytes(zlib.compress(records.tobytes(), 9))
    print(f"stars.bin: {int(drawn.sum())} stars to V {FAINTEST}")

    faint = relaid(read_exr(folder / "milkyway_2020_4k.exr"))
    stars = relaid(read_exr(folder / "hiptyc_2020_4k.exr"))
    scale = star_scale(stars, xyz, v)
    # Radiance in V 0 stars a steradian: the faint stars' map set by its brightest, the
    # Hipparcos and Tycho stars' by its measured scale.
    brightest = np.percentile(faint @ LUMINANCE, 99.9)
    per_steradian = 10 ** (-0.4 * MILKY_WAY_BRIGHTEST) / ARCSEC**2
    light = (
        faint * (per_steradian / brightest)
        + gaussian_filter(
            without_drawn(stars, xyz, v), (0.6, 0.6, 0), mode=("nearest", "wrap", "nearest")
        )
        / scale
    )
    one = float(np.percentile(light @ LUMINANCE, 99.995))
    encoded = np.clip(light / one, 0, 1)
    encoded = np.where(
        encoded <= 0.0031308, 12.92 * encoded, 1.055 * np.power(encoded, 1 / 2.4) - 0.055
    )
    pixels = np.clip(np.round(encoded * 255), 0, 255).astype(np.uint8)
    # A JPEG at its finest, colour not subsampled: a third of a PNG's size, the faint stars' grain
    # being what a PNG can't squeeze.
    Image.fromarray(pixels).save(OUT / "milky-way.jpg", quality=95, subsampling=0, optimize=True)
    omega = texel_solid_angles(*light.shape[:2])
    total = float(((light @ LUMINANCE) * omega).sum())
    drawn_light = float((10 ** (-0.4 * v[drawn])).sum())
    print(
        f"milky-way.jpg: 1.0 is {-2.5 * math.log10(one * ARCSEC**2):.2f} mag/arcsec2; the whole map"
        f" holds {total:.0f} V 0 stars' light, the drawn stars {drawn_light:.0f}"
    )

    meta = {
        "note": (
            "The real night sky's stars and Milky Way, made by godot/tools/make_sky.py from the"
            " Hipparcos Main Catalogue, the Yale Bright Star Catalogue and NASA's Deep Star Maps"
            " 2020: sources and credits in CREDITS.md."
        ),
        "stars": {
            "file": "stars.bin",
            "count": int(drawn.sum()),
            "faintest": FAINTEST,
            "epoch": EPOCH,
            "frame": "ICRS",
            "record": "x, y, z, V, B-V: little-endian float32, zlib-compressed, brightest first",
        },
        "milkyWay": {
            "file": "milky-way.jpg",
            "frame": (
                "ICRS, plate carree: right ascension 0 h at the left edge growing to the right,"
                " declination +90 at the top"
            ),
            "one": -2.5 * math.log10(one * ARCSEC**2),
            "oneNote": "the V magnitude a square arcsecond of a texel whose linear value is 1.0",
            "brightest": MILKY_WAY_BRIGHTEST,
        },
    }
    (OUT / "sky.json").write_text(json.dumps(meta, indent=1) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
