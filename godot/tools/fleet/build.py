"""Builds the city's vehicles into godot/vehicles.

    uv venv --python 3.13 .venv
    uv pip install --python .venv/bin/python bpy numpy scipy scikit-image numba meshoptimizer==0.2.30a0 pillow
    .venv/bin/python build.py ../../vehicles [Rank Kite ...]
"""

import importlib
import os
import sys
from concurrent.futures import ProcessPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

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
)


def one(job):
    name, folder = job
    middle = 9000 if name in ("Bus", "Freight") else 6500
    importlib.import_module(FLEET[name]).build().save(os.path.join(folder, name + ".glb"), middle=middle)


def main():
    folder, names = sys.argv[1], sys.argv[2:] or list(FLEET)
    with ProcessPoolExecutor(min(len(names), os.cpu_count() or 1)) as pool:
        list(pool.map(one, [(n, folder) for n in names]))


if __name__ == "__main__":
    main()
