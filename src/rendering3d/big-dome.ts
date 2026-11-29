import { BufferAttribute, BufferGeometry, Color, Vector3 } from "three";

import { Palette } from "../rendering/palette";
import { Solid } from "./solid";
import { TentCloth } from "./tent-cloth";

/**
 * A big dome in 3D (#314), the 2D picture's: Base Camp's mess tent, which a climber stands up in,
 * and other teams' like it. Its middle on the ground at the origin, its door to +z: a dome as
 * wide and as high as the knowledge base has it, the 2D side view's outline turned round, in gold
 * panels between seams, with a grey door, two windows, a stove's chimney through its top and four
 * guy lines out to rocks. Pure geometry: its cloth (`FlyMaterial`) and its trim are drawn by the
 * camps.
 */
export class BigDome {
  /** How finely it's cut: so many steps round it, and up it. */
  private static readonly ROUND = 48;
  private static readonly UP = 16;
  /** Its door: how far round it reaches each side of the middle, in radians, and how high. */
  private static readonly DOOR = { half: 0.42, high: 1.52 };
  /** Its windows: how far round from the door, how high up as shares of the dome, and their
   * radius in metres. */
  private static readonly WINDOWS = [
    { round: 1.15, up: 0.52 },
    { round: -1.15, up: 0.52 },
  ];
  private static readonly WINDOW = 0.17;

  constructor(
    private readonly width: number,
    private readonly height: number,
  ) {}

  /** How high the dome stands: its cloth over its poles. */
  get tall(): number {
    return this.height + 0.06;
  }

  /** Where its lantern hangs, in its own frame. */
  get lamp(): Vector3 {
    return new Vector3(0, this.tall * 0.62, 0);
  }

  /** A point of the dome: `round` radians round from its door, `up` of the way from its foot to
   * its top. */
  at(round: number, up: number): Vector3 {
    const angle = (up * Math.PI) / 2;
    const radius = (this.width / 2) * Math.cos(angle);
    return new Vector3(
      radius * Math.sin(round),
      this.tall * Math.pow(Math.sin(angle), 0.86),
      radius * Math.cos(round),
    );
  }

  /** Its cloth, gold, the door grey and the windows dark, the valance along its foot. */
  cloth(colour: number = Palette.TENT): BufferGeometry {
    const { ROUND, UP } = BigDome;
    const count = (ROUND + 1) * (UP + 1);
    const positions = new Float32Array(count * 3);
    const colours = new Float32Array(count * 3);
    const gold = new Color(colour);
    const grey = new Color(Palette.TENT_PORCH);
    const dark = new Color(Palette.TENT_INSIDE);
    const valance = new Color(Palette.TENT_VALANCE);
    const paint = new Color();
    for (let i = 0; i <= ROUND; i += 1) {
      const round = (i / ROUND) * 2 * Math.PI - Math.PI;
      for (let j = 0; j <= UP; j += 1) {
        const up = j / UP;
        const point = this.at(round, up);
        paint.copy(gold);
        const { half, high } = BigDome.DOOR;
        const across = round / half;
        if (Math.abs(across) < 1 && point.y < high * Math.sqrt(1 - across * across)) {
          paint.copy(grey);
        }
        for (const window of BigDome.WINDOWS) {
          const centre = this.at(window.round, window.up);
          if (point.distanceTo(centre) < BigDome.WINDOW) {
            paint.copy(dark);
          }
        }
        if (point.y < 0.07) {
          paint.copy(valance);
        }
        const index = 3 * (i * (UP + 1) + j);
        positions.set([point.x, point.y, point.z], index);
        colours.set([paint.r, paint.g, paint.b], index);
      }
    }
    const indices: number[] = [];
    for (let i = 0; i < ROUND; i += 1) {
      for (let j = 0; j < UP; j += 1) {
        const a = i * (UP + 1) + j;
        const b = a + UP + 1;
        indices.push(a, b, a + 1, a + 1, b, b + 1);
      }
    }
    const geometry = new BufferGeometry();
    geometry.setAttribute("position", new BufferAttribute(positions, 3));
    geometry.setAttribute("aColor", new BufferAttribute(colours, 3));
    geometry.setIndex(indices);
    geometry.computeVertexNormals();
    return geometry;
  }

  /** Its trim: the seams of its panels, lines of longitude meeting at the top and two rings
   * round it, the zip round its door, the chimney, and its guy lines out to their rocks. */
  trim(ground: (x: number, z: number) => number): BufferGeometry {
    const solid = new Solid();
    for (let seam = 0; seam < 8; seam += 1) {
      const round = (seam / 8) * 2 * Math.PI + Math.PI / 8;
      const line = Array.from({ length: 13 }, (_, step) => this.lifted(round, step / 12));
      solid.piece(TentCloth.tube(line, 0.012, 24), Palette.TENT_SEAM);
    }
    for (const up of [0.42, 0.74]) {
      const ring = Array.from({ length: 49 }, (_, step) =>
        this.lifted((step / 48) * 2 * Math.PI, up),
      );
      solid.piece(TentCloth.tube(ring, 0.01, 72), Palette.TENT_SEAM);
    }
    const { half, high } = BigDome.DOOR;
    const zip = Array.from({ length: 17 }, (_, step) => {
      const across = -1 + step / 8;
      const y = high * 0.97 * Math.sqrt(Math.max(1 - across * across, 0));
      return this.at(across * half * 0.96, this.upAt(y)).multiplyScalar(1.012);
    });
    solid.piece(TentCloth.tube(zip, 0.008, 32), Palette.TENT_ZIP);
    solid
      .tube(
        Palette.TENT_PORCH_SHADE,
        { at: [0, this.tall + 0.06, -0.05], size: [0.13, 0.2, 0.13] },
        1,
        12,
      )
      .tube(Palette.STEEL, { at: [0, this.tall + 0.3, -0.05], size: [0.1, 0.36, 0.1] }, 1, 12)
      .tube(0x2a2d33, { at: [0, this.tall + 0.5, -0.05], size: [0.18, 0.03, 0.18] }, 0.6, 12);
    for (const round of [Math.PI / 4, (3 * Math.PI) / 4, (5 * Math.PI) / 4, (7 * Math.PI) / 4]) {
      const from = this.lifted(round, 0.58);
      const out = this.width / 2 + 1.1;
      const peg = new Vector3(out * Math.sin(round), 0, out * Math.cos(round));
      peg.y = ground(peg.x, peg.z) + 0.1;
      solid
        .piece(TentCloth.tube([from, from.clone().lerp(peg, 0.5), peg], 0.003, 6), Palette.GUY_LINE)
        .ball(Palette.ROCK, { at: [peg.x, peg.y - 0.05, peg.z], size: [0.22, 0.13, 0.18] }, 7);
    }
    return solid.build();
  }

  /** A point of the dome a little out of its cloth, for what's sewn on it. */
  private lifted(round: number, up: number): Vector3 {
    const point = this.at(round, up);
    const out = new Vector3(point.x, point.y - this.tall * 0.2, point.z).normalize();
    return point.addScaledVector(out, 0.01);
  }

  /** How far up the dome a height is, as a share of the way from its foot to its top. */
  private upAt(y: number): number {
    const share = Math.min(Math.max(y / this.tall, 0), 1);
    return (2 / Math.PI) * Math.asin(Math.pow(share, 1 / 0.86));
  }
}
