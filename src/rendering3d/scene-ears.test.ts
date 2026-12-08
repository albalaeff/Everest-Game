import { PerspectiveCamera, Vector3 } from "three";
import { describe, expect, it } from "vitest";

import type { Blade, StrikeSink } from "./climber-tools";
import { SceneEars } from "./scene-ears";
import type {
  BreathingBody,
  HeardAir,
  HeardBreath,
  HeardHazard,
  HeardRope,
  HeardStep,
  HeardStrike,
  SceneListener,
} from "./scene-ears";
import type { Footfall } from "./underfoot";

/** Keeps everything it hears. */
class Heard implements SceneListener {
  readonly steps: HeardStep[] = [];
  readonly strikes: HeardStrike[] = [];
  readonly ropes: HeardRope[] = [];
  readonly hazards: HeardHazard[] = [];
  readonly breaths: HeardBreath[] = [];
  readonly airs: HeardAir[] = [];

  stepped(step: HeardStep): void {
    this.steps.push(step);
  }

  struck(strike: HeardStrike): void {
    this.strikes.push(strike);
  }

  roped(rope: HeardRope): void {
    this.ropes.push(rope);
  }

  hazard(hazard: HeardHazard): void {
    this.hazards.push(hazard);
  }

  breathed(breath: HeardBreath): void {
    this.breaths.push(breath);
  }

  heard(_seconds: number, air: HeardAir): void {
    this.airs.push(air);
  }
}

/** Keeps the picks it's told of. */
class Ice implements StrikeSink {
  readonly told: string[] = [];

  struck(_blade: Blade, poor: boolean): void {
    this.told.push(poor ? "poor" : "strike");
  }

  pulled(): void {
    this.told.push("pull");
  }
}

/** Ears at head height at the world's middle, looking up the valley (towards −z). */
function listening(): { ears: SceneEars; heard: Heard } {
  const camera = new PerspectiveCamera();
  camera.position.set(0, 1.6, 0);
  const ears = new SceneEars();
  const heard = new Heard();
  ears.listen(heard);
  ears.place(camera);
  return { ears, heard };
}

function footfall(overrides: Partial<Footfall> = {}): Footfall {
  return {
    own: false,
    foot: 0,
    at: { x: 3, y: 0, z: -4 },
    heading: 0,
    slope: 0,
    footing: "snow",
    sink: 0.02,
    pace: 1,
    ...overrides,
  };
}

const BREATHING: BreathingBody = {
  altitude: 5400,
  tiredness: "fresh",
  moving: true,
  masked: false,
  heard: true,
};

describe("The player's ears in the 3D picture (#371)", () => {
  it("hears another's boot from where it came down, and their own under them", () => {
    const { ears, heard } = listening();

    ears.stepped(footfall(), 0.4);
    ears.stepped(footfall({ own: true, foot: 1, at: { x: 0.1, y: 0, z: 0 } }), 0.4);

    const [theirs, own] = heard.steps;
    expect(theirs?.distance).toBeCloseTo(Math.hypot(3, 1.6, 4), 5);
    expect(theirs?.pan).toBeCloseTo(3 / Math.hypot(3, 1.6, 4), 5);
    expect(theirs?.softness).toBe(0.4);
    expect(own?.own).toBe(true);
    expect(own?.pan).toBe(0.06);
  });

  it("tells the ice and the ears of each pick, and the ears once they're placed", () => {
    const { ears, heard } = listening();
    const ice = new Ice();
    const picks = ears.picksInto(ice);
    const blade: Blade = {
      from: new Vector3(-0.5, 1.6, -0.6),
      point: new Vector3(-0.5, 1.5, -0.7),
      flat: new Vector3(1, 0, 0),
    };

    picks.struck(blade, false, true);
    picks.struck(blade, true, true);
    picks.pulled(blade, true);
    expect(ice.told).toEqual(["strike", "poor", "pull"]);
    expect(heard.strikes).toEqual([]);
    ears.gear([{ own: false, kind: "clip", at: { x: -2, y: 1, z: 0 } }]);

    expect(heard.strikes.map(({ kind }) => kind)).toEqual(["strike", "poor", "pull"]);
    expect(heard.strikes[0]?.pan).toBeLessThan(0);
    expect(heard.ropes).toEqual([
      { own: false, distance: Math.hypot(2, 0.6), pan: -2 / Math.hypot(2, 0.6), kind: "clip" },
    ]);
    ears.gear([]);
    expect(heard.strikes).toHaveLength(3);
  });

  it("breathes out at the middle of each breath and in at its end, harder on the move", () => {
    const { ears, heard } = listening();

    for (let frame = 0; frame < 60 * 23; frame += 1) {
      ears.breathe(1 / 60, BREATHING);
    }
    const walking = heard.breaths.length;
    expect(heard.breaths.slice(0, 4).map(({ out }) => out)).toEqual([true, false, true, false]);
    heard.breaths.length = 0;
    for (let frame = 0; frame < 60 * 23; frame += 1) {
      ears.breathe(1 / 60, { ...BREATHING, moving: false });
    }

    // A breath every 2.3 s walking at 5,400 m, every 3.8 s standing.
    expect(walking).toBe(20);
    expect(heard.breaths.length).toBeLessThan(14);
    expect(heard.breaths[0]?.hard ?? 1).toBeLessThan(0.2);
  });

  it("hears no breath from a body that's dead or asleep", () => {
    const { ears, heard } = listening();

    for (let frame = 0; frame < 600; frame += 1) {
      ears.breathe(1 / 60, { ...BREATHING, heard: false });
    }

    expect(heard.breaths).toEqual([]);
  });

  it("hears a hazard where its zone is, and the air each frame", () => {
    const { ears, heard } = listening();

    ears.hazard({ zone: "popcorn", kind: "serac", phase: "warning" }, { x: 0, y: 21.6, z: -20 });
    ears.air(0.016, {
      wind: 0.3,
      blowing: 0,
      inside: 0,
      stove: false,
      tent: null,
      warmth: 0.5,
      asleep: false,
    });

    expect(heard.hazards).toEqual([
      { own: false, distance: Math.hypot(20, 20), pan: 0, kind: "serac", phase: "warning" },
    ]);
    expect(heard.airs).toHaveLength(1);
  });
});
