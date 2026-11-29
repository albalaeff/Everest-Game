import {
  Euler,
  Group,
  InstancedBufferAttribute,
  InstancedMesh,
  Matrix4,
  Mesh,
  Quaternion,
  Vector3,
} from "three";
import type { Material, Texture } from "three";

import type { TentSizes } from "../rendering/camp-signs";
import { BigDome } from "./big-dome";
import { CampTent } from "./camp-tent";
import { FlyMaterial } from "./fly-material";
import { GlowMaterial } from "./glow-material";
import { Models } from "./models";
import type { Model } from "./models";
import type { SceneLight } from "./scene-light";
import { TentCloth } from "./tent-cloth";
import type { TentForm } from "./tent-form";
import { TentKit } from "./tent-kit";
import type { KitState } from "./tent-kit";
import type { FarTent, Stood, TentPitch } from "./tent-pitch";

/** The tent the player is at this frame, as the way in and out has it: which, how far its door
 * is open, whether its inside shows, and what's in it. */
export interface AtTent {
  readonly camp: string;
  readonly index: number;
  readonly open: number;
  readonly insideShown: boolean;
  readonly kit: KitState;
}

/**
 * The camps in 3D (#314): each camp's own tents where the pitch stands them (`CampTent`), with
 * what's in them (`TentKit`); Base Camp's big dome; and the other expeditions' tents round both
 * camps, drawn many at once, a mesh for each team's colour, each saying whether it's lit inside
 * at night. A frame opens the door of the tent the player is at, shows its inside while they're in
 * it or at its door, lights its lantern, and lights every camp's tents through their flies at
 * night as the hour has it.
 */
export class Camps {
  /** How fine the other teams' tents are cut: they're seen from afar. */
  private static readonly FAR = { along: 26, across: 14 };
  /** How through a gold fly the light is, and the inner tent under it. */
  private static readonly THROUGH = { fly: 0.36, inner: 0.42, far: 0.3 };

  readonly group = new Group();
  readonly triangles: number;
  private readonly own: readonly { readonly tent: CampTent; readonly kit: TentKit }[];

  constructor(
    pitch: TentPitch,
    form: TentForm,
    sizes: TentSizes,
    light: SceneLight,
    folds: Texture,
    cloth: Material,
    metal: Material,
    /** How high the ground is at a point of the world. */
    ground: (x: number, z: number) => number,
    /** The models that loaded: the rocks round Base Camp's tents, the pack in each tent. */
    models: Models,
  ) {
    const tentCloth = new TentCloth(form);
    const poles = tentCloth.poleShade();
    const glow = new GlowMaterial(light, 1.6);
    const rocks = models.of(Models.ROCKS);
    const pack = models.model(Models.PACK.name);
    this.own = pitch.tents.map((pitched) => {
      const kit = new TentKit(
        form,
        { cloth, metal, glow },
        light,
        pitched.camp === "base-camp",
        pack,
      );
      const tent = new CampTent(
        pitched,
        form,
        tentCloth,
        {
          fly: new FlyMaterial(light, folds, { through: Camps.THROUGH.fly }),
          inner: new FlyMaterial(light, folds, {
            through: Camps.THROUGH.inner,
            underFly: true,
            poles,
            tub: { colour: TentCloth.TUB_GREY, height: TentCloth.TUB },
          }),
          cloth,
          metal,
        },
        ground,
        kit.group,
        rocks.length === 0,
      );
      this.group.add(tent.group);
      return { tent, kit };
    });
    // The tents' outsides, and one inside, the most: only the player's tent shows its inside.
    let triangles = this.own.reduce((sum, { tent }) => sum + tent.triangles.outside, 0);
    triangles += Math.max(0, ...this.own.map(({ tent }) => tent.triangles.inside));
    triangles += this.rocks(rocks);
    const dome = new BigDome(sizes.dome.width, sizes.dome.height);
    if (pitch.dome !== null) {
      const domeCloth = new FlyMaterial(light, folds, { through: Camps.THROUGH.far });
      domeCloth.lantern(1, dome.lamp);
      const placed = this.placed(pitch.dome);
      const domeMesh = new Mesh(dome.cloth(), domeCloth);
      const local = this.localGround(placed, ground, pitch.dome.at.y);
      const trim = new Mesh(dome.trim(local), cloth);
      placed.add(domeMesh, trim);
      this.group.add(placed);
      triangles += Camps.count(domeMesh) + Camps.count(trim);
    }
    triangles += this.others(pitch, tentCloth, dome, light, folds);
    this.triangles = triangles;
  }

  /** A camp's own tent, by which it is of its camp's. */
  tent(camp: string, index: number): CampTent | null {
    return (
      this.own.find(({ tent }) => tent.pitched.camp === camp && tent.pitched.index === index)
        ?.tent ?? null
    );
  }

  /** A frame, `seconds` into the picture: the tent the player is at, if any, its door and its
   * inside; every own tent lit through its fly at night unless its lantern's out, its fly on the
   * `gust`, 0 to 1. `pixels` is how many of the screen's pixels a metre is a metre from the eye. */
  update(seconds: number, at: AtTent | null, pixels: number, gust: number): void {
    for (const { tent, kit } of this.own) {
      const { camp, index } = tent.pitched;
      const here = at !== null && at.camp === camp && at.index === index;
      tent.update(here ? at.open : 0, here && !at.kit.lit ? 0 : 1, here && at.insideShown, gust);
      if (here) {
        kit.update(at.kit, seconds, pixels);
      }
    }
  }

  /** The stones by Base Camp's tents from photographs, each rock's model drawn as many times as
   * the stones it stands for: how many triangles they have. */
  private rocks(models: readonly Model[]): number {
    if (models.length === 0) {
      return 0;
    }
    const placed: Matrix4[][] = models.map(() => []);
    const world = new Vector3();
    for (const [index, { tent }] of this.own.entries()) {
      for (const [count, { at, size, turn }] of tent.stones.entries()) {
        const which = (index + count) % models.length;
        const model = models[which];
        if (model === undefined) {
          continue;
        }
        const longest = Math.max(model.size.x, model.size.z, 0.001);
        const scale = size / longest;
        tent.world(at, world);
        // Sat a little into the ground, as a stone on rubble is.
        world.y += (model.bottom - model.size.y * 0.18) * scale;
        placed[which]?.push(
          new Matrix4().compose(
            world.clone(),
            new Quaternion().setFromEuler(new Euler(0, turn + tent.pitched.heading, 0)),
            new Vector3(scale, scale * 0.9, scale),
          ),
        );
      }
    }
    let triangles = 0;
    for (const [which, model] of models.entries()) {
      const matrices = placed[which] ?? [];
      if (matrices.length === 0) {
        continue;
      }
      const mesh = new InstancedMesh(model.geometry, model.material, matrices.length);
      for (const [index, matrix] of matrices.entries()) {
        mesh.setMatrixAt(index, matrix);
      }
      mesh.instanceMatrix.needsUpdate = true;
      mesh.computeBoundingSphere();
      this.group.add(mesh);
      triangles += ((model.geometry.index?.count ?? 0) / 3) * matrices.length;
    }
    return triangles;
  }

  /** A group standing where a tent or a dome stands, turned its way. */
  private placed(stood: Stood): Group {
    const group = new Group();
    group.position.set(stood.at.x, stood.at.y, stood.at.z);
    group.rotation.set(0, stood.heading, 0);
    group.updateMatrixWorld(true);
    return group;
  }

  /** How high the ground is at a point of a group's own frame, over its own ground. */
  private localGround(
    group: Group,
    ground: (x: number, z: number) => number,
    base: number,
  ): (x: number, z: number) => number {
    const point = new Vector3();
    return (x, z) => {
      point.set(x, 0, z).applyMatrix4(group.matrixWorld);
      return ground(point.x, point.z) - base;
    };
  }

  /** The other expeditions' tents, a mesh for each colour drawn as many times as there are
   * tents of it, and their mess domes: how many triangles they have. */
  private others(
    pitch: TentPitch,
    cloth: TentCloth,
    dome: BigDome,
    light: SceneLight,
    folds: Texture,
  ): number {
    const material = new FlyMaterial(light, folds, { through: Camps.THROUGH.far, glowEach: true });
    material.lantern(1, new Vector3(0, 0.6, -2));
    const domeMaterial = new FlyMaterial(light, folds, {
      through: Camps.THROUGH.far,
      glowEach: true,
    });
    domeMaterial.lantern(1, dome.lamp);
    let triangles = 0;
    const byColour = new Map<string, FarTent[]>();
    for (const tent of pitch.far) {
      const key = tent.big ? "dome" : String(tent.colour);
      byColour.set(key, [...(byColour.get(key) ?? []), tent]);
    }
    const turn = new Quaternion();
    const up = new Vector3(0, 1, 0);
    const one = new Vector3(1, 1, 1);
    for (const [key, tents] of byColour) {
      const geometry = key === "dome" ? dome.cloth() : cloth.fly(Camps.FAR, false, Number(key));
      const glows = new Float32Array(tents.length);
      const mesh = new InstancedMesh(
        geometry,
        key === "dome" ? domeMaterial : material,
        tents.length,
      );
      for (const [index, tent] of tents.entries()) {
        const matrix = new Matrix4().compose(
          new Vector3(tent.at.x, tent.at.y, tent.at.z),
          turn.setFromAxisAngle(up, tent.heading),
          one,
        );
        mesh.setMatrixAt(index, matrix);
        glows[index] = tent.lit ? 1 : 0;
      }
      geometry.setAttribute("aGlow", new InstancedBufferAttribute(glows, 1));
      mesh.instanceMatrix.needsUpdate = true;
      mesh.computeBoundingSphere();
      this.group.add(mesh);
      triangles += ((geometry.index?.count ?? 0) / 3) * tents.length;
    }
    return triangles;
  }

  private static count(mesh: Mesh): number {
    return (mesh.geometry.index?.count ?? 0) / 3;
  }
}
