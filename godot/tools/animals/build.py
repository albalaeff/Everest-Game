"""Builds the animals of the streets into godot/animals: each one's body (.hide) and coats (.jpg).

In the environment of tools/fleet/build.py, and with the dog's source beside it:
uv pip install --no-deps dm_control==1.0.54
.venv/bin/python build.py ../../animals [dog cow]

The same script gives the same bytes. A cow takes over a minute, most of it to unfold its skin,
and a dog half of that.
"""

import importlib
import os
import sys
from concurrent.futures import ProcessPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)


def make(folder, name):
    importlib.import_module(f"{name}_coats").paint(
        folder, *importlib.import_module(name).save(folder)
    )


if __name__ == "__main__":
    folder, names = sys.argv[1], sys.argv[2:] or ["dog", "cow"]
    os.makedirs(folder, exist_ok=True)
    with ProcessPoolExecutor(2) as pool:
        for job in [pool.submit(make, folder, name) for name in names]:
            job.result()
