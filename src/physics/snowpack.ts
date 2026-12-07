/** How far a boot sinks into the snow, in metres: frozen hard in the cold of the night, and at
 * its softest. */
export interface SinkDepths {
  readonly hard: number;
  readonly soft: number;
}

/**
 * The snow underfoot, as the knowledge base has it (#357): how far a boot sinks into it down the
 * trail's packed middle and into snow nobody has trodden, frozen hard and at its softest; and what
 * walking in it costs, by the terrain factor of Pandolf's equation, a hard road's 1: on snow
 * `factor`, and `deeper` more for each metre a boot sinks.
 */
export interface SnowpackSettings {
  readonly trodden: SinkDepths;
  readonly untrodden: SinkDepths;
  readonly factor: number;
  readonly deeper: number;
}

/** How soft the snow is now, from 0, frozen hard in the cold of the night, to 1 at its softest:
 * the mountain's, by its hour and its weather (`SnowSoftness`). */
export interface Softness {
  readonly now: number;
}

/** A stretch of the ground, by how far along it its ends are. */
type Stretch = {
  readonly from: number;
  readonly to: number;
};

/**
 * The snow underfoot (#357): how far a boot sinks into it, and how much that slows a walker. Down
 * the trail's middle hundreds of boots have packed it, and it holds a boot within a centimetre or
 * two; past the trench they keep to, nobody's boots have trodden it, and a boot goes in deeper,
 * deeper still as the sun softens it or new snow falls. Walking on the level costs the terrain
 * factor times the speed squared, as Pandolf's equation has it, and the factor rises with the
 * depth a boot sinks, so a walker at the same effort goes as one over its square root: off the
 * trail, slower than on it, by the snow's at the same hour. On the trail's packed middle the walk
 * keeps the pace the route's hours are fitted to, and on bare ice and stones there's no snow to
 * slow it.
 */
export class Snowpack {
  /** Snow that nothing softens: the tests' mountains', unless a test softens it. */
  static readonly FROZEN: Softness = { now: 0 };
  /** How far either side of the trail's middle the boots have packed the snow hard, and past how
   * far nobody's boots have trodden it, in metres: the engine's numbers, as the trail's width is
   * (`Slope.TRAIL`), and the 3D picture's trodden snow is so. */
  static readonly PACKED = 0.3;
  static readonly TRODDEN = 0.85;

  constructor(
    private readonly settings: SnowpackSettings,
    private readonly soft: Softness,
    /** The stretches of the ground with no snow on them: its bare ice and its stones. */
    private readonly bare: readonly Stretch[],
  ) {
    const { trodden, untrodden, factor, deeper } = settings;
    const depths = [trodden.hard, trodden.soft, untrodden.hard, untrodden.soft];
    if (!(
      depths.every((depth) => depth >= 0) &&
      trodden.hard <= trodden.soft &&
      untrodden.hard <= untrodden.soft &&
      trodden.hard <= untrodden.hard &&
      trodden.soft <= untrodden.soft
    )) {
      throw new RangeError(
        "A boot sinks no less into soft snow than into frozen, nor into untrodden than the trail's",
      );
    }
    if (!(factor > 0 && deeper >= 0)) {
      throw new RangeError(`Snow costs a walker a factor above nought, not ${factor}, ${deeper}`);
    }
  }

  /** How trodden the snow is `side` metres to the right of the trail's middle, 1 to 0: packed
   * hard down the trench the boots keep to, and nobody's past it. */
  static trodden(side: number): number {
    const { PACKED, TRODDEN } = Snowpack;
    const share = Math.min(Math.max((Math.abs(side) - PACKED) / (TRODDEN - PACKED), 0), 1);
    return 1 - share * share * (3 - 2 * share);
  }

  /** How soft the snow is now, from 0 frozen hard to 1 at its softest. */
  get softness(): number {
    return Math.min(Math.max(this.soft.now, 0), 1);
  }

  /** How far a boot sinks into the snow `along` the ground, `side` metres to the right of the
   * trail's middle, in metres: between the trail's and untrodden snow's by how trodden it is
   * there, and between frozen hard and its softest by how soft it is now; none on bare ice or
   * stones. */
  sink(along: number, side: number): number {
    return this.onBare(along) ? 0 : this.depth(Snowpack.trodden(side));
  }

  /** The share of the trail's pace a walker keeps `along` the ground, `side` metres to the right
   * of its middle: the square root of the terrain factor down the trail's middle over the one
   * here, at the same hour; all of it on the trail's packed middle, and on bare ice and stones. */
  pace(along: number, side: number): number {
    if (this.onBare(along)) {
      return 1;
    }
    const { factor, deeper } = this.settings;
    const trail = factor + deeper * this.depth(1);
    const here = factor + deeper * this.depth(Snowpack.trodden(side));
    return Math.sqrt(trail / here);
  }

  /** How far a boot sinks into snow as `trodden` as that, 1 to 0, now. */
  private depth(trodden: number): number {
    const { softness } = this;
    const { trodden: packed, untrodden: loose } = this.settings;
    const onTrail = packed.hard + (packed.soft - packed.hard) * softness;
    const untouched = loose.hard + (loose.soft - loose.hard) * softness;
    return untouched + (onTrail - untouched) * trodden;
  }

  /** Whether the ground at `along` has no snow on it. */
  private onBare(along: number): boolean {
    return this.bare.some(({ from, to }) => along >= from && along <= to);
  }
}
