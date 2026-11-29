import { BufferAttribute, BufferGeometry } from "three";

/** A part of a piece of gear: what it is to the outfit (`role`: the helmet's shell, a crampon's
 * steel), and its mesh. */
export interface GearPart {
  readonly role: string;
  readonly geometry: BufferGeometry;
}

/**
 * The climbers' real gear: a helmet, ski goggles, a crampon, a boot and an ice axe, from Sketchfab models
 * under CC BY (see `gear/LICENSE.md`), as a sculpt can't make them look like the real thing.
 * Each comes thinned to a game's share of triangles and turned into the frame of the bone it is
 * worn on (`.agent-runs/gear/pack.mjs`, #324): the helmet's origin at the top of its cradle, the
 * goggles' at the front of their lens, the crampon's, the boot's and the axe's where the foot and
 * the pack carry them. The pack (#334) is the tent's pack's model in its own file
 * (`.agent-runs/pack/climber.mjs`), in metres, standing on its origin, its front towards +z, its
 * shoulder straps and hip belt left to the jacket. Its parts are plain meshes, the boot's and the
 * pack's points each with the colour their model had there, the pack's bag as a brightness the
 * outfit's colour is dyed by; `ClimberBody` gives each part the outfit's look for its role, fits
 * the helmet and goggles to the head and hangs them on the skeleton.
 */
export class GearModels {
  /** The pieces in the files. */
  static readonly PIECES = ["helmet", "goggles", "crampon", "boot", "axe", "pack"] as const;
  private static readonly FILE = new URL("./gear/gear.bin", import.meta.url).href;
  /** The pack (#334), a file of its own in the same form: the tent's pack's model, cut down for
   * a climber's back. */
  private static readonly PACK = new URL("./gear/pack.bin", import.meta.url).href;
  /** The file's first four bytes: "GEAR". */
  private static readonly MAGIC = 0x52414547;

  private constructor(private readonly pieces: ReadonlyMap<string, readonly GearPart[]>) {}

  /** A piece's parts. */
  piece(name: (typeof GearModels.PIECES)[number]): readonly GearPart[] {
    const parts = this.pieces.get(name);
    if (parts === undefined) {
      throw new RangeError(`No ${name} among the gear`);
    }
    return parts;
  }

  /** The gear, fetched: its files' pieces together. */
  static async load(): Promise<GearModels> {
    const files = await Promise.all(
      [GearModels.FILE, GearModels.PACK].map(async (file) => {
        const response = await fetch(file);
        if (!response.ok) {
          throw new Error(`The gear didn't load: ${response.status}`);
        }
        return GearModels.parse(await response.arrayBuffer());
      }),
    );
    return GearModels.together(files);
  }

  /** The pieces of several files as one gear. */
  static together(files: readonly GearModels[]): GearModels {
    return new GearModels(new Map(files.flatMap((file) => [...file.pieces])));
  }

  /** The gear from its file: "GEAR", the pieces' count; each piece its name and its parts'
   * count; each part its role, what else its points carry (1: texture places, 2: colours), its
   * points' and corners' counts, the points' places and normals as floats, their texture places
   * as floats and their colours as bytes if they have them, and the triangles' corners as
   * 16-bit numbers, the colours and the corners each padded to four bytes. */
  static parse(buffer: ArrayBuffer): GearModels {
    const view = new DataView(buffer);
    if (view.getUint32(0, true) !== GearModels.MAGIC) {
      throw new Error("Not the gear's file");
    }
    let offset = 8;
    const text = (): string => {
      const length = view.getUint8(offset);
      const value = String.fromCharCode(...new Uint8Array(buffer, offset + 1, length));
      offset += 1 + length;
      return value;
    };
    const pieces = new Map<string, GearPart[]>();
    for (let piece = view.getUint32(4, true); piece > 0; piece -= 1) {
      const name = text();
      const parts: GearPart[] = [];
      for (let part = view.getUint8(offset++); part > 0; part -= 1) {
        const role = text();
        const carries = view.getUint8(offset++);
        const points = view.getUint32(offset, true);
        const corners = view.getUint32(offset + 4, true);
        offset += 8;
        const positions = new Float32Array(buffer.slice(offset, offset + points * 12));
        offset += points * 12;
        const normals = new Float32Array(buffer.slice(offset, offset + points * 12));
        offset += points * 12;
        let places: Float32Array | null = null;
        if ((carries & 1) !== 0) {
          places = new Float32Array(buffer.slice(offset, offset + points * 8));
          offset += points * 8;
        }
        let colours: Uint8Array | null = null;
        if ((carries & 2) !== 0) {
          colours = new Uint8Array(buffer.slice(offset, offset + points * 3));
          offset += points * 3 + ((4 - ((points * 3) % 4)) % 4);
        }
        const indices = new Uint16Array(buffer.slice(offset, offset + corners * 2));
        offset += corners * 2 + ((4 - ((corners * 2) % 4)) % 4);
        const geometry = new BufferGeometry();
        geometry.setAttribute("position", new BufferAttribute(positions, 3));
        geometry.setAttribute("normal", new BufferAttribute(normals, 3));
        if (places !== null) {
          geometry.setAttribute("uv", new BufferAttribute(places, 2));
        }
        if (colours !== null) {
          geometry.setAttribute("color", new BufferAttribute(colours, 3, true));
        }
        geometry.setIndex(new BufferAttribute(indices, 1));
        parts.push({ role, geometry });
      }
      pieces.set(name, parts);
    }
    return new GearModels(pieces);
  }
}
