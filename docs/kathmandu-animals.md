# Kathmandu's dogs and cows

[Player controls](../godot/KATHMANDU.md) · [How the traffic drives](kathmandu-traffic.md) · [Animation inventory](kathmandu-animation.md#animals)

The street dogs, puppies, cows and calves of the city: how they are made, what they do and how to look at them. The mark to reach is an animal in Red Dead Redemption 2, in looks and in behaviour. Nothing of that game is used.

The pigeons are in [the bazaar's notes](kathmandu-asan.md), the shelducks and kites in [the valley's birds](kathmandu-birds.md), the monkeys in [Swayambhu's](swayambhu.md).

## For the player

- **Dogs** differ. Most come to meet you, sniff your hand and may follow for a while. A shy one keeps its distance until you stand still. A few guard their street: they bark and see you off. Run at one and it flees with its tail tucked.
- **E** pets a dog that lets you, or touches a cow. You crouch or bend down, and your own hand strokes its head and neck. It likes that, and remembers. **E** again, or a step away, ends it.
- **Cows** know that everybody goes round them. They chew, doze, lick their calf and nose about for peelings. A calf drinks from its mother and runs about beside her.
- By night the dogs sleep curled up, and one bark is answered down the whole street.

## How they are made

| Part | Where | What |
|---|---|---|
| Shape, bones, coats | [tools/animals](../godot/tools/animals) → `godot/animals/*.hide`, `*_coats.jpg` | Python. The same script gives the same bytes: never edit the files by hand |
| Drawing | [Coats](../godot/src/Kathmandu/Animals/Coats.cs), `shaders/beast*.gd*` | Every dog in seven draw calls, and every cow: skin at four distances, two of fur, one of shadows. [Contact](../godot/src/Kathmandu/Animals/Contact.cs) lays the soft dark on the road under the nearest eight |
| Body | [Body](../godot/src/Core/Kathmandu/Animals/Body.cs), [Rig](../godot/src/Core/Kathmandu/Animals/Rig.cs), `DogActs`, `CowActs`, `Stances` | Nothing is keyed. Feet stay where they are put, the legs reach for them, the trunk hangs on them, tail, ears and belly swing after |
| Will | [DogMind](../godot/src/Core/Kathmandu/Animals/DogMind.cs), [CowMind](../godot/src/Core/Kathmandu/Animals/CowMind.cs) | Plans made of beats. What matters more breaks off what matters less |
| Way | [Stray](../godot/src/Core/Kathmandu/Traffic/Stray.cs) | Where it wanders, round vehicles, people, stalls and one another |
| Voice | [HerdVoices](../godot/src/Kathmandu/HerdVoices.cs), [sounds/animals](../godot/sounds/animals/CREDITS.md) | A sound for what the body does at that moment: a paw, a lick, a bark |
| Hand | [City.Petting](../godot/src/Kathmandu/City.Petting.cs) | Squat, reach and stroke, along the lie of the hair |

**The dog** starts from the skin of the [dm_control](https://github.com/google-deepmind/dm_control) dog (Apache 2.0, [notice](../godot/animals/LICENSE.md)), which was modelled on a real skeleton. [dog.py](../godot/tools/animals/dog.py) closes its mouth, gives it eyes, lids, teeth, claws and new bones. **The cow** is sculpted from nothing by [cow.py](../godot/tools/animals/cow.py), after the hill cattle of Nepal: hump, dewlap, hip bones that show.

| | Triangles, nearest to furthest | Coats |
|---|---:|---|
| Dog | 36,492 / 11,000 / 3,600 / 999 | sand, black and tan, pied, cream, brown, sable, brindle, magpie |
| Cow | 35,428 / 10,999 / 3,600 / 999 | six |

The nearest wear up to 16 layers of fur, thinning out until 16 m. Each animal has its own size, legs, girth, ears, tail and horns (`Looks`). A puppy or calf is no small grown one: its head is big, its muzzle short, its legs and paws thick (`Young`).

In each elbow, wrist, knee and hock sits a bone that turns half as far as the joint ([hide.py](../godot/tools/animals/hide.py) adds it): without one the skin over a leg folded right up falls into the joint. The skin between a dog's forelegs belongs to its breastbone.

A dog's shin is longer than its thigh. So whoever sits or lies must have its hocks behind its hips, or the knees go into the belly: `Rig.Limb` sees to that for every build. Look at a pup and at long legs too after changing a pose.

Build them in the environment of tools/fleet, with the dog's source beside it:

```sh
uv pip install --no-deps dm_control==1.0.54
.venv/bin/python build.py ../../animals     # in godot/tools/animals, about two minutes
```

`godot --headless --import` then takes in the coats. It also rewrites `sounds/**/*.import`: restore those.

## Look first

**The lab** has an empty street, starts in a second and takes a picture in three. Build with `-p:CheckBazaar=true`. [AnimalLab](../godot/tools/AnimalLab.cs) tells its steps.

```sh
EVEREST_LAB=/tmp/lab EVEREST_LAB_DO="dog:1 stance:Lie act:lickpaw play:2 shot:paw:1.4,.5,-1:0,.2,-.2:36" godot res://tools/animal-lab.tscn
```

`shade` puts out the sun. `low` prints the lowest points of its skin: whoever lies must touch the road and not sink into it.

**In the city**, with the same build:

```sh
EVEREST_KTM_HERD=/tmp/herd EVEREST_KTM_HERD_DO="hour:10 near:Dog:0:2.5:30 until:meets:20 use wait:2 who:2 shot:pet:own" godot --fixed-fps 60 res://scenes/kathmandu.tscn
```

| Step | What it does |
|---|---|
| `hour:10` | Goes on to that hour |
| `near:Cow:2:2.5:30` | Stands 2.5 m from the third nearest cow to Gaushala, 30° round from its nose. Also `puppy`, `calf`, `shy`, `DogLie`, `CowStand`, `DogSit`, `Dog/follows`. Keep 2 m from a cow |
| `see:Dog13` | Has to do with that one from here on, by the name `who` prints |
| `wait:3`, `until:drinks:60` | Seconds; until it is about that, and fails after 60 s |
| `walk:20:3`, `walk:20:3:run`, `face` | Turns 20° left and walks 3 s; turns to it |
| `to:1.2:10` | Walks up to it until 1.2 m from it, and fails after 10 s; not with `:or_not` after it |
| `use` | Presses E. Fails if that does anything else than the screen says |
| `study:3:120` | Leads it to the third study of the field journal, within 120 s, and stands so that both are in reach |
| `go:20`, `stop` | Turns and walks on until told to stop, while the film runs |
| `says:Pet`, `says:`, `page:Journal` | Fails unless the screen offers that, or nothing, or shows that page, and closes it |
| `is:petted`, `not:petted`, `off:2.5`, `hand:on:15`, `hand:off` | Fails unless it is so: what it is about, how far off it is, whether the hand lies on it to within 15 mm |
| `stroke` | Once settled on a dog, check a full stroke in first person. The brow and nose must stay on screen, and the palm must follow the coat within 8 mm until the lift. |
| `who:3` | Prints the three nearest, what they do and what they think of you, and how far the hand is off |
| `shot:name:own`, `shot:name:out` | A picture by the player's eyes, or from behind them |
| `shot:name:2,.8,-1:0,.4,0:40` | From 2 m to its side, .8 up, 1 behind; to a point on it; 40° wide |
| `film:name:4:30:own` | 4 s at 30 pictures a second, from the same places. With `:stay` after the 40 the camera stands still and turns after the animal |

The same steps give the same life, so find a moment with `--headless`, in seconds, then picture it. A run ends with `HERD PASS`, or with `HERD failed` and what was wrong.

## Checks

```sh
dotnet test godot/tests --filter FullyQualifiedName~Animals
```

They hold every animal to this: feet do not slide, nothing goes through the road, whoever lies down lies on it whatever its build, nothing jerks, the hand stays on the coat, a shy dog cannot be caught, a calf gets its milk, nobody walks through anybody. In the engine, CI goes up to a shy dog, a friendly one and a cow, and to a dog that stands where E does something else ([godot.yml](../.github/workflows/godot.yml)). The [traffic's own checks](kathmandu-traffic.md#checks) watch them among the vehicles.

## Traps

- A film shows what single pictures hide: watch a whole act.
- `--quality=high` at 1600×900 takes some 7 GB and 18 s a picture without a graphics card.
- An animal further off than its sound carries is moved less often. Whatever it does must also hold in steps of 0.2 s.
- The city's ambient light has one colour all round, so in the shade a body has no form of its own: `light_of` in `beast.gdshaderinc` darkens what faces the road. Look at every change with the lab's `shade` too, white coats first.
- Whatever swings (a cow's belly) must not also carry her: the settling on the road and the swing would feed each other.
- Try every pose on a calf and a pup as well. Their long or thick legs go into the road where a grown one's don't.
- A limb that finds room two ways may flip between them. Never let the trunk's height hang on a limb.
