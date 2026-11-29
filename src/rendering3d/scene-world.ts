import type { Lamps, SlopePhysics } from "../physics";
import type { CampStretch, TentSizes } from "../rendering/camp-signs";
import type { PartStretch } from "../rendering/glacier";
import type {
  ClimberId,
  HandView,
  MountainClock,
  ObjectiveHazards,
  SkyTurn,
  TentView,
} from "../simulation";

/** The devices in the climbers' hands (#271): what each climber has out. */
export interface Hands {
  hand(id: ClimberId): HandView;
}

/** What the 3D picture draws, and reads each frame: the expedition's rules and who's on the
 * route. */
export interface SceneWorld {
  readonly physics: SlopePhysics;
  readonly hazards: ObjectiveHazards;
  readonly clock: MountainClock;
  /** Whose headlamps are lit (#196): a dead one throws no light. */
  readonly lamps: Lamps;
  readonly camps: readonly CampStretch[];
  /** The tents' sizes, the knowledge base's (#258). */
  readonly tentSizes: TentSizes;
  /** The route's parts, where the ground's ice and snow change (#168). */
  readonly parts: readonly PartStretch[];
  readonly climbers: readonly ClimberId[];
  readonly player: ClimberId;
  /** The climbers an agent steers: the Sherpa, in his blue suit (#212). */
  readonly npcs: readonly ClimberId[];
  /** The sky as it turns from one weather to the next (#272): the hazards' weather, steady,
   * where there's no weather to turn. */
  readonly weather?: { readonly turn: SkyTurn };
  /** The devices in the climbers' hands (#271): the figure holds what its climber took out. */
  readonly devices?: Hands;
  /** The tent a climber is in, and what they do there (#314): the 3D picture draws it. */
  readonly tents?: { tent(id: ClimberId): TentView | null };
}
