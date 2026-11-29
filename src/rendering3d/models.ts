import { DataTexture, Mesh, RGBAFormat, SkinnedMesh, SRGBColorSpace, Vector3 } from "three";
import type { Bone, BufferGeometry, MeshStandardMaterial, Texture } from "three";
import { GLTFLoader } from "three/examples/jsm/loaders/GLTFLoader.js";

import type { HandBone } from "./hand-rig";
import { ModelMaterial } from "./model-material";
import type { SceneLight } from "./scene-light";

/** A model of the game's, made elsewhere and loaded with it: its file under `models/`, how its
 * colour is tinted, how deep its relief is and how much of its metal it keeps. Each file's maker
 * and licence are in `public/models/CREDITS.md`. */
export interface ModelFile {
  readonly name: string;
  readonly file: string;
  readonly tint?: number;
  readonly relief?: number;
  readonly metal?: number;
  readonly grey?: number;
}

/** A model as the picture draws it: its mesh's shape, in metres, and its material. */
export interface Model {
  readonly geometry: BufferGeometry;
  readonly material: ModelMaterial;
  /** How big it is each way, in its own metres, and how far its lowest point is under its
   * origin. */
  readonly size: { readonly x: number; readonly y: number; readonly z: number };
  readonly bottom: number;
  /** Its skeleton, if it has one: each bone's name, its parent's place in the list and its
   * joint, in the model's metres, in the order its points' bone weights name them. */
  readonly bones?: readonly HandBone[];
}

/**
 * The models the 3D picture loads (#314): photoscanned rocks from Poly Haven and pieces of gear,
 * as glTF files shrunk for the game (README → The game in 3D), each lit by the scene's one light
 * (`ModelMaterial`). What doesn't load is left out, and the picture draws what it would have
 * stood for in code instead: the game never waits on a file it can do without.
 */
export class Models {
  /** The rocks round Base Camp's tents. */
  static readonly ROCKS: readonly ModelFile[] = [
    { name: "rock-07", file: "rocks/rock_07.glb", tint: 0xc9c6c2, grey: 0.75 },
    { name: "rock-09", file: "rocks/rock_09.glb", tint: 0xc2bfbb, grey: 0.7 },
    { name: "stone-01", file: "rocks/stone_01.glb", tint: 0xbdbab6, grey: 0.6 },
  ];
  /** The pack in the camps' tents (#334): a modelled 65 L expedition pack, its blue dyed the
   * player's pack's colour and its maker's print taken off, in metres, standing on its origin, its
   * front towards +z. */
  static readonly PACK: ModelFile = { name: "pack", file: "gear/pack.glb" };
  /** The climber's hand in its liner glove (#342): a scanned right hand and its wrist, rigged,
   * in metres from the wrist's joint, its fingers up `y`, its palm facing `z`, its thumb towards
   * `x` (`HandRig`). */
  static readonly HAND: ModelFile = { name: "hand", file: "gear/hand.glb" };
  /** The second ice tool in a climber's hand (#344): a modelled technical tool, in metres, its
   * spike's point at its origin, its shaft up and its pick out along +x. */
  static readonly TOOL: ModelFile = { name: "ice-tool", file: "gear/ice-tool.glb" };
  /** How long the picture waits for its models before it opens without them, in milliseconds. */
  private static readonly PATIENCE = 8000;

  private constructor(private readonly loaded: ReadonlyMap<string, Model>) {}

  /** Loads the files named, from `base`, lit by `light`: those that load, within the picture's
   * patience. */
  static async load(base: string, files: readonly ModelFile[], light: SceneLight): Promise<Models> {
    const loader = new GLTFLoader();
    const fallbacks = Models.fallbacks();
    const one = async (file: ModelFile): Promise<[string, Model] | null> => {
      try {
        const gltf = await loader.loadAsync(`${base}models/${file.file}`);
        let found: Mesh | null = null;
        gltf.scene.traverse((object) => {
          if (found === null && object instanceof Mesh) {
            found = object;
          }
        });
        const mesh = found as Mesh | null;
        if (mesh === null) {
          return null;
        }
        gltf.scene.updateMatrixWorld(true);
        const geometry = mesh.geometry.clone().applyMatrix4(mesh.matrixWorld);
        geometry.computeBoundingBox();
        const box = geometry.boundingBox;
        const own = mesh.material as MeshStandardMaterial;
        const material = new ModelMaterial(
          light,
          {
            map: own.map ?? fallbacks.map,
            normalMap: own.normalMap ?? null,
            arm: own.roughnessMap ?? own.metalnessMap ?? fallbacks.arm,
          },
          file.tint,
          file.relief,
          file.metal,
          file.grey,
        );
        return [
          file.name,
          {
            geometry,
            material,
            size: {
              x: (box?.max.x ?? 0) - (box?.min.x ?? 0),
              y: (box?.max.y ?? 0) - (box?.min.y ?? 0),
              z: (box?.max.z ?? 0) - (box?.min.z ?? 0),
            },
            bottom: -(box?.min.y ?? 0),
            ...(mesh instanceof SkinnedMesh ? { bones: Models.bones(mesh.skeleton.bones) } : {}),
          },
        ];
      } catch {
        return null;
      }
    };
    const waiting = new Promise<null>((resolve) => {
      setTimeout(() => {
        resolve(null);
      }, Models.PATIENCE);
    });
    const all = await Promise.race([Promise.all(files.map(one)), waiting]);
    return new Models(new Map((all ?? []).filter((entry) => entry !== null)));
  }

  /** None at all: the picture draws everything in code. */
  static none(): Models {
    return new Models(new Map());
  }

  /** A model by its name, if it loaded. */
  model(name: string): Model | null {
    return this.loaded.get(name) ?? null;
  }

  /** The models of a set that loaded. */
  of(files: readonly ModelFile[]): readonly Model[] {
    return files.map(({ name }) => this.loaded.get(name)).filter((model) => model !== undefined);
  }

  /** A skeleton's bones as the model's own: their names, parents and joints where they rest. */
  private static bones(bones: readonly Bone[]): HandBone[] {
    return bones.map((bone) => ({
      name: bone.name,
      parent: bones.findIndex((each) => each === bone.parent),
      joint: bone.getWorldPosition(new Vector3()),
    }));
  }

  /** What stands in for a texture a model lacks: white, and fully rough with no metal. */
  private static fallbacks(): { readonly map: Texture; readonly arm: Texture } {
    const pixel = (r: number, g: number, b: number): DataTexture => {
      const texture = new DataTexture(new Uint8Array([r, g, b, 255]), 1, 1, RGBAFormat);
      texture.needsUpdate = true;
      return texture;
    };
    const map = pixel(255, 255, 255);
    map.colorSpace = SRGBColorSpace;
    return { map, arm: pixel(255, 230, 0) };
  }
}
