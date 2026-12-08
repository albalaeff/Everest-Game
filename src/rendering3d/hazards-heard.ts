import type { HazardKind, Strike, Warning } from "../simulation";

/** A hazard of the route heard to go (#371): its zone, its kind, and whether it begins to go or
 * comes down. */
export interface HazardGoing {
  readonly zone: string;
  readonly kind: HazardKind;
  readonly phase: "warning" | "falling";
}

/** The hazards as the simulation has them now: the zones going, and every one come down. */
export interface HazardsNow {
  readonly warnings: readonly Warning[];
  readonly strikes: readonly Strike[];
}

/** A warning heard: the steps since, and whether its fall has been heard too. */
interface Told {
  since: number;
  fell: boolean;
}

/**
 * The route's hazards as they're heard to go (#371), from the simulation's: each warning once,
 * as it begins, a serac's crack or a slab's; its fall as what falls breaks off (`Warning.breaks`)
 * or, where nothing breaks off first, as it comes down (a `Strike`); a zone come down with no
 * warning heard, at once. Its clock is the game's steps, as `HazardDrawing`'s is, so the fall is
 * heard as the game's breaks. What came down before the picture opened isn't heard.
 */
export class HazardsHeard {
  private readonly told = new Map<string, Told>();
  private struck: number | null = null;

  /** What's new to hear, the frame having taken `taken` steps. */
  hear({ warnings, strikes }: HazardsNow, taken: number): readonly HazardGoing[] {
    const heard: HazardGoing[] = [];
    const live = new Set<string>();
    for (const { zone, kind, began, breaks } of warnings) {
      const key = `${zone}@${began}`;
      live.add(key);
      let told = this.told.get(key);
      if (told === undefined) {
        told = { since: 0, fell: false };
        this.told.set(key, told);
        heard.push({ zone, kind, phase: "warning" });
      } else {
        told.since += taken;
      }
      if (!told.fell && breaks !== undefined && told.since >= breaks - began) {
        told.fell = true;
        heard.push({ zone, kind, phase: "falling" });
      }
    }
    for (const { zone, kind } of strikes.slice(this.struck ?? strikes.length)) {
      const warned = [...this.told].filter(([key]) => key.startsWith(`${zone}@`));
      const waiting = warned.find(([, told]) => !told.fell);
      if (waiting !== undefined) {
        waiting[1].fell = true;
      }
      if (waiting !== undefined || warned.length === 0) {
        heard.push({ zone, kind, phase: "falling" });
      }
    }
    this.struck = strikes.length;
    for (const key of [...this.told.keys()]) {
      if (!live.has(key)) {
        this.told.delete(key);
      }
    }
    return heard;
  }
}
