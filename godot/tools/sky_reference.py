# /// script
# requires-python = ">=3.12"
# dependencies = ["astropy>=7", "numpy"]
# ///
"""Write the real sky's positions the game's sky is checked against (godot/tests/Sky/sky.json).

Astropy works out, without the network (its own ephemeris, ERFA's), where the Sun, the Moon, the
planets and some bright stars stand over Base Camp at a few moments of the climb's season: their
altitude and azimuth, with no refraction, and the Moon's lit share. The game's sky
(godot/src/Core/Sky/) is a lighter calculation of the same, and its tests hold it to these within
what a player could see. Run from the repository's root:
`uv run godot/tools/sky_reference.py`.
"""

from __future__ import annotations

import json
import warnings
from pathlib import Path

import numpy as np

warnings.filterwarnings("ignore")

from astropy import units as u  # noqa: E402
from astropy.coordinates import AltAz, EarthLocation, SkyCoord, get_body, solar_system_ephemeris  # noqa: E402
from astropy.time import Time  # noqa: E402
from astropy.utils import iers  # noqa: E402

iers.conf.auto_download = False
iers.conf.auto_max_age = None

OUT = Path(__file__).resolve().parent.parent / "tests" / "Sky" / "sky.json"
LATITUDE, LONGITUDE, HEIGHT = 28.0, 86.86, 5400.0
NEPAL = 5.75  # hours ahead of UTC
MOMENTS = [
    ("2026-04-20", 3.0),
    ("2026-04-20", 5.5),
    ("2026-04-20", 12.0),
    ("2026-04-20", 18.5),
    ("2026-04-20", 21.0),
    ("2026-04-24", 22.0),
    ("2026-05-01", 23.5),
    ("2026-05-09", 4.0),
    ("2026-05-20", 2.0),
]
# Bright stars by name, in ICRS at the catalogue's epoch (the game's stars.bin is moved to 2026.3).
STARS = {
    "Polaris": (37.95456067, 89.26410897, 44.48, -11.85),
    "Vega": (279.23473479, 38.78368896, 200.94, 286.23),
    "Sirius": (101.28715533, -16.71611586, -546.01, -1223.07),
    "Antares": (247.35191542, -26.43200261, -12.11, -23.30),
    "Arcturus": (213.91530029, 19.18240916, -1093.39, -2000.06),
    "Canopus": (95.98795782, -52.69566138, 19.93, 23.24),
}
EPOCH, HIPPARCOS = 2026.3, 1991.25
BODIES = ["sun", "moon", "mercury", "venus", "mars", "jupiter", "saturn", "uranus"]


def moved(ra, de, pm_ra, pm_de):
    years = EPOCH - HIPPARCOS
    return ra + pm_ra / 3.6e6 * years / np.cos(np.radians(de)), de + pm_de / 3.6e6 * years


def main() -> None:
    place = EarthLocation(lat=LATITUDE * u.deg, lon=LONGITUDE * u.deg, height=HEIGHT * u.m)
    moments = []
    for date, hour in MOMENTS:
        when = Time(f"{date} 00:00:00", scale="utc") + (hour - NEPAL) * u.hour
        frame = AltAz(obstime=when, location=place, pressure=0 * u.hPa)
        entry = {
            "date": date,
            "hour": hour,
            "gmst": float(when.sidereal_time("mean", "greenwich").deg),
            "stars": {},
            "bodies": {},
        }
        for name, (ra, de, pm_ra, pm_de) in STARS.items():
            ra2, de2 = moved(ra, de, pm_ra, pm_de)
            seen = SkyCoord(ra=ra2 * u.deg, dec=de2 * u.deg, frame="icrs").transform_to(frame)
            entry["stars"][name] = {
                "ra": round(float(ra2), 7),
                "dec": round(float(de2), 7),
                "alt": round(float(seen.alt.deg), 4),
                "az": round(float(seen.az.deg), 4),
            }
        with solar_system_ephemeris.set("builtin"):
            sun = get_body("sun", when, place)
            moon = get_body("moon", when, place)
            for name in BODIES:
                body = get_body(name, when, place)
                seen = body.transform_to(frame)
                entry["bodies"][name] = {
                    "alt": round(float(seen.alt.deg), 4),
                    "az": round(float(seen.az.deg), 4),
                }
            elongation = sun.separation(moon).rad
            sun_distance = sun.distance.to(u.km).value
            moon_distance = moon.distance.to(u.km).value
            phase = np.arctan2(
                sun_distance * np.sin(elongation), moon_distance - sun_distance * np.cos(elongation)
            )
            entry["bodies"]["moon"]["lit"] = round(float((1 + np.cos(phase)) / 2), 4)
        moments.append(entry)
    OUT.write_text(
        json.dumps(
            {
                "note": (
                    "Where the real sky stands over Base Camp (28.0 N, 86.86 E, 5,400 m), as"
                    " astropy has it with no refraction: godot/tools/sky_reference.py."
                ),
                "moments": moments,
            },
            indent=1,
        )
        + "\n",
        encoding="utf-8",
    )


if __name__ == "__main__":
    main()
