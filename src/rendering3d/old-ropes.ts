import { Group, Vector3 } from "three";
import type { Material } from "three";

import type { Point } from "../physics";
import { FieldNoise } from "./field-noise";
import { RopeLine } from "./rope-line";
import { RopeStrand } from "./rope-strand";
import type { Trail } from "./trail";

/** What the old ropes read of the slope: the fixed lines and the ground's height. */
export interface OldRopeSlope {
  readonly ropes: readonly string[];
  rope(id: string): readonly Point[];
  readonly terrain: { height(x: number): number };
}

/**
 * The ropes of past seasons (#329): the Icefall's route moves a little each year and each year's
 * line is fixed anew, so beside the new line lie old ones, faded by the sun, half buried in the
 * snow and showing where it's blown off them, cut where a block fell. Only seen: nobody clips to
 * them. Laid once from the level's seed (`FieldNoise`), the same on every device, beside some of
 * the fixed lines and within the trodden trail, where the ground is the physics' line.
 */
export class OldRopes {
  /** The faded colours of old fixed lines: orange, red, yellow and blue gone pale in the sun. */
  private static readonly FADED = [0xc9a58c, 0xb99090, 0xcfc59a, 0x9fb2c2] as const;
  /** The share of the fixed lines an old one lies beside. */
  private static readonly SHARE = 0.55;
  /** How far apart its points are, and how far it's buried at the deepest, in metres. */
  private static readonly STEP = 0.4;
  private static readonly DEEPEST = 0.03;
  /** How far the ground may rise or fall from the line between a fixed line's anchors for an old
   * rope to lie beside it, and how long the fixed line is to be at least, in metres. */
  private static readonly ROUGH = 0.9;
  private static readonly SHORTEST = 4;

  readonly group = new Group();
  readonly triangles: number;

  constructor(slope: OldRopeSlope, trail: Trail, side: number, material: Material, seed: number) {
    const noise = new FieldNoise(seed + 329);
    let triangles = 0;
    for (const [index, id] of slope.ropes.entries()) {
      if (noise.corner(index, 0, 1) > OldRopes.SHARE) {
        continue;
      }
      const shape = slope.rope(id);
      const first = shape[0];
      const last = shape.at(-1);
      if (first === undefined || last === undefined) {
        continue;
      }
      // A stretch of the way between its anchors, cut off short at one end or both.
      const span = last.x - first.x;
      const from = first.x + span * 0.25 * noise.corner(index, 1, 2);
      const to = last.x - span * 0.25 * noise.corner(index, 2, 2);
      const count = Math.max(Math.floor(Math.abs(to - from) / OldRopes.STEP), 2);
      // Only over easy ground: never across a crevasse's gap or up a wall.
      const rough = Array.from(
        { length: count + 1 },
        (_, at) => from + ((to - from) * at) / count,
      ).some((x) => {
        const share = span === 0 ? 0 : (x - first.x) / span;
        const line = first.y + (last.y - first.y) * share;
        return Math.abs(slope.terrain.height(x) - line) > OldRopes.ROUGH;
      });
      if (rough || Math.abs(span) < OldRopes.SHORTEST) {
        continue;
      }
      // Beside the new line, on the trail's side of it or further out, and wandering.
      const off = (noise.corner(index, 3, 2) - 0.45) * 0.7;
      const points = Array.from({ length: count + 1 }, (_, at) => {
        const x = from + ((to - from) * at) / count;
        const wander = (noise.fractal(x * 0.35, index * 7.1, 2, 4) - 0.5) * 0.5;
        const across = Math.min(Math.max(side + off + wander, 0.15), 1.1);
        // Buried where the drift's over it, showing where it's blown off.
        const drift = noise.fractal(x * 0.5, index * 3.3, 2, 6);
        const under = Math.max(drift - 0.55, 0) * 3 * OldRopes.DEEPEST;
        const place = trail.place({ x, y: slope.terrain.height(x) }, across);
        return new Vector3(place.x, place.y + RopeLine.ON_THE_SNOW - under, place.z);
      });
      const colour = OldRopes.FADED[index % OldRopes.FADED.length] ?? OldRopes.FADED[0];
      const strand = new RopeStrand(points.length, RopeLine.RADIUS * 0.95, colour, material);
      strand.along(points);
      this.group.add(strand.mesh);
      triangles += strand.triangles;
    }
    this.triangles = triangles;
  }
}
