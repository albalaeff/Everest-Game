import {
  DataArrayTexture,
  LinearFilter,
  LinearMipmapLinearFilter,
  NoColorSpace,
  RepeatWrapping,
  RGBAFormat,
  UnsignedByteType,
  Vector4,
} from "three";

/**
 * The cloth that the climbers' figures are made of, seen close: four photoscanned fabrics from
 * Poly Haven (CC0; see `cloth/LICENSE.md`), each a tiling layer of one texture array. A down
 * suit's nylon, a ripstop's heavier threads raised every six millimetres; a softshell's twill; a
 * pack's cordura; a glove's leather. In each layer, red and green are the cloth's relief, the
 * sideways parts of its normal over the upright part, scaled up by `GAINS` so that eight bits
 * hold them; blue is how much lighter or darker than its mean the cloth is there, halved.
 * `FigureMaterial` lays them on a figure in its rest pose, at the size they were scanned
 * (`WIDTHS`), so that they move with the cloth.
 */
export class ClothMaps {
  /** The layers, in order. */
  static readonly LAYERS = ["nylon", "softshell", "cordura", "leather"] as const;
  /** A layer's width and height in texels; the file stacks the layers, the first at the top. */
  static readonly SIZE = 512;
  /** How many times each layer's relief was scaled up when it was packed. */
  static readonly GAINS: readonly number[] = [2.513, 3.002, 6.626, 2.728];
  /** How wide a piece of cloth each layer shows, in metres, as it was scanned. */
  static readonly WIDTHS: readonly number[] = [0.264, 0.254, 0.271, 0.4];
  private static readonly FILE = new URL("./cloth/cloth.jpg", import.meta.url).href;

  private constructor(readonly texture: DataArrayTexture) {}

  /** Each layer's gain, for a shader to take back out. */
  get gains(): Vector4 {
    const [nylon = 1, softshell = 1, cordura = 1, leather = 1] = ClothMaps.GAINS;
    return new Vector4(nylon, softshell, cordura, leather);
  }

  /** How many times each layer repeats in a metre. */
  get repeats(): Vector4 {
    const [nylon = 1, softshell = 1, cordura = 1, leather = 1] = ClothMaps.WIDTHS;
    return new Vector4(1 / nylon, 1 / softshell, 1 / cordura, 1 / leather);
  }

  /** The cloth, fetched and unpacked. */
  static async load(): Promise<ClothMaps> {
    const response = await fetch(ClothMaps.FILE);
    if (!response.ok) {
      throw new Error(`The cloth didn't load: ${response.status}`);
    }
    // Its numbers as they are: no colour management, no alpha folded in.
    const image = await createImageBitmap(await response.blob(), {
      colorSpaceConversion: "none",
      premultiplyAlpha: "none",
    });
    const canvas = new OffscreenCanvas(image.width, image.height);
    const context = canvas.getContext("2d", { willReadFrequently: true });
    if (context === null) {
      throw new Error("No canvas to unpack the cloth on");
    }
    context.drawImage(image, 0, 0);
    image.close();
    const { data, width, height } = context.getImageData(0, 0, canvas.width, canvas.height);
    return ClothMaps.fromPixels(data, width, height);
  }

  /** The layers from the file's pixels: red, green, blue and alpha, row by row from its top. */
  static fromPixels(
    pixels: Uint8Array<ArrayBuffer> | Uint8ClampedArray<ArrayBuffer>,
    width: number,
    height: number,
  ): ClothMaps {
    const { SIZE, LAYERS } = ClothMaps;
    if (width !== SIZE || height !== SIZE * LAYERS.length) {
      throw new RangeError(
        `The cloth is ${width} × ${height}, not ${SIZE} × ${SIZE * LAYERS.length}`,
      );
    }
    const data = new Uint8Array(pixels.buffer, pixels.byteOffset, pixels.byteLength);
    return new ClothMaps(ClothMaps.texture(data, SIZE));
  }

  /** Cloth with no relief and no shade of its own, for when the file can't be had. */
  static plain(): ClothMaps {
    return new ClothMaps(
      ClothMaps.texture(new Uint8Array(4 * ClothMaps.LAYERS.length).fill(128), 1),
    );
  }

  private static texture(data: Uint8Array<ArrayBuffer>, size: number): DataArrayTexture {
    const texture = new DataArrayTexture(data, size, size, ClothMaps.LAYERS.length);
    texture.format = RGBAFormat;
    texture.type = UnsignedByteType;
    texture.colorSpace = NoColorSpace;
    texture.wrapS = RepeatWrapping;
    texture.wrapT = RepeatWrapping;
    texture.magFilter = LinearFilter;
    texture.minFilter = LinearMipmapLinearFilter;
    texture.generateMipmaps = true;
    texture.anisotropy = 4;
    texture.needsUpdate = true;
    return texture;
  }
}
