# Textures

The scanned surfaces of the Godot test (#393). All are CC0 (public domain): no attribution is
required, and they're credited here anyway. Each set is the source's 1K or 2K JPG maps, resized to
1024 px where larger: albedo (colour), normal (OpenGL, green up) and roughness.

| Set | Drawn as | Source |
| --- | --- | --- |
| `snow_stamped_*` | the glacier's snow and the trail's | [Snow 006](https://ambientcg.com/view?id=Snow006), ambientCG |
| `snow_ripples_*` | wind-rippled snow in patches | [Snow 008 A](https://ambientcg.com/view?id=Snow008A), ambientCG |
| `ice_*` | bare ice, the seracs and the crevasses' walls | [Ice 004](https://ambientcg.com/view?id=Ice004), ambientCG |
| `rock_*` | bedrock where the valley's walls come down | [Rock 035](https://ambientcg.com/view?id=Rock035), ambientCG |
| `rubble_*` | the moraine at Base Camp | [Rocks Ground 09](https://polyhaven.com/a/rocks_ground_09), Poly Haven |
| `cliff_*` | the valley's walls and the peaks | [Dark Rock 02](https://polyhaven.com/a/dark_rock_02), Poly Haven |

None has footprints in it: the prints down the trail are pressed into the snow as the game runs
(`src/Core/PrintMap.cs`, read by `shaders/ground.gdshader`).
