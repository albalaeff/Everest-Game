import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import { LinearMipmapLinearFilter, RepeatWrapping } from "three";
import { describe, expect, it } from "vitest";

import { ClothMaps } from "./cloth-maps";

/** The cloth's file, as the game fetches it. */
function file(): Uint8Array {
  return readFileSync(fileURLToPath(new URL("./cloth/cloth.jpg", import.meta.url)));
}

/** A JPEG's frame: its size and how finely each of its colour components is sampled. */
function frame(jpeg: Uint8Array): { width: number; height: number; samplings: number[] } {
  let at = 2;
  while (at < jpeg.length) {
    const marker = jpeg[at + 1] ?? 0;
    const length = ((jpeg[at + 2] ?? 0) << 8) | (jpeg[at + 3] ?? 0);
    if (marker === 0xc0 || marker === 0xc2) {
      const height = ((jpeg[at + 5] ?? 0) << 8) | (jpeg[at + 6] ?? 0);
      const width = ((jpeg[at + 7] ?? 0) << 8) | (jpeg[at + 8] ?? 0);
      const components = jpeg[at + 9] ?? 0;
      const samplings = Array.from(
        { length: components },
        (_, index) => jpeg[at + 11 + 3 * index] ?? 0,
      );
      return { width, height, samplings };
    }
    at += 2 + length;
  }
  throw new Error("No frame in the JPEG");
}

describe("the climbers' cloth, scanned", () => {
  it("stacks a layer for each stuff, every colour sampled at every texel", () => {
    const jpeg = file();
    expect(jpeg[0]).toBe(0xff);
    expect(jpeg[1]).toBe(0xd8);
    const { width, height, samplings } = frame(jpeg);
    expect(width).toBe(ClothMaps.SIZE);
    expect(height).toBe(ClothMaps.SIZE * ClothMaps.LAYERS.length);
    // Red, green and blue hold numbers, not a picture's colours: none of them may be smeared.
    expect(samplings).toEqual([0x11, 0x11, 0x11]);
    expect(ClothMaps.GAINS).toHaveLength(ClothMaps.LAYERS.length);
    expect(ClothMaps.WIDTHS).toHaveLength(ClothMaps.LAYERS.length);
  });

  it("becomes a texture array that tiles and has its mipmaps made", () => {
    const { SIZE, LAYERS } = ClothMaps;
    const pixels = new Uint8ClampedArray(SIZE * SIZE * LAYERS.length * 4).fill(128);
    const cloth = ClothMaps.fromPixels(pixels, SIZE, SIZE * LAYERS.length);
    const { texture } = cloth;
    expect(texture.image.width).toBe(SIZE);
    expect(texture.image.height).toBe(SIZE);
    expect(texture.image.depth).toBe(LAYERS.length);
    expect(texture.wrapS).toBe(RepeatWrapping);
    expect(texture.wrapT).toBe(RepeatWrapping);
    expect(texture.minFilter).toBe(LinearMipmapLinearFilter);
    expect(texture.generateMipmaps).toBe(true);
    // A down suit's nylon repeats a little under four times a metre, as it was scanned.
    expect(cloth.repeats.x).toBeCloseTo(1 / 0.264, 3);
    expect(cloth.gains.toArray()).toEqual([...ClothMaps.GAINS]);
    expect(() => ClothMaps.fromPixels(pixels, SIZE, SIZE)).toThrow(RangeError);
  });

  it("has a plain stand-in, with no relief and no shade", () => {
    const { texture } = ClothMaps.plain();
    expect(texture.image.depth).toBe(ClothMaps.LAYERS.length);
    expect(Array.from(texture.image.data as Uint8Array).every((value) => value === 128)).toBe(true);
  });
});
