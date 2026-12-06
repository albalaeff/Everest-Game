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
  /** Where each hand has something to hold, the rope or a rail, or nothing: it swings. */
  readonly holds?: readonly [Hold | null, Hold | null];
}

/**
 * A climber's steps, made from how far they've gone. The physics moves a climber as a point; the
 * picture gives the point legs: a stride is so many metres long, so the feet come down as often
 * as the ground goes by, and a foot on the ground stays where it was put until it's lifted,
 * neither sliding nor skating, on the flat, on a slope and across a ladder's rungs alike. Pure:
 * a figure in the picture and a test in Node take the same steps.
 */
export class ClimberGait {
  /** A body 1.78 m tall in its boots, as the tent's person is: the hips over the soles standing,
   * the knees a little bent under the pack, the ankle over the sole, and how far apart the hips'
   * joints are. */
  static readonly HIPS = 0.99;
  static readonly ANKLE = 0.1;
  static readonly HIP_WIDTH = 0.1;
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
  /** How high a boot is lifted in a step, and how fast a walk starts and stops, a second. */
  private static readonly LIFT = 0.13;
  private static readonly EASE = 7;

  private phase = 0;
  private pace = 0;

  /** The body a frame later. */
  step({ metres, seconds, mode, ground, holds }: GaitFrame): Stance {
    const stride = ClimberGait.STEP[mode];
    this.phase = (((this.phase + metres / (2 * stride)) % 1) + 1) % 1;
    const moving = Math.abs(metres) > 1e-5 ? 1 : 0;
    this.pace += (moving - this.pace) * Math.min(seconds * ClimberGait.EASE, 1);
    const { phase, pace } = this;
    if (mode === "upright") {
      return this.upright(stride, holds);
    }
    if (mode === "ice") {
      return this.ice(stride, metres, holds);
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
      const lift = planted ? 0 : Math.sin(Math.PI * swing) * ClimberGait.LIFT * pace;
      const under = Math.min(Math.max(ground(ahead), -0.4), 0.4);
      return { ahead, lift, under };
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
      const { lift = 0 } = feet[foot] ?? {};
      return -slope * 0.8 + lift * 2.2;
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
   * kicked in a step higher, the body sinking a little onto it as its points bite. The hips are in
   * to the ice and the chest hangs back from the tools, the hands where the tools have them.
   */
  private ice(stride: number, metres: number, holds: GaitFrame["holds"]): Stance {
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
    return {
      hips: { x: 0, y: ClimberGait.HIPS - 0.04 - dip, z: 0 },
      lean: -0.24,
      twist: 0,
      ankles: [ankle(0), ankle(1)],
      toes: [toe(0), toe(1)],
      wrists: [ClimberGait.held(holds?.[0], wrist(0)), ClimberGait.held(holds?.[1], wrist(1))],
      phase,
      pace,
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
