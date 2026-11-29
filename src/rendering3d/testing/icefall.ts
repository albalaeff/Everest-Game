import { KnowledgeBase } from "../../content/knowledge-base";
import { KNOWLEDGE_FILES } from "../../content/knowledge-files";
import { Mountain } from "../../content/mountain";
import type { SlopePhysics } from "../../physics";
import type { CampStretch, TentSizes } from "../../rendering/camp-signs";
import type { PartStretch } from "../../rendering/glacier";
import { Expedition } from "../../simulation";
import { GlacierShape } from "../glacier-shape";
import { TentForm } from "../tent-form";
import { TentPitch } from "../tent-pitch";
import { Trail } from "../trail";

/** The Icefall as the game sets off on it, for the 3D picture's tests: the route's own ground,
 * ropes and ladders, laid by the physics, and the trail, the camps' tents and the glacier's shape
 * built on them as the scene builds them, its ground levelled under the tents. */
export class IcefallForTests {
  static readonly SEED = 311;

  readonly physics: SlopePhysics;
  readonly parts: readonly PartStretch[];
  readonly trail: Trail;
  readonly shape: GlacierShape;
  readonly camps: readonly CampStretch[];
  readonly sizes: TentSizes;
  readonly form: TentForm;
  readonly pitch: TentPitch;

  constructor() {
    const mountain = new Mountain(new KnowledgeBase(KNOWLEDGE_FILES));
    const rules = mountain.rules();
    Expedition.start(mountain.scenario(1, undefined, undefined, false), rules.all);
    this.physics = rules.physics;
    this.parts = mountain.route.parts;
    this.trail = new Trail(this.physics.terrain.points.at(-1)?.[0] ?? 0);
    this.shape = new GlacierShape(
      this.physics.terrain,
      this.trail,
      this.parts,
      this.physics.ice,
      IcefallForTests.SEED,
    );
    this.camps = mountain.route.camps;
    this.sizes = mountain.tents.sizes;
    this.form = new TentForm(this.sizes);
    this.pitch = new TentPitch(
      this.physics.terrain,
      this.trail,
      this.camps,
      this.form,
      this.shape,
      IcefallForTests.SEED,
      this.sizes.dome.width,
    );
    this.shape.level(this.pitch.pads);
  }
}
