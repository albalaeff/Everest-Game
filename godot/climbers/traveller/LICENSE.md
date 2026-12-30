# Kathmandu traveller

Approach is a player-only derivative of Microsoft Rocketbox Male_Adult_11 in [city](../city/). It shares the original skeleton layout, animation, hand textures and normal maps. The crowd still uses the original model.

The jacket and beard use new geometry and two albedo maps adapted from the corresponding m001 maps with OpenAI image generation. Surface 0 carries the outfit, surface 1 the face and beard, and surface 2 the bare hands. Keep the face on one surface for the first-person cutaway.

For the fitted outfit (#853), surface 0 was subdivided along shared edges and shaped in bind space. The pocket bellows, turned flaps, hand-warmer welts, back pleats, elbow patches and trouser gathers use the existing canvas pattern. The two chest snaps sit on the raised flaps. The second UV accessor reads XY in metres from the same 12-byte position records. Keep these coordinates and matching skin weights at the seams when re-exporting. The animation, face and hand data are unchanged.

MIT License

Copyright (c) 2020 Microsoft

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
