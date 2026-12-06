import { BufferAttribute, BufferGeometry, DynamicDrawUsage, Points, Vector3 } from "three";

import { SeededRandom } from "../simulation";
import type { SceneLight } from "./scene-light";
import { SnowGrainMaterial } from "./snow-grain-material";
import { SunShadows } from "./sun-shadows";
import type { Footfall } from "./underfoot";

/** A grain of snow in the air: where it is and how fast it goes, in the world; its seconds left
 * and all it had; how hard the air holds it back, a second; and the snow it falls back to. */
interface Grain {
  readonly at: Vector3;
  readonly speed: Vector3;
  left: number;
  flight: number;
  drag: number;
  floor: number;
}

/**
 * The snow a boot kicks up where it comes down (#352): a puff of grains thrown forward and out
 * and falling back, a few off the hard trail in the cold of the night and a spray of them off a
 * boot sunk deep in soft snow, as the snow's softness and the step's pace have it. Some are
 * powder the air holds up, some clots that drop. Drawn as specks of the snow's own light
 * (`SnowGrainMaterial`), all of them in a draw, only near the eye, where they show. The
 * picture's own, as the steps are, from its own seed: no rule, replay or room knows of them.
 */
export class KickedSnow {
  /** How many grains can be in the air at once, and how far from the eye a boot kicks any up, in
   * metres. */
  static readonly GRAINS = 240;
  private static readonly REACH = 24;
  /** How many grains a boot kicks up off hard snow, and how many more for each metre it sinks
   * in; how fast they're thrown, up and out, in metres a second; how long they fly, in seconds;
   * how big they are, in metres; how hard the air holds them back, a second, from a clot's to
   * powder's; and how much of a grain shows, flying. */
  private static readonly KICK = { hard: 2, deeper: 75 };
  private static readonly THROW = { up: [0.8, 2.2], out: [0.2, 0.9] } as const;
  private static readonly FLIGHT = [0.6, 1.6] as const;
  private static readonly SIZE = [0.008, 0.026] as const;
  private static readonly DRAG = [2, 12] as const;
  private static readonly SHOWN = 0.85;
  private static readonly GRAVITY = 9.81;

  readonly points: Points<BufferGeometry, SnowGrainMaterial>;
  private readonly grains: readonly Grain[];
  /** Each grain's point, and its size and how much of it shows, for the graphics card. */
  private readonly positions: BufferAttribute;
  private readonly looks: BufferAttribute;
  private readonly random: SeededRandom;
  private next = 0;
  private aloft = 0;

  constructor(light: SceneLight, seed: number) {
    this.random = SeededRandom.fromSeed(seed);
    this.grains = Array.from({ length: KickedSnow.GRAINS }, () => ({
      at: new Vector3(),
      speed: new Vector3(),
      left: 0,
      flight: 1,
      drag: 0,
      floor: 0,
    }));
    const geometry = new BufferGeometry();
    this.positions = new BufferAttribute(new Float32Array(KickedSnow.GRAINS * 3), 3);
    this.looks = new BufferAttribute(new Float32Array(KickedSnow.GRAINS * 2), 2);
    this.positions.setUsage(DynamicDrawUsage);
    this.looks.setUsage(DynamicDrawUsage);
    geometry.setAttribute("position", this.positions);
    geometry.setAttribute("aGrain", this.looks);
    this.points = new Points(geometry, new SnowGrainMaterial(light));
    // Wherever the boots are: never culled by where the grains first were, and casting no shadow.
    this.points.frustumCulled = false;
    this.points.layers.set(SunShadows.SKY);
  }

  /** How many grains are in the air. */
  get flying(): number {
    return this.aloft;
  }

  /** How many of the drawing's pixels a metre is, a metre from the eye. */
  set pixelsAMetre(pixels: number) {
    this.points.material.pixelsAMetre = pixels;
  }

  /** Kicks the snow up where a boot came down in it within sight of `eye`: how many grains. */
  kick(footfall: Footfall, eye: Vector3): number {
    const { at, footing, heading, sink, pace } = footfall;
    if (footing !== "snow" || eye.distanceTo(new Vector3(at.x, at.y, at.z)) > KickedSnow.REACH) {
      return 0;
    }
    const { hard, deeper } = KickedSnow.KICK;
    const count = Math.round((hard + deeper * sink) * (0.5 + 0.5 * pace));
    for (let thrown = 0; thrown < count; thrown += 1) {
      const grain = this.grains[this.next];
      if (grain !== undefined) {
        this.throw(grain, this.next, at, heading);
      }
      this.next = (this.next + 1) % KickedSnow.GRAINS;
    }
    this.aloft = this.grains.filter(({ left }) => left > 0).length;
    return count;
  }

  /** The grains `seconds` later: flown on, held back by the air, fallen, and gone when their
   * time is up or they're back on the snow. */
  update(seconds: number): void {
    const step = Math.min(seconds, 0.1);
    let aloft = 0;
    for (const [index, grain] of this.grains.entries()) {
      if (grain.left <= 0) {
        continue;
      }
      const held = Math.exp(-grain.drag * step);
      grain.speed.y -= KickedSnow.GRAVITY * step;
      grain.speed.multiplyScalar(held);
      grain.at.addScaledVector(grain.speed, step);
      grain.left = grain.at.y < grain.floor ? 0 : grain.left - step;
      // A grain fades as it settles, and is gone at once when it's back on the snow.
      const share = Math.max(grain.left, 0) / grain.flight;
      this.positions.setXYZ(index, grain.at.x, grain.at.y, grain.at.z);
      this.looks.setY(index, Math.min(share * 3, 1) * KickedSnow.SHOWN);
      if (grain.left > 0) {
        aloft += 1;
      }
    }
    this.aloft = aloft;
    this.positions.needsUpdate = true;
    this.looks.needsUpdate = true;
  }

  /** Throws `grain`, the `index`th, up out of the snow at `at`: forward, the way a boot pointing
   * at `heading` was driven, and out to a side. */
  private throw(grain: Grain, index: number, at: Footfall["at"], heading: number): void {
    const { THROW, FLIGHT, SIZE, DRAG, SHOWN } = KickedSnow;
    const turn = heading + (this.random.fraction() - 0.5) * Math.PI * 1.4;
    const out = this.draw(THROW.out);
    const x = -Math.sin(turn);
    const z = -Math.cos(turn);
    grain.at.set(at.x + x * 0.1, at.y + 0.02, at.z + z * 0.1);
    grain.speed.set(x * out, this.draw(THROW.up), z * out);
    grain.flight = this.draw(FLIGHT);
    grain.left = grain.flight;
    grain.drag = this.draw(DRAG);
    grain.floor = at.y - 0.05;
    this.positions.setXYZ(index, grain.at.x, grain.at.y, grain.at.z);
    this.looks.setXY(index, this.draw(SIZE), SHOWN);
  }

  /** A number drawn evenly between `low` and `high`. */
  private draw([low, high]: readonly [number, number]): number {
    return low + this.random.fraction() * (high - low);
  }
}
