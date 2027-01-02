# The street dog's source

`dog.hide` and `dog_coats.jpg` are made from the skin of the dog in [dm_control 1.0.54](https://github.com/google-deepmind/dm_control/tree/1.0.54/dm_control/suite/dog_assets) (`dog_skin.skn`).

Copyright 2020 The dm_control Authors. Licensed under the [Apache License, Version 2.0](https://www.apache.org/licenses/LICENSE-2.0) ([local copy](Apache-2.0.txt)). You may not use these files except in compliance with that licence. Unless required by applicable law or agreed to in writing, they are distributed on an "as is" basis, without warranties or conditions of any kind, either express or implied.

**Changed for Everest:** the mouth is closed and new eyes, lids, teeth, tongue and claws are added. The bones, their weights, the ears and the tail are new, and so are the coarser levels, the lie of the hair and every coat. No texture of the source is used. [tools/animals/dog.py](https://github.com/albalaeff/Everest-Game/blob/main/godot/tools/animals/dog.py) and `dog_coats.py` make all of these changes.

**Rudi** (`rudi.hide` and `rudi_coats.jpg`) adapts that same licensed dog. The [spaniel sculpt](../tools/animals/rudi.py) reshapes the head and body, builds hanging ears and changes the direction and length of the hair. The [Blenheim markings](../tools/animals/rudi_coats.py) are original. Run `python build.py ../../animals rudi` from `godot/tools/animals` with the street dog's dependencies and `dog.hide` present.

The cow (`cow.hide`, `cow_coats.jpg`) is Everest's own work.
