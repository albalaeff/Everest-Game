import { Quaternion, Vector3 } from "three";

/** Which of a climber's ice tools: the ice axe every climber carries, or the technical tool a
 * second pick is. */
export type ToolKind = "axe" | "tool";

/** A tool's shape in its own frame, the spike's point at the origin, the shaft up `+y` and the
 * pick out along `+x`, its teeth curving down: how far up the shaft the hand closes on it, where
 * the pick's point is, and a point down the middle of its blade five centimetres back from that,
 * the line from it to the point the way the blade goes into the ice, in metres. */
export interface ToolShape {
  readonly grip: number;
  readonly tip: { readonly x: number; readonly y: number };
  readonly blade: { readonly x: number; readonly y: number };
}

/** A tool's place in the climber's own frame (`x` to their right, `y` up, `z` behind them): the
 * turn that takes its own frame into the climber's, and where its grip is. */
export interface ToolPose {
  readonly grip: Vector3;
  readonly turn: Quaternion;
}

/** Where a tool is: strapped to the pack, in the hand, or in the ice. */
export type ToolPlace = "pack" | "hand" | "ice";

/** A tool's place as its moves key it: its grip, in the climber's frame; how far its shaft is
 * pitched forward from upright, about their right, in radians, its head going over towards the
 * ice as it grows; and how far its head is turned out to its hand's side. */
interface Key {
  readonly grip: Vector3;
  readonly pitch: number;
  readonly splay: number;
}

/** What a tool's moves go through: off the pack over the shoulder; levered, rocked loose and
 * pulled out of the ice; cocked behind the head, struck in, biting and taking the weight; carried
 * in the hand; and lifted back over the shoulder onto the pack. */
type Phase =
  | "reach"
  | "draw"
  | "lever"
  | "rock"
  | "pull"
  | "cock"
  | "strike"
  | "bite"
  | "settle"
  | "carry"
  | "lift"
  | "stow";

interface Step {
  readonly phase: Phase;
  readonly seconds: number;
}

/** A move under way: its steps, how long it has run, the key it began from, and where it leaves
 * the tool. */
interface Move {
  readonly steps: readonly Step[];
  time: number;
  start: Key | null;
  readonly ends: ToolPlace;
}

/** Where a tool's pick is in the ice, in the climber's frame, whether it bites poorly, and the
 * way into the ice there, a length of 1: into a face in front of the climber unless it says, as
 * down into the ground over a face's lip. */
export interface PickSeen {
  readonly at: Vector3;
  readonly poor: boolean;
  readonly into?: Vector3;
}

/**
 * One of a climber's ice tools in one of their hands, as the 3D picture moves it (#344): strapped
 * to the pack, the hand reaching back over the shoulder for it; drawn off it; cocked behind the
 * head and swung into the ice, the head whipping through as the wrist flicks, shuddering as the
 * pick bites, and sinking a little as the weight comes onto it; out of a pick the way a climber
 * takes one out, the handle lifted so the teeth let go, rocked up and down to work it loose, and
 * the pick drawn back out along its curve, all at the pick it's leaving; carried in the hand; and
 * strapped on again, the hand going back to the body.
 * Each move is a run of phases keyed on the climber as they are each frame, so a tool on its way
 * into a pick lands on it however the body moves meanwhile, and a move cut short goes on from
 * where the tool was. As the 2D picture's tools (`IceTools`) are, in three dimensions. It keeps
 * only the picture's own: where the tool is, its pick, and its move. Pure, for the tests.
 */
export class HandTool {
  /** How long each phase takes, in seconds. */
  private static readonly SECONDS: Readonly<Record<Phase, number>> = {
    reach: 0.16,
    draw: 0.2,
    lever: 0.07,
    rock: 0.12,
    pull: 0.1,
    cock: 0.15,
    strike: 0.11,
    bite: 0.13,
    settle: 0.16,
    carry: 0.22,
    lift: 0.18,
    stow: 0.18,
  };
  /** The cock after a draw off the pack, which comes up over the shoulder most of the way; and
   * the one from the hand, which comes all the way up from beside the hip as the climber stands
   * up on their front points under it (#372). */
  private static readonly QUICK_COCK = 0.09;
  private static readonly FULL_COCK = 0.28;
  /** The phases the tool is still on the pack in, only the hand moving. */
  private static readonly STRAPPED: ReadonlySet<Phase> = new Set<Phase>(["reach", "stow"]);
  /** Held ready in the hand: the grip beside the hip, a little forward, the shaft pitched forward
   * and the head turned out a little, the pick ahead. */
  private static readonly CARRIED = {
    grip: { x: 0.26, y: 1.05, z: -0.2 },
    pitch: 0.35,
    splay: 0.18,
  };
  /** Cocked to swing: the hand up over the shoulder and just outside it, so in the climber's own
   * view the sleeve stays at the side as the tool comes over (#372), the head dropped back behind
   * the neck. */
  private static readonly COCKED = {
    grip: { x: 0.24, y: 1.8, z: 0.1 },
    pitch: -1.95,
    splay: 0.05,
  };
  /** Coming off the pack over the shoulder, its head trailing down the back; the hand reaching
   * back for it there. */
  private static readonly DRAWN = { grip: { x: 0.14, y: 1.62, z: 0.17 }, pitch: -2.75, splay: 0 };
  /** In the ice: how far the shaft is pitched over, its grip out from the ice under its head, and
   * how much less a pick that bites poorly hangs; how far a sound pick's point goes into the ice,
   * and a poor one's. */
  private static readonly HANG = 0.2;
  private static readonly POOR_HANG = 0.06;
  private static readonly DEEP = 0.022;
  private static readonly SHALLOW = 0.006;
  /** Out of the ice: the handle lifted towards the ice about the pick's point, so its teeth let
   * go; rocked up and down about it, twice, backing out a little each time; then the head turned
   * back about the hand and the tool drawn back from the ice, the pick coming out along its
   * curve. Radians and metres. */
  private static readonly LEVER = { turn: -0.13 };
  private static readonly ROCK = { turn: 0.07, times: 2, out: 0.012 };
  private static readonly PULL = { back: 0.09, turn: -0.5 };
  /** The shaft's shudder as the pick strikes: how far, how many times a second, how fast it dies;
   * and how much harder brittle ice that bites poorly shakes it. */
  private static readonly SHUDDER = { radians: 0.05, hz: 17, seconds: 0.05, poor: 1.7 };
  /** How much further the shaft swings in under its head, and its point goes in, as the climber's
   * weight comes onto a pick: the teeth bedding in. */
  private static readonly SAG = { turn: 0.035, deeper: 0.003 };
  /** How the strike goes: the hand's way slowing to its end, the shaft's turn gathering speed,
   * so the head whips through. */
  private static readonly WHIP = 3.2;
  /** A pick to key on before any's known: above the right shoulder. */
  private static readonly SOMEWHERE: PickSeen = { at: new Vector3(0.2, 1.9, -0.34), poor: false };
  private static readonly RIGHT = new Vector3(1, 0, 0);
  private static readonly UP = new Vector3(0, 1, 0);
  private static readonly FORWARD = new Vector3(0, 0, 1);

  private place: ToolPlace = "pack";
  private pick: PickSeen | null = null;
  /** The pick it's coming out of, while it does. */
  private leaving: PickSeen | null = null;
  private move: Move | null = null;
  /** How it was keyed last frame: where a move that cuts in begins. */
  private last: Key | null = null;
  /** Whether its pick went in this frame, or came out; and how far the climber's weight is on it,
   * 0 to 1. */
  private struck = false;
  private freed = false;
  private load = 0;
  private readonly turnScratch = new Quaternion();
  private readonly quarter = new Quaternion().setFromAxisAngle(HandTool.UP, Math.PI / 2);

  constructor(
    readonly kind: ToolKind,
    /** The hand it's in: the left, −1, or the right, 1. */
    public side: 1 | -1,
    private readonly shape: ToolShape,
  ) {}

  /** Where it is, or where its move takes it. */
  get where(): ToolPlace {
    return this.move?.ends ?? this.place;
  }

  /** Whether it's shown: off the pack, or on its way off it or onto it in the hand. */
  get shown(): boolean {
    const { move } = this;
    if (move === null) {
      return this.place !== "pack";
    }
    return !HandTool.STRAPPED.has(HandTool.phaseAt(move).step.phase);
  }

  /** Whether a move is under way. */
  get moving(): boolean {
    return this.move !== null;
  }

  /** Whether its pick went into the ice this frame. */
  get hit(): boolean {
    return this.struck;
  }

  /** The pick it came out of this frame, rocked loose, or none. */
  get pulledOut(): PickSeen | null {
    return this.freed ? this.leaving : null;
  }

  /** How much the hand is on it, 0 to 1: none while it's strapped to the pack, all of it in the
   * hand or in the ice, and between while the hand reaches back over the shoulder for it on the
   * pack, or comes away once it's strapped on again. */
  get holding(): number {
    const { move } = this;
    if (move === null) {
      return this.place === "pack" ? 0 : 1;
    }
    const { step, share } = HandTool.phaseAt(move);
    if (step.phase === "reach") {
      return HandTool.smooth(share);
    }
    return step.phase === "stow" ? 1 - HandTool.smooth(share) : 1;
  }

  /** How far the climber's weight is coming onto it as it settles in the ice, 0 to 1. */
  get loading(): number {
    return this.load;
  }

  /** How much it's held where its pick is rather than where the hand is, 0 to 1: all of it in the
   * ice, its head whipping in over the strike, none in the hand. */
  get pinned(): number {
    const { move } = this;
    if (move === null) {
      return this.place === "ice" ? 1 : 0;
    }
    const { step, share } = HandTool.phaseAt(move);
    switch (step.phase) {
      case "strike":
        return share ** HandTool.WHIP;
      case "bite":
      case "settle":
      case "lever":
      case "rock":
        return 1;
      case "pull":
        return 1 - HandTool.smooth(share);
      default:
        return 0;
    }
  }

  /** How far up on their front points the climber is for its swing, 0 to 1 (#372): rising as
   * its pick comes out of the ice and it's cocked, all the way as it strikes, and sinking back
   * onto the tools as the new pick bites and takes their weight. None off a swing. */
  get swinging(): number {
    const { move } = this;
    const striking = move?.steps.findIndex(({ phase }) => phase === "strike") ?? -1;
    if (move === null || move.ends !== "ice" || striking < 0) {
      return 0;
    }
    const from = HandTool.until(move.steps, striking - 1);
    const struck = HandTool.until(move.steps, striking);
    const end = HandTool.until(move.steps, move.steps.length - 1);
    if (move.time < from) {
      return HandTool.smooth(move.time / Math.max(from, 1e-6));
    }
    if (move.time < struck) {
      return 1;
    }
    return 1 - HandTool.smooth((move.time - struck) / Math.max(end - struck, 1e-6));
  }

  /** The pick it's in, or on its way into. */
  get inIce(): PickSeen | null {
    return this.where === "ice" ? this.pick : null;
  }

  /** Swung into a pick: off the pack, out of the pick it was in, or from the hand. A swing on its
   * way that hasn't struck yet goes on to the new pick. */
  swingTo(pick: PickSeen): void {
    const { move } = this;
    const striking = move?.steps.findIndex(({ phase }) => phase === "strike") ?? -1;
    if (move !== null && move.ends === "ice" && striking >= 0) {
      if (move.time < HandTool.until(move.steps, striking)) {
        this.pick = pick;
        return;
      }
    }
    const steps: Step[] = [];
    if (this.where === "pack") {
      steps.push(HandTool.step("reach"), HandTool.step("draw"), {
        phase: "cock",
        seconds: HandTool.QUICK_COCK,
      });
    } else if (this.where === "ice") {
      this.leaving = HandTool.copied(this.pick);
      steps.push(...HandTool.OUT, HandTool.step("cock"));
    } else {
      steps.push({ phase: "cock", seconds: HandTool.FULL_COCK });
    }
    steps.push(HandTool.step("strike"), HandTool.step("bite"), HandTool.step("settle"));
    this.begin(steps, "ice");
    this.pick = pick;
  }

  /** Its pick in the ice where it is now, a little moved as the body does: no swing. */
  stayIn(pick: PickSeen): void {
    if (this.where === "ice") {
      this.pick = pick;
    }
  }

  /** Out of the ice into the hand, its pick gone from the ice without a swing: levered out. */
  release(): void {
    if (this.where !== "ice") {
      return;
    }
    this.leaving = HandTool.copied(this.pick);
    this.begin([...HandTool.OUT, HandTool.step("carry")], "hand");
  }

  /** The pick it's coming out of, where it is now, and the way into the ice there, a little
   * moved and turned as the body does. */
  leaveFrom(at: Vector3, into?: Vector3): void {
    const { leaving } = this;
    if (leaving === null) {
      return;
    }
    leaving.at.copy(at);
    if (into !== undefined) {
      leaving.into?.copy(into);
    }
  }

  /** Off the pack into the hand, ready. */
  draw(): void {
    if (this.where !== "pack") {
      return;
    }
    this.begin([HandTool.step("reach"), HandTool.step("draw"), HandTool.step("carry")], "hand");
  }

  /** Back onto the pack from the hand. */
  stow(): void {
    if (this.where !== "hand") {
      return;
    }
    this.begin([HandTool.step("lift"), HandTool.step("stow")], "pack");
  }

  /** `seconds` on: its move run on. */
  advance(seconds: number): void {
    this.struck = false;
    this.freed = false;
    const { move } = this;
    if (move === null) {
      return;
    }
    const before = move.time;
    move.time += seconds;
    const passed = (phase: Phase): boolean => {
      const index = move.steps.findIndex((step) => step.phase === phase);
      const end = index < 0 ? Infinity : HandTool.until(move.steps, index);
      return before < end && move.time >= end;
    };
    this.struck = passed("strike");
    // Rocked loose, the pick comes out of the ice.
    this.freed = passed("rock");
    if (move.time >= HandTool.until(move.steps, move.steps.length - 1)) {
      this.place = move.ends;
      this.move = null;
    }
  }

  /**
   * Where it is this frame, in the climber's frame: its pose, put in `into`; and where the hand
   * holds it, its grip, or none on the pack. `wall` is the way into the ice in front of the
   * climber, a length of 1. Its pick in the ice is where it was last told it is.
   */
  pose(wall: Vector3, into: ToolPose): ToolPose | null {
    const { move } = this;
    let key: Key;
    this.load = 0;
    if (move === null) {
      key = this.rest(wall);
    } else {
      const { index, share, into: time } = HandTool.phaseAt(move);
      const step = move.steps[index] ?? HandTool.step("settle");
      const start = move.start ?? this.last ?? this.rest(wall);
      move.start = start;
      const previous = move.steps[index - 1];
      const from = previous === undefined ? start : this.keyOf(previous.phase, wall);
      const { SHUDDER } = HandTool;
      const shudder =
        step.phase === "bite"
          ? SHUDDER.radians *
            (this.pick?.poor === true ? SHUDDER.poor : 1) *
            Math.exp(-time / SHUDDER.seconds) *
            Math.sin(2 * Math.PI * SHUDDER.hz * time)
          : 0;
      const to = this.keyOf(step.phase, wall, shudder, share);
      key =
        step.phase === "bite" || step.phase === "rock"
          ? to
          : HandTool.mix(from, to, share, step.phase);
      if (step.phase === "bite") {
        this.load = HandTool.smooth(share);
      } else if (step.phase === "settle") {
        this.load = 1;
      }
    }
    this.last = key;
    if (this.holding <= 0) {
      return null;
    }
    into.grip.copy(key.grip);
    this.turnOf(key, into.turn);
    return into;
  }

  /**
   * Where it rests in the ice once the climber's weight is on it, its teeth bedded in, in the
   * climber's frame: at its pick, or at the one it's coming out of with `leaving`, its pose put in
   * `into`; none with no such pick. Where the ice is cut is found along the blade there, where it
   * stays while the pick is in.
   */
  settled(wall: Vector3, into: ToolPose, leaving = false): ToolPose | null {
    const pick = leaving ? this.leaving : this.pick;
    if (pick === null) {
      return null;
    }
    const { SAG } = HandTool;
    const key = this.planted(wall, pick, SAG.turn, SAG.deeper);
    into.grip.copy(key.grip);
    this.turnOf(key, into.turn);
    return into;
  }

  /** Where it rests with no move: in the ice at its pick, in the hand ready, or on the pack, the
   * hand reaching back to it. */
  private rest(wall: Vector3): Key {
    return this.keyOf(
      this.place === "ice" ? "settle" : this.place === "hand" ? "carry" : "reach",
      wall,
    );
  }

  /** The key a phase ends on: `shudder` is how far the shaft is shaken off it as it bites, and
   * `share` how far through the phase it is, for a rock, which is keyed all the way through. */
  private keyOf(phase: Phase, wall: Vector3, shudder = 0, share = 1): Key {
    const { LEVER, ROCK, PULL, SAG } = HandTool;
    switch (phase) {
      case "reach":
      case "stow":
      case "draw":
      case "lift":
        return this.sided(HandTool.DRAWN);
      case "cock":
        return this.sided(HandTool.COCKED);
      case "carry":
        return this.sided(HandTool.CARRIED);
      case "lever":
        return this.planted(wall, this.leaving, LEVER.turn);
      case "rock": {
        // Up and down about the pick's point, backing out of the ice as it loosens.
        const rocking = Math.sin(2 * Math.PI * ROCK.times * share) * ROCK.turn;
        return this.planted(wall, this.leaving, LEVER.turn + rocking, -ROCK.out * share);
      }
      case "pull": {
        const loose = this.planted(wall, this.leaving, LEVER.turn, -ROCK.out);
        return {
          grip: loose.grip.clone().addScaledVector(this.leaving?.into ?? wall, -PULL.back),
          pitch: loose.pitch + PULL.turn,
          splay: loose.splay,
        };
      }
      case "strike":
      case "bite":
        return this.planted(wall, this.pick, shudder);
      case "settle":
        return this.planted(wall, this.pick, SAG.turn, SAG.deeper);
    }
  }

  /** A key for the hand on its side: the left's mirrors the right's. */
  private sided(key: {
    readonly grip: { readonly x: number; readonly y: number; readonly z: number };
    readonly pitch: number;
    readonly splay: number;
  }): Key {
    const { grip, pitch, splay } = key;
    return { grip: new Vector3(grip.x * this.side, grip.y, grip.z), pitch, splay };
  }

  /** In the ice at a pick: the pick's point a little into the ice, the shaft hanging under its
   * head, out from the ice at the grip, and where the grip is for that; turned `turn` further
   * about the point, and the point `deeper` further in. All of it turned down with the ice: into
   * a face in front of the climber as it is, into the ground over a face's lip a right angle
   * further, the shaft lying back over it towards them. */
  private planted(wall: Vector3, at: PickSeen | null, turn: number, deeper = 0): Key {
    const pick = at ?? this.pick ?? HandTool.SOMEWHERE;
    const into = pick.into ?? wall;
    const pitch = (pick.poor ? HandTool.POOR_HANG : HandTool.HANG) + HandTool.tilt(into) + turn;
    const key = { grip: new Vector3(), pitch, splay: 0 };
    const tip = pick.at
      .clone()
      .addScaledVector(into, (pick.poor ? HandTool.SHALLOW : HandTool.DEEP) + deeper);
    // From the pick's point back down to the grip, in the tool's own frame, turned.
    const { shape } = this;
    const back = new Vector3(shape.tip.x, shape.tip.y - shape.grip, 0).applyQuaternion(
      this.turnOf(key, this.turnScratch),
    );
    key.grip.copy(tip).sub(back);
    return key;
  }

  /** How far the way into the ice at a pick is turned down from straight ahead of the climber,
   * about their right, in radians: none into a face in front of them, a right angle into the
   * ground over its lip. */
  private static tilt(into: Vector3): number {
    return Math.atan2(-into.y, -into.z);
  }

  /** The tool's frame in the climber's for a key: its pick ahead of them and its shaft up, then
   * pitched over about their right and its head turned out to its side. */
  private turnOf({ pitch, splay }: Key, into: Quaternion): Quaternion {
    return into
      .setFromAxisAngle(HandTool.FORWARD, -splay * this.side)
      .multiply(this.turnScratchX(-pitch))
      .multiply(this.quarter);
  }

  private readonly pitched = new Quaternion();

  private turnScratchX(angle: number): Quaternion {
    return this.pitched.setFromAxisAngle(HandTool.RIGHT, angle);
  }

  private begin(steps: readonly Step[], ends: ToolPlace): void {
    this.move = { steps, time: 0, start: this.last, ends };
  }

  private static step(phase: Phase): Step {
    return { phase, seconds: HandTool.SECONDS[phase] };
  }

  /** A pick of its own, apart from the one it was told of, whose point may move on. */
  private static copied(pick: PickSeen | null): PickSeen | null {
    if (pick === null) {
      return null;
    }
    const { at, poor, into } = pick;
    return into === undefined
      ? { at: at.clone(), poor }
      : { at: at.clone(), poor, into: into.clone() };
  }

  /** Out of the ice: levered, rocked loose and pulled back. */
  private static readonly OUT: readonly Step[] = [
    HandTool.step("lever"),
    HandTool.step("rock"),
    HandTool.step("pull"),
  ];

  /** When a move's step `index` ends, from its start. */
  private static until(steps: readonly Step[], index: number): number {
    let time = 0;
    for (let step = 0; step <= index; step += 1) {
      time += steps[step]?.seconds ?? 0;
    }
    return time;
  }

  /** Which step a move is in, how far through it, and how long it has been in it. */
  private static phaseAt(move: Move): { index: number; share: number; into: number; step: Step } {
    let start = 0;
    for (const [index, step] of move.steps.entries()) {
      if (move.time < start + step.seconds || index === move.steps.length - 1) {
        const into = Math.max(move.time - start, 0);
        return { index, share: Math.min(into / step.seconds, 1), into, step };
      }
      start += step.seconds;
    }
    const step = move.steps[0] ?? HandTool.step("carry");
    return { index: 0, share: 1, into: 0, step };
  }

  /** Between two keys: the strike's hand slowing to its end and its shaft gathering speed, so the
   * head whips through; any other phase eased at both ends. */
  private static mix(from: Key, to: Key, share: number, phase: Phase): Key {
    const way = phase === "strike" ? 1 - (1 - share) ** HandTool.WHIP : HandTool.smooth(share);
    const turn = phase === "strike" ? share ** HandTool.WHIP : HandTool.smooth(share);
    return {
      grip: from.grip.clone().lerp(to.grip, way),
      pitch: from.pitch + (to.pitch - from.pitch) * turn,
      splay: from.splay + (to.splay - from.splay) * turn,
    };
  }

  private static smooth(share: number): number {
    const clamped = Math.min(Math.max(share, 0), 1);
    return clamped * clamped * (3 - 2 * clamped);
  }
}
