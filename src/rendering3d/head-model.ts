import {
  BufferAttribute,
  BufferGeometry,
  Matrix4,
  NoColorSpace,
  Quaternion,
  SRGBColorSpace,
  TextureLoader,
  Vector3,
} from "three";
import type { Texture } from "three";

import { ClimberRig } from "./climber-rig";
import type { Point } from "./sculpt";

/** What a head's helmet and glasses are fitted by, in the head bone's own frame (metres, the face
 * towards −z): where the left eye's centre is, the right's being its mirror, and the box the head
 * fills. */
export interface HeadFit {
  readonly eyes: Point;
  readonly min: Point;
  readonly max: Point;
}

/** A head's files: its mesh, and its skin's colour, normal and specular maps. */
interface HeadFiles {
  readonly mesh: string;
  readonly color: string;
  readonly normal: string;
  readonly specular: string;
}

/**
 * A climber's head and face: a real one, cut from the Microsoft Rocketbox avatars (MIT; see
 * `heads/LICENSE.md`), as a sculpt can't make a face that looks like a person's. Its mesh comes
 * already turned into the head bone's frame, each point weighted to the head, the neck and the
 * chest as the avatar's own were (`.bin`); its skin is the avatar's colour, normal and specular
 * maps. Fetched when the level loads, put on the skeleton's rest pose, and drawn with a figure's
 * own bones (`ClimberFigure`) under the helmet and the glasses that the sculpt fits to it.
 */
export class HeadModel {
  /** Pemba's head, and the other climbers'. */
  static readonly PEMBA = "male-adult-10";
  static readonly CLIMBER = "male-adult-05";
  /** Each head's measures, as the files were cut (`.agent-runs/heads/cut.mjs`, #324). */
  static readonly FITS: Readonly<Record<string, HeadFit>> = {
    "male-adult-10": {
      eyes: [-0.0319, 0.099, -0.0859],
      min: [-0.1018, -0.0874, -0.1322],
      max: [0.1056, 0.2351, 0.1261],
    },
    "male-adult-05": {
      eyes: [-0.0319, 0.099, -0.0859],
      min: [-0.0957, -0.0978, -0.1387],
      max: [0.0957, 0.2082, 0.098],
    },
  };
  private static readonly FILES: Readonly<Record<string, HeadFiles>> = {
    "male-adult-10": {
      mesh: new URL("./heads/male-adult-10.bin", import.meta.url).href,
      color: new URL("./heads/male-adult-10-color.jpg", import.meta.url).href,
      normal: new URL("./heads/male-adult-10-normal.jpg", import.meta.url).href,
      specular: new URL("./heads/male-adult-10-specular.jpg", import.meta.url).href,
    },
    "male-adult-05": {
      mesh: new URL("./heads/male-adult-05.bin", import.meta.url).href,
      color: new URL("./heads/male-adult-05-color.jpg", import.meta.url).href,
      normal: new URL("./heads/male-adult-05-normal.jpg", import.meta.url).href,
      specular: new URL("./heads/male-adult-05-specular.jpg", import.meta.url).href,
    },
  };
  /** The binary's first four bytes: "HEAD". */
  private static readonly MAGIC = 0x44414548;

  private constructor(
    readonly name: string,
    readonly geometry: BufferGeometry,
    readonly color: Texture,
    readonly normal: Texture,
    readonly specular: Texture,
  ) {}

  /** What its helmet and glasses are fitted by. */
  get fit(): HeadFit {
    const fit = HeadModel.FITS[this.name];
    if (fit === undefined) {
      throw new RangeError(`No head ${this.name}`);
    }
    return fit;
  }

  /** The head called `name`, its mesh and its skin fetched. */
  static async load(name: string): Promise<HeadModel> {
    const files = HeadModel.FILES[name];
    if (files === undefined) {
      throw new RangeError(`No head ${name}`);
    }
    const loader = new TextureLoader();
    const texture = async (url: string, colour: boolean): Promise<Texture> => {
      const loaded = await loader.loadAsync(url);
      loaded.colorSpace = colour ? SRGBColorSpace : NoColorSpace;
      loaded.anisotropy = 4;
      return loaded;
    };
    const [buffer, color, normal, specular] = await Promise.all([
      fetch(files.mesh).then(async (response) => {
        if (!response.ok) {
          throw new Error(`The head ${name} didn't load: ${response.status}`);
        }
        return response.arrayBuffer();
      }),
      texture(files.color, true),
      texture(files.normal, false),
      texture(files.specular, false),
    ]);
    return new HeadModel(name, HeadModel.parse(buffer), color, normal, specular);
  }

  /** A head's mesh from its binary (magic, counts; positions, normals and texture places as
   * floats; the head's, the neck's and the chest's shares of each point as bytes; the triangles'
   * corners), put on the skeleton's rest pose. */
  static parse(buffer: ArrayBuffer): BufferGeometry {
    const view = new DataView(buffer);
    if (view.getUint32(0, true) !== HeadModel.MAGIC) {
      throw new Error("Not a head's mesh");
    }
    const count = view.getUint32(4, true);
    const corners = view.getUint32(8, true);
    let offset = 12;
    const floats = (length: number): Float32Array => {
      const array = new Float32Array(buffer.slice(offset, offset + length * 4));
      offset += length * 4;
      return array;
    };
    const positions = floats(count * 3);
    const normals = floats(count * 3);
    const places = floats(count * 2);
    const shares = new Uint8Array(buffer.slice(offset, offset + count * 4));
    offset += count * 4;
    const indices = new Uint16Array(buffer.slice(offset, offset + corners * 2));
    const { head, neck, chest } = ClimberRig.BONES;
    const bones = new Uint16Array(count * 4);
    const weights = new Float32Array(count * 4);
    for (let point = 0; point < count; point += 1) {
      const onHead = shares[4 * point] ?? 255;
      const onNeck = shares[4 * point + 1] ?? 0;
      const onChest = shares[4 * point + 2] ?? 0;
      const total = onHead + onNeck + onChest || 1;
      bones.set([head, neck, chest, 0], 4 * point);
      weights.set([onHead / total, onNeck / total, onChest / total, 0], 4 * point);
    }
    const geometry = new BufferGeometry();
    geometry.setAttribute("position", new BufferAttribute(positions, 3));
    geometry.setAttribute("normal", new BufferAttribute(normals, 3));
    geometry.setAttribute("uv", new BufferAttribute(places, 2));
    geometry.setAttribute("skinIndex", new BufferAttribute(bones, 4));
    geometry.setAttribute("skinWeight", new BufferAttribute(weights, 4));
    geometry.setIndex(new BufferAttribute(indices, 1));
    const rest = ClimberRig.rest();
    geometry.applyMatrix4(
      new Matrix4().compose(
        rest.places[head] ?? new Vector3(),
        rest.turns[head] ?? new Quaternion(),
        new Vector3(1, 1, 1),
      ),
    );
    geometry.computeTangents();
    return geometry;
  }
}
