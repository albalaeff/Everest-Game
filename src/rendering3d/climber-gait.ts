/** A point in a climber's own frame, in metres from the ground under them: `x` to their right,
 * `y` up, and `z` behind them, so a step forward goes towards −z. */
export interface Reach {
  readonly x: number;
  readonly y: number;
  readonly z: number;
}

/** Where a hand holds something, in a climber's own frame; if it says, which way its elbow goes
 * to hold it there, a way out from the wrist up the forearm, as a tool held at a slant has it;
 * and how much the hand is on it, 0 to 1, a hand reaching for it or letting it go between there
 * and where it would be with nothing to hold. */
export interface Hold extends Reach {
  readonly elbow?: Reach;
  readonly share?: number;
}

/** How a climber is moving, as the picture poses them: on their feet on the ground; across a
 * ladder laid over a crevasse; up or down one that stands against a wall, or a face of ice on
 * its rope; on a face of ice on their tools and front points (#344); hanging on their rope; or
 * down, lying where they came to rest. */
export type GaitMode = "ground" | "across" | "upright" | "ice" | "hanging" | "down";

/** A climber's body at a moment: where the hips are, how far the trunk leans forward and turns,
 * where each ankle and each wrist is, left then right, and how far each boot tips toe-down. */
export interface Stance {
  readonly hips: Reach;
  readonly lean: number;
  readonly twist: number;
  readonly ankles: readonly [Reach, Reach];
  readonly toes: readonly [number, number];
  readonly wrists: readonly [Hold, Hold];
  /** Which way each knee bends, left then right, as a way out from the hips in the climber's
   * own frame: forward, unless the stance says, as sitting cross-legged has them out (#314). */
  readonly knees?: readonly [Reach, Reach];
  /** How far through a stride they are, 0 to 1: the head bobs by it. */
  readonly phase: number;
  /** How much of a walk it is, from 0 standing to 1 in full stride. */
  readonly pace: number;
}

/** What a frame tells the gait: how far the climber went since the last one, forwards positive,
 * in metres; how long the frame was; how they're moving; and how high the ground is `ahead`
 * metres in front of them, over the ground under them. */
export interface GaitFrame {
  readonly metres: number;
  readonly seconds: number;
  readonly mode: GaitMode;
  readonly ground: (ahead: number) => number;
  /** How far a boot sinks into what it comes down on `ahead` metres in front of them, in metres
   * (#352): into soft snow, so far; on hard ground, none. */
  readonly sink?: (ahead: number) => number;
  /** Where each hand has something to hold, the rope or a rail, or nothing: it swings. */
  readonly holds?: readonly [Hold | null, Hold | null];
  /** On a face of ice, how far the climber is up on their front points to swing a tool in, from
   * 0, hanging back on their tools, to 1, standing up to the ice (#372). */
  readonly standing?: number;
}

/**
 * A climber's steps, made from how far they've gone. The physics moves a climber as a point; the
 * picture gives the point legs: a stride is so many metres long, so the feet come down as often
 * as the ground goes by, and a foot on the ground stays where it was put until it's lifted,
 * neither sliding nor skating, on the flat, on a slope and across a ladder's rungs alike. In soft
 * snow a boot sinks in where it's put, the body with it, and is pulled up out of its hole and over
 * the snow (#352); each boot put down is told (`landed`), for its print, its puff of snow and its
 * crunch. Pure: a figure in the picture and a test in Node take the same steps.
 */
export class ClimberGait {
  /** A body 1.78 m tall in its boots, as the tent's person is: the hips over the soles standing,
   * the knees a little bent under the pack, the ankle over the sole, and how far apart the hips'
   * joints are. */
  static readonly HIPS = 0.99;
  static readonly ANKLE = 0.1;
  static readonly HIP_WIDTH = 0.1;
  /** How far in front of the ankle the middle of the boot's sole is, in metres: the sculpted
   * sole's (`ClimberBody`), where a print's middle is (#352). */
  static readonly SOLE = 0.044;
  /** How far the hips sink as the weight passes from one foot to the other, both on the ground
   * and the legs spread: a body rides highest over the foot it stands on. */
  private static readonly SINK = 0.045;
  /** How long a step is, in metres: uphill in crampons on the ground, from rung to rung over a
   * crevasse (every other rung, 28 cm apart), and a rung at a time up a wall. */
  private static readonly STEP: Readonly<Record<GaitMode, number>> = {
    ground: 0.5,
    across: 0.56,
    upright: 0.28,
    ice: 0.22,
    hanging: 0.5,
    down: 0.5,
  };
  /** On the ice (#344): how far in front of the ankle a boot's front points are in the ice, and
   * how far it's pulled back off it to be kicked in again; and how far the body sinks onto a boot
   * kicked in, and how fast it rises off it again, a second. */
  private static readonly KICK = { reach: -0.14, back: 0.11, sink: 0.022, rise: 9 };
  /** On the ice (#372), at rest and up to move: the hips, how far the trunk leans forward, and
   * how far out to the side the knees go, as a share of the way they point. At rest a climber
   * hangs back on straight arms from the tools, the hips low and out from the ice, the knees out
   * to the sides; to swing the next tool in, or to step the feet up under it, they stand up on
   * their front points, the hips in to the ice and the trunk upright. */
  private static readonly ON_ICE = {
    hang: { hips: { y: 0.72, z: 0.16 }, lean: -0.45, knees: 0.75 },
    up: { hips: { y: 0.93, z: 0.02 }, lean: -0.2, knees: 0.4 },
  };
  /** How fast a climber on the ice stands up on their front points, and sinks back onto the
   * tools, at the most, as a share of the way a second (#372): a body takes a moment to stand,
   * and the eyes go up with it, not in a jolt. */
  private static readonly STAND = { up: 3.5, down: 2 };
  /** How long the hips and the trunk take to go from how a climber stood onto a face of ice, or
   * from how they hung on it onto their feet, in seconds (#372). */
  private static readonly ONTO = 0.4;
  /** How high a boot is lifted in a step, and how fast a walk starts and stops, a second. */
  private static readonly LIFT = 0.13;
  private static readonly EASE = 7;

  /** None of the boots. */
  private static readonly NONE: readonly (0 | 1)[] = [];

  private phase = 0;
  private pace = 0;
  /** How far up on their front points a climber on the ice is, 0 hanging back on the tools to 1
   * up (`onIce`): standing, off the ice. */
  private raised = 1;
  /** How they moved the frame before, and the hips and trunk drawn then; and, coming onto the ice
   * or off it, the hips and trunk they went from, and how long ago. */
  private mode: GaitMode | null = null;
  private last: Pick<Stance, "hips" | "lean"> | null = null;
  private from: Pick<Stance, "hips" | "lean"> | null = null;
  private since = 0;
  private landings = ClimberGait.NONE;

  /** The boots put down in the last step, 0 the left and 1 the right (#352): each as it comes
   * down on the ground, on a rung or into the ice, whichever way they walk. None standing, hanging
   * on the rope or lying. */
  get landed(): readonly (0 | 1)[] {
    return this.landings;
  }

  /** The body a frame later. */
  step(frame: GaitFrame): Stance {
    return this.onto(frame, this.posed(frame));
  }

  /** Onto a face of ice from how they stood, or off it onto their feet (#372): the hips and the
   * trunk go from how they were to `stance` over a moment (`ONTO`), not in a frame. */
  private onto({ mode, seconds }: GaitFrame, stance: Stance): Stance {
    const before = this.mode;
    this.mode = mode;
    if (before !== null && before !== mode && (before === "ice" || mode === "ice")) {
      this.from = this.last;
      this.since = 0;
    }
    let drawn = stance;
    const { from } = this;
    if (from !== null) {
      this.since += seconds;
      const share = Math.min(this.since / ClimberGait.ONTO, 1);
      const eased = share * share * (3 - 2 * share);
      const mix = (a: number, b: number): number => a + (b - a) * eased;
      const { hips, lean } = stance;
      drawn = {
        ...stance,
        hips: {
          x: mix(from.hips.x, hips.x),
          y: mix(from.hips.y, hips.y),
          z: mix(from.hips.z, hips.z),
        },
        lean: mix(from.lean, lean),
      };
      if (share >= 1) {
        this.from = null;
      }
    }
    this.last = { hips: drawn.hips, lean: drawn.lean };
    return drawn;
  }

  /** The body a frame later, as `mode` has it. */
  private posed({ metres, seconds, mode, ground, sink, holds, standing }: GaitFrame): Stance {
    const stride = ClimberGait.STEP[mode];
    const before = this.phase;
    const advance = metres / (2 * stride);
    this.phase = (((this.phase + advance) % 1) + 1) % 1;
    const moving = Math.abs(metres) > 1e-5 ? 1 : 0;
    const onFeet = mode !== "hanging" && mode !== "down";
    this.landings = moving && onFeet ? ClimberGait.putDown(before, advance) : ClimberGait.NONE;
    this.pace += (moving - this.pace) * Math.min(seconds * ClimberGait.EASE, 1);
    const { phase, pace } = this;
    if (mode === "ice") {
      return this.ice(stride, metres, seconds, holds, standing ?? 0);
    }
    // Off the ice they stand, and come onto it from standing.
    this.raised = 1;
    if (mode === "upright") {
      return this.upright(stride, holds);
    }
    if (mode === "hanging") {
      return this.hanging(seconds, holds);
    }
    const across = mode === "across";
    const feet = [0, 1].map((foot) => {
      const own = (phase + foot * 0.5) % 1;
      const planted = own < 0.5;
      const swing = (own - 0.5) / 0.5;
      const eased = swing * swing * (3 - 2 * swing);
      const ahead = (planted ? 0.5 - 2 * own : eased - 0.5) * stride * pace;
      const raised = planted ? 0 : Math.sin(Math.PI * swing) * pace;
      // Sunk into soft snow, a boot is pulled up out of its hole first: it clears the snow by as
      // much as it clears hard ground.
      const deep = Math.max(sink?.(ahead) ?? 0, 0);
      const lift = raised * (ClimberGait.LIFT + deep);
      const under = Math.min(Math.max(ground(ahead), -0.4), 0.4) - deep;
      return { ahead, lift, under, tip: raised * ClimberGait.LIFT };
    });
    const [left, right] = feet;
    const low = Math.min(left?.under ?? 0, right?.under ?? 0);
    const high = Math.max(left?.under ?? 0, right?.under ?? 0);
    const dip = ClimberGait.SINK * pace * (0.5 + 0.5 * Math.cos(4 * Math.PI * phase));
    const crouch = across ? 0.07 : 0;
    const hips: Reach = {
      x: 0.018 * pace * Math.sin(2 * Math.PI * phase),
      y: ClimberGait.HIPS + low + 0.35 * (high - low) - dip - crouch,
      z: 0,
    };
    const slope = Math.atan2(ground(0.4) - ground(-0.4), 0.8);
    const ankle = (foot: 0 | 1): Reach => {
      const { ahead = 0, lift = 0, under = 0 } = feet[foot] ?? {};
      return {
        x: (foot === 0 ? -1 : 1) * (across ? 0.12 : ClimberGait.HIP_WIDTH + 0.01),
        y: under + lift + ClimberGait.ANKLE,
        z: -ahead,
      };
    };
    const toe = (foot: 0 | 1): number => {
      const { tip = 0 } = feet[foot] ?? {};
      return -slope * 0.8 + tip * 2.2;
    };
    const lean = (across ? 0.24 : 0.07 + 0.09 * pace) + Math.max(slope, 0) * 0.35;
    const swing = (foot: 0 | 1): Reach => {
      const side = foot === 0 ? -1 : 1;
      // An arm swings with the other leg, the elbow a little bent.
      const forward = Math.sin(2 * Math.PI * (phase + foot * 0.5)) * 0.15 * pace;
      return across
        ? { x: side * 0.4, y: hips.y + 0.06, z: -0.16 }
        : { x: side * 0.29, y: hips.y - 0.1 + Math.abs(forward) * 0.25, z: -0.05 - forward };
    };
    return {
      hips,
      lean,
      twist: 0.06 * pace * Math.sin(2 * Math.PI * phase),
      ankles: [ankle(0), ankle(1)],
      toes: [toe(0), toe(1)],
      wrists: [ClimberGait.held(holds?.[0], swing(0)), ClimberGait.held(holds?.[1], swing(1))],
      phase,
      pace,
    };
  }

  /** The boots put down as a stride goes on from `before` by `advance` of a stride, 0 the left
   * and 1 the right: each whose half of the stride on the ground began, once or more, going either
   * way. A long frame may put both down. */
  private static putDown(before: number, advance: number): readonly (0 | 1)[] {
    const down = ([0, 1] as const).filter((foot) => {
      const own = before + foot * 0.5;
      // Forwards, a boot comes down as its own phase comes round to 0; back, as it falls to 0.5.
      return advance > 0
        ? Math.floor(own + advance) > Math.floor(own)
        : Math.floor(own - 0.5) > Math.floor(own + advance - 0.5);
    });
    return down.length === 0 ? ClimberGait.NONE : down;
  }

  /** On a ladder up a wall, or on a face: the boots on the rungs a step apart, the hands on the
   * rails above, each moving up as its side's turn comes. */
  private upright(stride: number, holds: GaitFrame["holds"]): Stance {
    const { phase, pace } = this;
    const rung = (foot: number): number => {
      const own = (phase + foot * 0.5) % 1;
      return own < 0.5 ? (0.5 - 2 * own) * stride : (((own - 0.5) / 0.5) * 2 - 1) * 0.5 * stride;
    };
    const ankle = (foot: 0 | 1): Reach => ({
      x: (foot === 0 ? -1 : 1) * 0.11,
      y: ClimberGait.ANKLE + 0.14 + rung(foot) * pace,
      z: -0.3,
    });
    const wrist = (foot: 0 | 1): Reach => ({
      x: (foot === 0 ? -1 : 1) * 0.19,
      y: 1.52 + rung(1 - foot) * pace,
      z: -0.36,
    });
    return {
      hips: { x: 0, y: ClimberGait.HIPS - 0.06, z: 0.06 },
      lean: 0.16,
      twist: 0,
      ankles: [ankle(0), ankle(1)],
      toes: [0.25, 0.25],
      wrists: [ClimberGait.held(holds?.[0], wrist(0)), ClimberGait.held(holds?.[1], wrist(1))],
      phase,
      pace,
    };
  }

  /**
   * On a face of ice on the front points (#344): a boot stays where it was kicked in while the
   * body goes up over it, and the other, its turn come, is pulled back off the ice, lifted and
   * kicked in a step higher, the body sinking a little onto it as its points bite. At rest they
   * hang back from the tools on straight arms, the hips low and out, the knees wide; to swing a
   * tool in (`standing`) or step up under one, they stand up to the ice over a moment, and sink
   * back onto the tools after, slower (#372). The hands are where the tools have them.
   */
  private ice(
    stride: number,
    metres: number,
    seconds: number,
    holds: GaitFrame["holds"],
    standing: number,
  ): Stance {
    const { phase, pace } = this;
    const { reach, back, sink, rise } = ClimberGait.KICK;
    const own = (foot: number): number => (phase + foot * 0.5) % 1;
    const rung = (foot: number): number => {
      const at = own(foot);
      return at < 0.5 ? (0.5 - 2 * at) * stride : (((at - 0.5) / 0.5) * 2 - 1) * 0.5 * stride;
    };
    // Its swing's share, in the upper half of its cycle, or none while it's planted.
    const swing = (foot: number): number => (own(foot) < 0.5 ? -1 : (own(foot) - 0.5) / 0.5);
    const ankle = (foot: 0 | 1): Reach => {
      const share = swing(foot);
      // Pulled back as it lifts, and driven in again over the end of its swing.
      const off = share < 0 ? 0 : Math.sin(Math.PI * Math.min(share / 0.85, 1)) * back * pace;
      return {
        x: (foot === 0 ? -1 : 1) * 0.12,
        y: ClimberGait.ANKLE + 0.05 + rung(foot) * pace,
        z: reach + off,
      };
    };
    const toe = (foot: 0 | 1): number => {
      const share = swing(foot);
      return share < 0 ? 0.04 : 0.04 - 0.3 * Math.sin(Math.PI * share) * pace;
    };
    // A boot kicked in takes the weight: the body sinks onto it and rises again.
    const landed = Math.min(own(0), own(1));
    const kicked = Math.abs(metres) > 1e-5 ? Math.exp(-landed * stride * rise * 6) : 0;
    const dip = sink * pace * kicked;
    const wrist = (foot: 0 | 1): Reach => ({
      x: (foot === 0 ? -1 : 1) * 0.24,
      y: 1.62,
      z: -0.3,
    });
    // Up on the front points while the feet go up, or a tool is swung; hanging back otherwise.
    const wanted = Math.max(standing, pace);
    const { up, down } = ClimberGait.STAND;
    this.raised =
      wanted > this.raised
        ? Math.min(this.raised + up * seconds, wanted)
        : Math.max(this.raised - down * seconds, wanted);
    const body = ClimberGait.onIce(this.raised);
    const wide = body.knees;
    const knee = (foot: 0 | 1): Reach => ({
      x: (foot === 0 ? -1 : 1) * wide,
      y: 0,
      z: -Math.sqrt(1 - wide * wide),
    });
    return {
      hips: { ...body.hips, y: body.hips.y - dip },
      lean: body.lean,
      twist: 0,
      ankles: [ankle(0), ankle(1)],
      toes: [toe(0), toe(1)],
      wrists: [ClimberGait.held(holds?.[0], wrist(0)), ClimberGait.held(holds?.[1], wrist(1))],
      knees: [knee(0), knee(1)],
      phase,
      pace,
    };
  }

  /** How a climber on a face of ice holds their body (#372), `raised` from hanging back on
   * straight arms, 0, to up on their front points, 1, eased between the two: where the hips are,
   * how far the trunk leans, and how far out to the side the knees go. */
  static onIce(raised: number): {
    readonly hips: Reach;
    readonly lean: number;
    readonly knees: number;
  } {
    const { hang, up } = ClimberGait.ON_ICE;
    const share = Math.min(Math.max(raised, 0), 1);
    const eased = share * share * (3 - 2 * share);
    const between = (from: number, to: number): number => from + (to - from) * eased;
    return {
      hips: { x: 0, y: between(hang.hips.y, up.hips.y), z: between(hang.hips.z, up.hips.z) },
      lean: between(hang.lean, up.lean),
      knees: between(hang.knees, up.knees),
    };
  }

  /** Where a wrist goes: to what it holds, all the way or the share of the way the hold says,
   * from where it would be with nothing to hold. */
  private static held(hold: Hold | null | undefined, free: Reach): Hold {
    if (hold === null || hold === undefined) {
      return free;
    }
    const share = hold.share ?? 1;
    if (share >= 1) {
      return hold;
    }
    return {
      x: free.x + (hold.x - free.x) * share,
      y: free.y + (hold.y - free.y) * share,
      z: free.z + (hold.z - free.z) * share,
      ...(hold.elbow === undefined ? {} : { elbow: hold.elbow }),
    };
  }

  /** Hanging on the rope: sat in the harness, the legs loose under them, the hands on the rope,
   * where it is if the frame says (#329). */
  private hanging(seconds: number, holds: GaitFrame["holds"]): Stance {
    this.phase = (this.phase + seconds * 0.15) % 1;
    const sway = Math.sin(2 * Math.PI * this.phase) * 0.05;
    return {
      hips: { x: 0, y: ClimberGait.HIPS, z: 0 },
      lean: -0.12,
      twist: sway,
      ankles: [
        { x: -0.13, y: 0.18, z: -0.22 + sway },
        { x: 0.13, y: 0.14, z: -0.3 - sway },
      ],
      toes: [0.5, 0.5],
      wrists: [
        ClimberGait.held(holds?.[0], { x: -0.08, y: 1.62, z: -0.2 }),
        ClimberGait.held(holds?.[1], { x: 0.08, y: 1.5, z: -0.22 }),
      ],
      phase: this.phase,
      pace: 0,
    };
  }
}
