"""Builds the city's vehicles into godot/vehicles.

uv venv --python 3.13 .venv
uv pip install --python .venv/bin/python \\
    bpy numpy scipy scikit-image numba meshoptimizer==0.2.30a0 pillow
.venv/bin/python build.py ../../vehicles [Rank Kite ...]
"""

import importlib
import os
import sys
from concurrent.futures import ProcessPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import street  # noqa: E402

FLEET = dict(
    Rank="taxi",
    Kite="kite",
    Crest="crest",
    Volt="volt",
    Ridge="ridge",
    Local="local",
    Tempo="tempo",
    Bus="coach",
    Freight="truck",
    Hero="hero",
    Moto="bikes:moto",
    Scooter="bikes:scooter",
    Roadster="pedals:roadster",
    Trishaw="pedals:trishaw",
    Thela="kerb:thela",
    Works="kerb:works",
    Podium="kerb:podium",
)
# How many triangles the model keeps beyond the reach of its details.
MIDDLE = dict(
    Bus=9000,
    Freight=9000,
    Hero=9000,
    Moto=3500,
    Scooter=3500,
    Roadster=3500,
    Trishaw=3500,
    Thela=3500,
    Works=5000,
)


def one(job):
    name, folder = job
    module, _, make = FLEET[name].partition(":")
    car = getattr(importlib.import_module(module), make or "build")()
    car.save(
        os.path.join(folder, name + ".glb"), middle=MIDDLE.get(name, 6500), far=600 if make else 900
    )


def main():
    folder, names = sys.argv[1], sys.argv[2:] or list(FLEET)
    with ProcessPoolExecutor(min(len(names), os.cpu_count() or 1)) as pool:
        list(pool.map(one, [(n, folder) for n in names]))
    if not sys.argv[2:]:
        street.main(os.path.join(folder, "Street.png"))


if __name__ == "__main__":
    main()
