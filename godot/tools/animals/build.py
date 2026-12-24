"""Builds the animals of the streets into godot/animals.

In the environment of tools/fleet/build.py:
.venv/bin/python build.py ../../animals [Dog Cow]
"""

import importlib
import os
import sys
from concurrent.futures import ProcessPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

ANIMALS = dict(Dog="dog", Cow="cow")


def make(folder, name):
    part = importlib.import_module(ANIMALS[name])
    getattr(part, ANIMALS[name])().save(os.path.join(folder, name + ".glb"), **part.SAVE)


if __name__ == "__main__":
    folder, names = sys.argv[1], sys.argv[2:] or list(ANIMALS)
    os.makedirs(folder, exist_ok=True)
    with ProcessPoolExecutor(2) as pool:
        for job in [pool.submit(make, folder, name) for name in names]:
            job.result()
