import {
  BufferAttribute,
  BufferGeometry,
  LinearMipmapLinearFilter,
  NoColorSpace,
  SRGBColorSpace,
  TextureLoader,
} from "three";
import type { Texture } from "three";
import { mergeGeometries } from "three/examples/jsm/utils/BufferGeometryUtils.js";

/**
 * What the climbers wear in 3D, near: a real down jacket and real mountain trousers, from Sketchfab
 * models under CC BY 4.0 (see `garments/LICENSE.md`), as a sculpt can't make cloth look like the
 * real thing. Each comes thinned, turned to face −z, stretched to the climbers' proportions and
 * put on the rest pose of their skeleton (`ClimberRig.REST`), every point with the bones it moves
 * with, so that the cloth bends with the body and its seams never open
 * (`.agent-runs/garments/fit.mjs`, #324). Both garments are one geometry; each point's role
 * (`ROLES`) says which cloth it is, and how open it is to the sky round it (`aOpen`) how much the
 * cloth's own folds, the pack and its straps shade it. The jacket's colour is the outfit's, its quilting's stitches
 * from its normal map; the trousers keep their own colour map, worn and patched, and their
 * creases' normal map. `GarmentMaterial` draws them.
 */
export class GarmentModels {
  /** What each point is, in the order of the file's role numbers: the jacket's shell, its
   * lining, its rib knit cuffs and hem, its zip's tape, the trousers, and the jacket's collar. */
  static readonly ROLES = ["shell", "lining", "rib", "zip", "trousers", "collar"] as const;
  private static readonly FILES = {
    mesh: new URL("./garments/garments.bin", import.meta.url).href,
    jacketRelief: new URL("./garments/jacket-normal.jpg", import.meta.url).href,
    trouserColour: new URL("./garments/trousers-colour.jpg", import.meta.url).href,
    trouserRelief: new URL("./garments/trousers-normal.jpg", import.meta.url).href,
  };
  /** The file's first four bytes: "GARM". */
  private static readonly MAGIC = 0x4d524147;

  private constructor(
    /** Both garments as one mesh in the rest pose, skinned. */
    readonly geometry: BufferGeometry,
    readonly jacketRelief: Texture,
    readonly trouserColour: Texture,
    readonly trouserRelief: Texture,
  ) {}

  /** How many triangles the garments draw. */
  get triangles(): number {
    return (this.geometry.index?.count ?? 0) / 3;
  }

  /** The garments, fetched. */
  static async load(): Promise<GarmentModels> {
    const { FILES } = GarmentModels;
    const response = await fetch(FILES.mesh);
    if (!response.ok) {
      throw new Error(`The garments didn't load: ${response.status}`);
    }
    const loader = new TextureLoader();
    const [buffer, jacketRelief, trouserColour, trouserRelief] = await Promise.all([
      response.arrayBuffer(),
      loader.loadAsync(FILES.jacketRelief),
      loader.loadAsync(FILES.trouserColour),
      loader.loadAsync(FILES.trouserRelief),
    ]);
    for (const texture of [jacketRelief, trouserColour, trouserRelief]) {
      // The models' texture places, as glTF has them: the image's first row at v = 0.
      texture.flipY = false;
      texture.colorSpace = texture === trouserColour ? SRGBColorSpace : NoColorSpace;
      texture.minFilter = LinearMipmapLinearFilter;
      texture.anisotropy = 4;
      texture.needsUpdate = true;
    }
    return new GarmentModels(
      GarmentModels.parse(buffer),
      jacketRelief,
      trouserColour,
      trouserRelief,
    );
  }

  /** The garments from their file, as one geometry: "GARM", the garments' count; each garment
   * its name (a byte for its length, then its letters), padded to four bytes; its points' and
   * corners' counts; the points' places, normals and texture places as floats; their four bones
   * and those bones' shares in 255ths, as bytes; their roles as bytes; how open each is to the
   * sky round it, as bytes (255 wide open); and the triangles' corners as 16-bit numbers; each
   * block padded to four bytes. */
  static parse(buffer: ArrayBuffer): BufferGeometry {
    const view = new DataView(buffer);
    if (view.getUint32(0, true) !== GarmentModels.MAGIC) {
      throw new Error("Not the garments' file");
    }
    const padded = (bytes: number): number => bytes + ((4 - (bytes % 4)) % 4);
    let offset = 8;
    const pieces: BufferGeometry[] = [];
    for (let garment = view.getUint32(4, true); garment > 0; garment -= 1) {
      offset += padded(1 + view.getUint8(offset));
      const points = view.getUint32(offset, true);
      const corners = view.getUint32(offset + 4, true);
      offset += 8;
      const take = <T>(make: (start: number) => T, bytes: number): T => {
        const made = make(offset);
        offset += padded(bytes);
        return made;
      };
      const positions = take(
        (at) => new Float32Array(buffer.slice(at, at + points * 12)),
        points * 12,
      );
      const normals = take(
        (at) => new Float32Array(buffer.slice(at, at + points * 12)),
        points * 12,
      );
      const places = take((at) => new Float32Array(buffer.slice(at, at + points * 8)), points * 8);
      const bones = take((at) => new Uint8Array(buffer.slice(at, at + points * 4)), points * 4);
      const shares = take((at) => new Uint8Array(buffer.slice(at, at + points * 4)), points * 4);
      const roles = take((at) => new Uint8Array(buffer.slice(at, at + points)), points);
      const open = take((at) => new Uint8Array(buffer.slice(at, at + points)), points);
      const indices = take(
        (at) => new Uint16Array(buffer.slice(at, at + corners * 2)),
        corners * 2,
      );
      const geometry = new BufferGeometry();
      geometry.setAttribute("position", new BufferAttribute(positions, 3));
      geometry.setAttribute("normal", new BufferAttribute(normals, 3));
      geometry.setAttribute("uv", new BufferAttribute(places, 2));
      geometry.setAttribute("skinIndex", new BufferAttribute(Uint16Array.from(bones), 4));
      geometry.setAttribute("skinWeight", new BufferAttribute(shares, 4, true));
      geometry.setAttribute("aRole", new BufferAttribute(Float32Array.from(roles), 1));
      geometry.setAttribute("aOpen", new BufferAttribute(open, 1, true));
      geometry.setIndex(new BufferAttribute(Uint32Array.from(indices), 1));
      pieces.push(geometry);
    }
    return mergeGeometries(pieces);
  }
}
