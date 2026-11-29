import type { Reach, Stance } from "./climber-gait";
import { TentKit } from "./tent-kit";
import type { PitchedTent } from "./tent-pitch";
import type { Spot } from "./trail";

/** Where the player is on their way through a tent's door. */
export type Passage = "outside" | "going-in" | "inside" | "coming-out";

/** Where the player stands on the trail as the physics has them, the way their body faces, and
 * where their head looks: where the way in starts from and the way out ends. */
export interface Standing {
  readonly at: Spot;
  readonly heading: number;
  readonly yaw: number;
  readonly pitch: number;
}

/** The player's body as the way in or out has it this frame: where it is, the way it faces and
 * how it's posed; where the head looks while the way leads it; how far the door is open; how far
 * in they are, 0 outside to 1 inside; the tent; and where they are of its door. No body is the
 * body standing where the physics has it, and no look the player's own. */
export interface Passing {
  readonly body: { readonly at: Spot; readonly heading: number; readonly stance: Stance } | null;
  readonly look: { readonly yaw: number; readonly pitch: number } | null;
  readonly open: number;
  readonly inside: number;
  readonly tent: PitchedTent | null;
  readonly passage: Passage;
  /** Which hand reaches for the zip's puller, and how far: the right, while it's unzipped. */
  readonly zipping: number;
}

/**
 * The way into a tent and out of it in first person (#314), the 2D picture's `TentEntry` seen
 * through the climber's eyes. The simulation takes a climber in at once; the picture shows how,
 * in its own seconds. Going in, they turn to the tent and step to its door, the right hand runs
 * the zip down and the door swings back; they go down on their hands and knees, crawl through
 * the vestibule and the inner tent's door, turn round and sit on their mat in the room's middle,
 * facing the door, and the door falls to behind them. While the stove burns they shuffle up to the
 * door to it, their hands to its warmth, and the door stands open for the fumes; after, back to
 * their seat. Coming out, they go onto their hands and knees where they sit, the door opens, they
 * crawl out, stand up at the door and step back to the trail, and the door falls to. The head
 * looks where the way goes until they're sat, or stood again; then it's the player's. One already
 * inside when the picture first sees them is sat. Pure: a test takes the same way.
 */
export class TentWay {
  /** How long the way in takes, and the way out, in seconds. */
  static readonly SECONDS = { in: 4.4, out: 3.8 };
  /** Where they kneel at the door, in metres out from the vestibule's stake. */
  static readonly KNEEL = 0.42;
  /** How far ahead of their hips they crawl to before turning to sit, in metres. */
  private static readonly PAST_SEAT = 0.25;
  /** The way in's parts, as shares of it: the step to the door, the zip and the door, down on
   * the hands and knees, the crawl in, the turn to sit, and the door falling to. */
  private static readonly IN = {
    step: [0, 0.18],
    unzip: [0.08, 0.38],
    kneel: [0.3, 0.46],
    crawl: [0.44, 0.78],
    sit: [0.76, 0.97],
    shut: [0.84, 1],
  } as const;
  /** The way out's: onto the hands and knees, the door, the crawl out, up, the step back. */
  private static readonly OUT = {
    kneel: [0, 0.14],
    unzip: [0.04, 0.26],
    crawl: [0.12, 0.6],
    stand: [0.58, 0.76],
    step: [0.72, 1],
    shut: [0.74, 0.96],
  } as const;
  /** How long the door takes to open or fall to inside, for the stove, in seconds. */
  private static readonly DOOR_SECONDS = 1.1;
  /** How long a crawling stride is, in metres. */
  private static readonly STRIDE = 0.3;

  private sheltered: boolean | null = null;
  private through = 1;
  private tent: PitchedTent | null = null;
  private from: Standing | null = null;
  private crawled = 0;
  private lastAlong: number | null = null;
  private door = 0;
  /** Where they sit, in the tent's metres: where the way out starts from. */
  private seated: { along: number; across: number } = { ...TentKit.SEAT };

  /** The way `seconds` after the last: the player `sheltered` or not, in or at `tent`, standing
   * on the trail at `standing` as the physics has them, with the stove burning or not. */
  advance(
    seconds: number,
    sheltered: boolean,
    tent: PitchedTent | null,
    standing: Standing,
    stove: boolean,
  ): Passing {
    if (this.sheltered === null) {
      this.sheltered = sheltered;
      this.through = 1;
    } else if (sheltered !== this.sheltered) {
      this.sheltered = sheltered;
      this.through = 0;
      this.from = standing;
      this.crawled = 0;
      this.lastAlong = null;
    }
    if (tent !== null) {
      this.tent = tent;
    }
    const pitched = this.tent;
    if (pitched === null) {
      return TentWay.outside(null);
    }
    const whole = sheltered ? TentWay.SECONDS.in : TentWay.SECONDS.out;
    this.through = Math.min(1, this.through + Math.max(seconds, 0) / whole);
    if (sheltered) {
      if (this.through >= 1) {
        this.door += (stove ? 1 : -1) * (seconds / TentWay.DOOR_SECONDS);
        this.door = Math.min(Math.max(this.door, 0), 1);
        return this.sat(pitched, this.door);
      }
      this.door = 0;
      return this.goingIn(pitched, this.from ?? standing);
    }
    this.door = 0;
    if (this.through >= 1) {
      return TentWay.outside(pitched);
    }
    return this.comingOut(pitched, this.from ?? standing, standing);
  }

  /** Where they are of the door, as the last frame left them. */
  get passage(): Passage {
    if (this.sheltered === null || this.tent === null) {
      return this.sheltered === true ? "inside" : "outside";
    }
    if (this.through >= 1) {
      return this.sheltered ? "inside" : "outside";
    }
    return this.sheltered ? "going-in" : "coming-out";
  }

  private goingIn(tent: PitchedTent, from: Standing): Passing {
    const t = this.through;
    const { step, unzip, kneel, crawl, sit, shut } = TentWay.IN;
    const stepped = TentWay.part(t, step);
    const knelt = TentWay.part(t, kneel);
    const crept = TentWay.part(t, crawl);
    const sat = TentWay.part(t, sit);
    const door = TentWay.part(t, unzip);
    const closing = TentWay.part(t, shut);
    // Along the tent's middle line from the door's kneeling place to past the seat, then over
    // to the seat as they turn and sit.
    const seatAlong = TentKit.SEAT.along;
    const kneelAt = { along: -TentWay.KNEEL, across: 0 };
    const pastSeat = { along: seatAlong + TentWay.PAST_SEAT, across: TentKit.SEAT.across * 0.8 };
    const along = kneelAt.along + (pastSeat.along - kneelAt.along) * crept;
    const across = kneelAt.across + (pastSeat.across - kneelAt.across) * crept;
    const seat = { along: seatAlong, across: TentKit.SEAT.across };
    const own = {
      along: along + (seat.along - along) * sat,
      across: across + (seat.across - across) * sat,
    };
    const kneelSpot = TentWay.world(tent, kneelAt.along, kneelAt.across);
    const inTent = TentWay.world(tent, own.along, own.across);
    const at = TentWay.mix(from.at, kneelSpot, stepped);
    const placed = t < crawl[0] ? at : inTent;
    const facingIn = tent.heading;
    const facingOut = tent.heading + Math.PI;
    const heading = TentWay.turn(TentWay.turn(from.heading, facingIn, stepped), facingOut, sat);
    const stance = this.stance(knelt, sat, this.crawling(own.along), 0);
    const yaw = TentWay.turn(TentWay.turn(from.yaw, facingIn, stepped), facingOut, sat);
    const pitch = TentWay.lerp(
      TentWay.lerp(TentWay.lerp(from.pitch, -0.32, stepped), -0.5, knelt),
      -0.2,
      sat,
    );
    return {
      body: { at: placed, heading, stance },
      look: { yaw, pitch },
      open: door * (1 - closing),
      inside: TentWay.smooth(0.2, 0.75, crept),
      tent,
      passage: "going-in",
      zipping: door > 0 && door < 1 ? Math.sin(Math.PI * door) : 0,
    };
  }

  private comingOut(tent: PitchedTent, from: Standing, standing: Standing): Passing {
    const t = this.through;
    const { kneel, unzip, crawl, stand, step, shut } = TentWay.OUT;
    const knelt = TentWay.part(t, kneel);
    const door = TentWay.part(t, unzip);
    const crept = TentWay.part(t, crawl);
    const stood = TentWay.part(t, stand);
    const stepped = TentWay.part(t, step);
    const closing = TentWay.part(t, shut);
    const seat = this.seated;
    const kneelAt = { along: -TentWay.KNEEL, across: 0 };
    const own = {
      along: seat.along + (kneelAt.along - seat.along) * crept,
      across: seat.across + (kneelAt.across - seat.across) * crept,
    };
    const facingOut = tent.heading + Math.PI;
    const kneelSpot = TentWay.world(tent, kneelAt.along, kneelAt.across);
    const at =
      stepped > 0
        ? TentWay.mix(kneelSpot, standing.at, stepped)
        : TentWay.world(tent, own.along, own.across);
    // Kneeling up from sitting, crawling, then standing: the crawl's stance from sitting by
    // `knelt`, and to standing by `stood`.
    const stance = this.stance(1 - stood, 1 - knelt, this.crawling(-own.along), 0);
    const yaw = TentWay.turn(from.yaw, facingOut, knelt);
    const pitch = TentWay.lerp(TentWay.lerp(from.pitch, -0.45, knelt), -0.05, stood);
    return {
      body: { at, heading: facingOut, stance },
      look: { yaw, pitch },
      open: door * (1 - closing),
      inside: 1 - TentWay.smooth(0.25, 0.8, crept),
      tent,
      passage: "coming-out",
      zipping: 0,
    };
  }

  /** Sat on the mat, facing the door: in the room's middle, or `door` of the way up to it, the
   * hands to the stove, as it burns. */
  private sat(tent: PitchedTent, door: number): Passing {
    const { SEAT, COOK } = TentKit;
    const cooking = TentWay.smooth(0, 1, door);
    this.seated = {
      along: TentWay.lerp(SEAT.along, COOK.along, cooking),
      across: TentWay.lerp(SEAT.across, COOK.across, cooking),
    };
    const at = TentWay.world(tent, this.seated.along, this.seated.across);
    return {
      body: { at, heading: tent.heading + Math.PI, stance: this.stance(1, 1, 0, cooking) },
      look: null,
      open: door,
      inside: 1,
      tent,
      passage: "inside",
      zipping: 0,
    };
  }

  /** The crawl's phase where they've crawled to, `along` metres: a stride a hand and a knee. */
  private crawling(along: number): number {
    if (this.lastAlong !== null) {
      this.crawled += Math.abs(along - this.lastAlong);
    }
    this.lastAlong = along;
    return (this.crawled / (2 * TentWay.STRIDE)) % 1;
  }

  /** The body between standing, on its hands and knees and sat: `down` of the way from
   * standing to crawling, `seated` of the way from crawling to sitting, in the crawl's `phase`,
   * the hands to the stove by `warming`. */
  private stance(down: number, seated: number, phase: number, warming: number): Stance {
    const crawl = TentWay.crawl(phase, Math.min(down, 1 - seated));
    const kneeling = TentWay.blend(TentWay.STANDING, crawl, down);
    const sitting = TentWay.blend(TentWay.SITTING, TentWay.WARMING, warming);
    return TentWay.blend(kneeling, sitting, seated);
  }

  /** Standing at rest. */
  private static readonly STANDING: Stance = {
    hips: { x: 0, y: 0.94, z: 0 },
    lean: 0.07,
    twist: 0,
    ankles: [
      { x: -0.115, y: 0.1, z: 0 },
      { x: 0.115, y: 0.1, z: 0 },
    ],
    toes: [0, 0],
    wrists: [
      { x: -0.255, y: 0.84, z: -0.06 },
      { x: 0.255, y: 0.84, z: -0.06 },
    ],
    knees: [
      { x: 0, y: 0, z: -1 },
      { x: 0, y: 0, z: -1 },
    ],
    phase: 0,
    pace: 0,
  };

  /** Sat cross-legged on the mats, the knees out and up, the hands on them (the 2D tent's
   * person, #285: the knees 16 cm over the hips, the shins crossed in front). */
  private static readonly SITTING: Stance = {
    hips: { x: 0, y: TentKit.MATS.top + 0.1, z: 0 },
    lean: -0.06,
    twist: 0,
    ankles: [
      { x: 0.13, y: TentKit.MATS.top + 0.06, z: -0.33 },
      { x: -0.12, y: TentKit.MATS.top + 0.09, z: -0.4 },
    ],
    toes: [-0.25, -0.25],
    wrists: [
      { x: -0.33, y: 0.42, z: -0.27 },
      { x: 0.33, y: 0.42, z: -0.27 },
    ],
    knees: [
      { x: -1, y: 0.75, z: -0.45 },
      { x: 1, y: 0.75, z: -0.45 },
    ],
    phase: 0,
    pace: 0,
  };

  /** Sat, the hands held out to the stove's warmth either side of the pot. */
  private static readonly WARMING: Stance = {
    ...TentWay.SITTING,
    lean: 0.14,
    wrists: [
      { x: -0.19, y: 0.33, z: -0.55 },
      { x: 0.19, y: 0.34, z: -0.54 },
    ],
  };

  /** On the hands and knees, `phase` through a stride: the left hand with the right knee, then
   * the right hand with the left, each lifted a little as it goes forward, by `pace`. */
  private static crawl(phase: number, pace: number): Stance {
    const limb = (offset: number): { ahead: number; lift: number } => {
      const own = (phase + offset) % 1;
      const planted = own < 0.5;
      const swing = (own - 0.5) / 0.5;
      const ahead =
        (planted ? 0.5 - 2 * own : swing * swing * (3 - 2 * swing) - 0.5) * TentWay.STRIDE;
      return { ahead: ahead * pace, lift: planted ? 0 : Math.sin(Math.PI * swing) * 0.06 * pace };
    };
    const hand = (side: 0 | 1): Reach => {
      const { ahead, lift } = limb(side === 0 ? 0 : 0.5);
      return { x: (side === 0 ? -1 : 1) * 0.17, y: 0.09 + lift, z: -0.56 - ahead };
    };
    const knee = (side: 0 | 1): Reach => {
      const { ahead, lift } = limb(side === 0 ? 0.5 : 0);
      return { x: (side === 0 ? -1 : 1) * 0.13, y: 0.1 + lift, z: 0.4 - ahead };
    };
    return {
      hips: { x: 0, y: 0.52, z: 0 },
      lean: 1.36,
      twist: 0.05 * Math.sin(2 * Math.PI * phase) * pace,
      ankles: [knee(0), knee(1)],
      toes: [2.8, 2.8],
      wrists: [hand(0), hand(1)],
      knees: [
        { x: 0, y: -0.3, z: -1 },
        { x: 0, y: -0.3, z: -1 },
      ],
      phase,
      pace,
    };
  }

  /** One stance `share` of the way to another, every joint eased between them. */
  private static blend(from: Stance, to: Stance, share: number): Stance {
    const t = Math.min(Math.max(share, 0), 1);
    const reach = (a: Reach, b: Reach): Reach => ({
      x: a.x + (b.x - a.x) * t,
      y: a.y + (b.y - a.y) * t,
      z: a.z + (b.z - a.z) * t,
    });
    const pair = (
      a: readonly [Reach, Reach],
      b: readonly [Reach, Reach],
    ): readonly [Reach, Reach] => [reach(a[0], b[0]), reach(a[1], b[1])];
    const forward: readonly [Reach, Reach] = [
      { x: 0, y: 0, z: -1 },
      { x: 0, y: 0, z: -1 },
    ];
    return {
      hips: reach(from.hips, to.hips),
      lean: TentWay.lerp(from.lean, to.lean, t),
      twist: TentWay.lerp(from.twist, to.twist, t),
      ankles: pair(from.ankles, to.ankles),
      toes: [TentWay.lerp(from.toes[0], to.toes[0], t), TentWay.lerp(from.toes[1], to.toes[1], t)],
      wrists: pair(from.wrists, to.wrists),
      knees: pair(from.knees ?? forward, to.knees ?? forward),
      phase: to.phase,
      pace: TentWay.lerp(from.pace, to.pace, t),
    };
  }

  /** Not on any way through a door. */
  private static outside(tent: PitchedTent | null): Passing {
    return { body: null, look: null, open: 0, inside: 0, tent, passage: "outside", zipping: 0 };
  }

  /** Where a point of a tent's own frame is in the world: `along` metres in from its door's
   * end, and `across` to its right as one looks in. */
  static world(tent: PitchedTent, along: number, across: number): Spot {
    const { at, heading } = tent;
    const cos = Math.cos(heading);
    const sin = Math.sin(heading);
    return {
      x: at.x + cos * across - sin * along,
      y: at.y,
      z: at.z - sin * across - cos * along,
    };
  }

  /** `share` of the way through a part of the way, from its start to its end, eased. */
  private static part(share: number, [from, to]: readonly [number, number]): number {
    return TentWay.smooth(from, to, share);
  }

  private static mix(from: Spot, to: Spot, share: number): Spot {
    return {
      x: from.x + (to.x - from.x) * share,
      y: from.y + (to.y - from.y) * share,
      z: from.z + (to.z - from.z) * share,
    };
  }

  /** From one heading to another, `share` of the way, the short way round. */
  private static turn(from: number, to: number, share: number): number {
    const off = Math.atan2(Math.sin(to - from), Math.cos(to - from));
    return from + off * share;
  }

  private static lerp(from: number, to: number, share: number): number {
    return from + (to - from) * share;
  }

  private static smooth(from: number, to: number, value: number): number {
    const share = Math.min(Math.max((value - from) / (to - from), 0), 1);
    return share * share * (3 - 2 * share);
  }
}
