import { FieldNoise } from "./field-noise";

/** A summit standing on a ridge: where it is in the world, `x` to the right and `upValley` up
 * it, how high it stands over the glacier and how wide its foot is, in metres. */
interface Summit {
  readonly x: number;
  readonly upValley: number;
  readonly height: number;
  readonly foot: number;
}

/**
 * The valley the Khumbu Glacier comes down, in plan: where the ice lies and how wide it is, and
 * the walls that rise from its edges. Placed as the photographs and the maps show the real one
 * (#366): the Icefall is squeezed between Everest's West Shoulder, on the left going up, and
 * Nuptse on the right, half as wide again at its foot as at its top; above it the Western Cwm
 * opens level between the two, to Lhotse's wall across its head; below it the glacier widens
 * and turns away to the right, round Nuptse's foot, so Base Camp stands on the outside of the
 * bend, and the ridge that carries Pumori's pyramid closes the view back down the valley. The
 * walls' own shapes are made up, not surveyed (#319). Pure, a function of the point and the
 * level's seed: the ground's meshes and the far walls' are both cut from it, so they meet.
 */
export class Valley {
  /** How far to the right of the trail's own line the ice's middle lies: at Base Camp, where the
   * route sets off from the glacier's left edge, and at the Icefall's top, in metres. */
  private static readonly AXIS = { foot: 24, lip: 5 };
  /** Half the ice's width: below Base Camp, at the Icefall's foot and at its top, and in the Cwm,
   * in metres. The Icefall's narrows by the sources' share, 800 m to 500 m. */
  private static readonly HALF = { below: 150, foot: 104, lip: 66, cwm: 96 };
  /** The glacier's turn below the Icefall: how far each metre down the valley carries its middle
   * to the right once it has turned, and over how long it turns, in metres. */
  private static readonly TURN = { drift: 0.9, over: 150 };
  /** The moat between the ice and the valley's side: how deep, how far out from the ice's edge
   * and how wide, in metres. */
  private static readonly MOAT = { deep: 2.6, at: 3, wide: 6 };
  /** The walls: how high each crest stands over the glacier and how far back from the ice's
   * edge, in metres, and how much lower they stand down the valley; how much of its steepness a
   * wall has at its very foot, where its avalanches' snow lies in an apron, and how far out it
   * has all of it. */
  private static readonly WALL = {
    left: { crest: 1250, back: 1350 },
    right: { crest: 1750, back: 1900 },
    lowerBehind: 0.5,
    apron: { share: 0.5, over: 170 },
  };
  /** Lhotse's wall across the head of the Cwm: how far up the valley its foot is, and how high
   * and how far back its crest. */
  private static readonly HEAD = { from: 2900, crest: 2300, back: 2300 };
  /** Pumori, behind Base Camp. */
  private static readonly PUMORI: Summit = { x: 120, upValley: -2100, height: 900, foot: 1000 };

  private readonly noise: FieldNoise;

  constructor(
    /** Where the Icefall's foot is, Crampon Point, in metres up the valley from the route's
     * start; where its top is, the Cwm's lip; and where the route ends. */
    private readonly foot: number,
    private readonly lip: number,
    private readonly span: number,
    seed: number,
  ) {
    this.noise = new FieldNoise(seed + 500);
  }

  /** How far to the right the ice's middle lies, `upValley` metres up the valley. */
  axis(upValley: number): number {
    const { AXIS, TURN } = Valley;
    const climbed = FieldNoise.smooth(this.foot, this.lip, upValley);
    const above = AXIS.foot + (AXIS.lip - AXIS.foot) * climbed;
    const beyond = AXIS.lip * (1 - FieldNoise.smooth(this.lip, this.span, upValley));
    const below = Math.max(this.foot - upValley, 0) / TURN.over;
    const turned = TURN.drift * TURN.over * (Math.sqrt(1 + below * below) - 1);
    return (upValley > this.lip ? beyond : above) + turned;
  }

  /** Half the ice's width there, in metres. */
  half(upValley: number): number {
    const { HALF } = Valley;
    if (upValley < this.foot) {
      const down = FieldNoise.smooth(this.foot, this.foot - 110, upValley);
      return HALF.foot + (HALF.below - HALF.foot) * down;
    }
    if (upValley < this.lip) {
      return HALF.foot + (HALF.lip - HALF.foot) * FieldNoise.smooth(this.foot, this.lip, upValley);
    }
    const opened = FieldNoise.smooth(this.lip, this.lip + 90, upValley);
    return HALF.lip + (HALF.cwm - HALF.lip) * opened;
  }

  /** How far to the right of the ice's middle a point is, as a share of the ice's half-width:
   * −1 at its left edge, 1 at its right. */
  across(x: number, upValley: number): number {
    return (x - this.axis(upValley)) / this.half(upValley);
  }

  /** How far outside the ice's edge a point is, in metres: under 0 on the ice. */
  outside(x: number, upValley: number): number {
    return Math.abs(x - this.axis(upValley)) - this.half(upValley);
  }

  /** How high over the glacier's own surface the valley's sides stand at a point, in metres:
   * nothing on the ice, a moat along its edge, and past it the wall, steep from its foot and
   * lying back to its crest, ribbed down its fall line; Lhotse's wall across the Cwm's head. */
  sides(x: number, upValley: number): number {
    const { MOAT, WALL, HEAD, PUMORI } = Valley;
    const { noise } = this;
    const z = -upValley;
    const out = this.outside(x, upValley);
    const moat = -MOAT.deep * Math.exp(-(((out - MOAT.at) / MOAT.wide) ** 2));
    const headAt = upValley - HEAD.from + 500 * (noise.fractal(x / 2500, 0.3, 3, 41) - 0.5);
    const head =
      headAt > 0 ? HEAD.crest * Valley.rise(headAt / HEAD.back) * this.summits(x + 1300, 43) : 0;
    if (out <= 0 && head <= 0) {
      return out < -4 * MOAT.wide ? 0 : moat;
    }
    const left = x < this.axis(upValley);
    const wall = left ? WALL.left : WALL.right;
    // A ridge is its summits and the cols between them, a couple of kilometres apart: the West
    // Shoulder climbs towards Everest up the valley; Nuptse's ridge stays high.
    const crest = left
      ? (wall.crest + 0.2 * Math.max(upValley, 0)) * this.summits(z, 21)
      : wall.crest * this.summits(z + 700, 33);
    const behind = 1 - WALL.lowerBehind * FieldNoise.smooth(200, -1400, upValley);
    const wander = 220 * (noise.fractal(z * 0.0007, left ? 3.1 : 9.7, 3, left ? 5 : 9) - 0.5);
    const back = Math.max(out, 0);
    const share = (back + (wander * back) / (back + 250)) / wall.back;
    // A gully between two buttresses lies back at its foot, where its avalanches fan out.
    const gully = FieldNoise.smooth(0.5, 0.68, noise.fractal(z / 95, left ? 5.3 : 1.7, 2, 70));
    const eased = FieldNoise.smooth(0, WALL.apron.over, back);
    const apron = 1 - (1 - WALL.apron.share) * (0.35 + 0.65 * gully) * (1 - eased);
    const laidBack = (1 - 0.4 * gully * Math.exp(-back / 240)) * apron;
    let height = Math.max(crest * behind * Valley.rise(share) * laidBack, head);
    height += this.peak(PUMORI, x, upValley);
    const mass = Math.min(height / 300, 1);
    if (mass > 0) {
      // Buttresses and bowls, and a crest that is a knife's edge of rock in some stretches and
      // a smooth one of snow in others; near the ice, the ribs between the gullies.
      height *= 1 + 0.5 * mass * (noise.ridged(x / 900, z / 900, 4, 50) - 0.45);
      const jagged = noise.fractal(x / 1500, z / 1500, 2, 55);
      height += mass * 190 * jagged * jagged * (noise.ridged(x / 380, z / 380, 2, 60) - 0.4);
      const near = FieldNoise.smooth(0, 60, back) * Math.exp(-back / 500);
      height += near * 14 * (noise.ridged(z / 34 + back / 260, left ? 9.1 : 4.3, 2, 75) - 0.45);
    }
    return Math.max(height, 0) + moat;
  }

  /** A wall's height as a share of its crest's, by how far back from its foot a point is as a
   * share of the crest's distance: steep from the foot and lying back to the crest, as a great
   * face does, and falling away behind it. */
  private static rise(share: number): number {
    if (share <= 0) {
      return 0;
    }
    return share < 1 ? 1 - (1 - share) ** 1.3 : Math.max(1 - (share - 1) * 0.7, 0);
  }

  /** How high a ridge's crest stands along it, as a share: its summits and its cols. */
  private summits(at: number, layer: number): number {
    return 0.72 + 0.5 * this.noise.ridged(at / 2400, layer, 2, layer);
  }

  /** A summit's own height at a point: a pyramid, its ridges and faces the noise's. */
  private peak(summit: Summit, x: number, upValley: number): number {
    const far = Math.hypot(x - summit.x, upValley - summit.upValley) / summit.foot;
    return far < 1 ? summit.height * (1 - far) ** 1.25 : 0;
  }
}
