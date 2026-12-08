import { Color, PerspectiveCamera, Scene, Vector3, WebGLRenderer } from "three";

import type { Point } from "../physics";
import { Atmosphere } from "../rendering/atmosphere";
import type { GraphicsQuality } from "../rendering/graphics-quality";
import type { SceneWorld } from "../rendering/slope-scene";
import type { BetweenSteps } from "../rendering/stepped-points";
import type { DeviceKind, Hand, SkyTurn, Tiredness, Tool } from "../simulation";
import { Camps } from "./camps";
import type { Outfit } from "./climber-figure";
import { ClimberBody } from "./climber-body";
import { ClimberTools } from "./climber-tools";
import { Climbers } from "./climbers";
import { ClothMaps } from "./cloth-maps";
import { FaceMaterial } from "./face-material";
import { FigureMaterial } from "./figure-material";
import { FirstPersonLook } from "./first-person-look";
import { FixedLines } from "./fixed-lines";
import { Footprints } from "./footprints";
import { FreeFlight } from "./free-flight";
import { FreeFooting, PlayerFooting } from "./free-footing";
import { GarmentMaterial } from "./garment-material";
import { GarmentModels } from "./garment-models";
import { GearModels } from "./gear-models";
import { GlacierGround } from "./glacier-ground";
import type { DrawnGround } from "./glacier-ground";
import { GlacierShape } from "./glacier-shape";
import { GlowMaterial } from "./glow-material";
import { GroundMaterial } from "./ground-material";
import type { HandModel } from "./glove-hand";
import { HazardsHeard } from "./hazards-heard";
import type { HazardGoing } from "./hazards-heard";
import { HeadModel } from "./head-model";
import { HeldDevices } from "./held-devices";
import { IceAim } from "./ice-aim";
import { IceReach } from "./ice-reach";
import { IceMark } from "./ice-mark";
import type { MarkBite } from "./ice-mark";
import { IceStrikes, StrikeKick } from "./ice-strikes";
import { KickedSnow } from "./kicked-snow";
import { KitMaterial } from "./kit-material";
import { Models } from "./models";
import { OwnHands } from "./own-hands";
import { RopeGloves } from "./rope-gloves";
import { RopeHardware } from "./rope-hardware";
import { RopeMaterial } from "./rope-material";
import { RopeWorld } from "./rope-world";
import { RouteKit } from "./route-kit";
import { SceneEars } from "./scene-ears";
import type { HeardAir, SceneListener } from "./scene-ears";
import { SceneLight } from "./scene-light";
import { SeracField } from "./serac-field";
import { Sharpness } from "./sharpness";
import { SkyDome } from "./sky-dome";
import { SkyShare } from "./sky-share";
import { SteadyEyes } from "./steady-eyes";
import { SunShadows } from "./sun-shadows";
import { TentForm } from "./tent-form";
import type { KitState } from "./tent-kit";
import { TentPitch } from "./tent-pitch";
import { TentWay } from "./tent-way";
import type { Passage, Passing } from "./tent-way";
import { TextureBaker } from "./texture-baker";
import { ToolHands } from "./tool-hand";
import { Trail } from "./trail";
import type { Spot } from "./trail";
import { Underfoot } from "./underfoot";
import type { Footfall } from "./underfoot";
import { ValleyWalls } from "./valley-walls";

/** Where the player's look meets the ice within reach (#344): the swing a click makes there,
 * the point of the world the look meets, and the way out of the ice there, a length of 1. */
interface IcePick {
  readonly swing: Pick<Tool, "tool" | "x" | "y">;
  readonly world: Vector3;
  readonly out: Vector3;
}

/**
 * The Icefall in 3D, seen through the climber's own eyes (#311): a three.js picture in the
 * page's `#slope`, beside the 2D `SlopeScene` and answering the same calls, so the page runs
 * either. It reads the same world, the physics, the clock, the hazards and the body, and holds
 * no game state: what it owns is the picture's own, the ground's meshes, the light, where the
 * head is turned, and its seconds.
 */
export class IcefallScene {
  /** The level's own seed: the same Icefall on every climb, as a place is. */
  private static readonly LEVEL_SEED = 311;
  /** A climber's reach with a tool: how far ahead of their feet, in metres, the crampons go in,
   * looking down at their boots, and how low the head tips, in radians, before the hand goes to
   * them; how far past a face's lip a pick is planted to top out over it, as Pemba's is; and how
   * square to a face of ice they look, the cosine of the angle off it, to swing at it. */
  private static readonly ARM = {
    AHEAD: 0.3,
    FEET: -0.9,
    OVER_LIP: IceReach.OVER_LIP,
    FACING: 0.45,
  };
  /** How bright the training's mark on the ice is, by its own light (#344). */
  private static readonly MARK_LIGHT = 1.4;
  /** How wide the climber sees, in degrees up and down. */
  private static readonly FIELD_OF_VIEW = 68;
  /** How dark it has to be for a tent's lantern to be on, as the headlamps' share, the 2D
   * tent's; and how fast the eyes shut and open, a second. */
  private static readonly LANTERN_FROM = 0.3;
  private static readonly EYELIDS = 1.6;
  /** How much higher a device is held sat in a tent, in metres, clear of the tent's panel along
   * the bottom of the screen (#326). */
  private static readonly ABOVE_THE_PANEL = 0.05;
  /** Where over a tent its door's pin goes, in its own frame: up and out of its door. */
  private static readonly OVER_TENT = { up: 1.05, out: 0.2 };
  /** How far ahead the flying camera looks for the ground its shadows are drawn round, and in
   * steps of how many metres, and the wide shadow map's half-width it stays within. */
  private static readonly SHADED = { REACH: 160, STEP: 4, HALF: 95 };
  /** Which way the wind blows the ropes, level: up the valley, as it does by day, and a little
   * across it (#329). */
  private static readonly WIND = new Vector3(0.45, 0, -0.9);
  /** Where a hazard is heard from over the middle of its zone, in metres up (#371): a serac's
   * top, an avalanche's slab and a cornice high on the valley's walls, a snow bridge in the
   * trail. */
  private static readonly FALLS_FROM = { serac: 15, avalanche: 250, cornice: 120, crevasse: 0 };
  /** How far off a tent's cloth is heard in the wind, in metres, and how high its crest is. */
  private static readonly TENT_HEARD = { far: 40, up: 0.8 };
  /** How often the player's tiredness is read again for their breath, in seconds. */
  private static readonly TIREDNESS_SECONDS = 1;

  readonly look = new FirstPersonLook();
  /** The player's eyes as the camera carries them, a jolt of the body's smoothed away. */
  private readonly steady = new SteadyEyes();
  /** Where the player stands across the glacier, off the trail or on it: the first person's
   * pushes step it, as far as the ground lets them. */
  readonly footing: PlayerFooting;
  /** The god mode's camera, when it flies off the climber's eyes (#330). */
  readonly flight = new FreeFlight((x, z) => this.groundAt(x, z));
  private readonly scene = new Scene();
  private readonly camera = new PerspectiveCamera(IcefallScene.FIELD_OF_VIEW, 1, 0.08, 12000);
  private readonly light = new SceneLight();
  private readonly trail: Trail;
  private readonly eye = new Vector3();
  /** Where the player's eyes are as they aim a tool, the way they look, the point of the ice the
   * look meets, the way out of the ice there, and where the pick would go. */
  private readonly aimed = new Vector3();
  /** How high up a face of ice the player's picks go, as the physics says they bite (#372). */
  private readonly reach = new IceReach({
    point: (along) => this.world.physics.terrain.point(along),
    bite: (at) =>
      this.world.physics.pickBite(this.world.player, { tool: "ice-axe", x: at.x, y: at.y }),
  });
  private readonly toward = new Vector3();
  private readonly gazed = new Vector3();
  private readonly outOfIce = new Vector3();
  private readonly marked = new Vector3();
  /** The training's mark where the next pick would go (#344), and whether the page shows it. */
  private mark: IceMark | null = null;
  private marking = false;
  /** What the picks do to the ice, its scars, chips and powder, and the jolt the player's own
   * strikes give their eyes. */
  private strikes: IceStrikes | null = null;
  /** The jolt of the player's own strikes, none with motion reduced (#372). */
  private readonly kick: StrikeKick;
  /** Where the ground is that the flying camera looks at, and a point on the way to it. */
  private readonly seenGround = new Vector3();
  private readonly ray = new Vector3();
  private readonly gaze = new Vector3();
  /** The glacier's shape, once the level is built: how high its ground is; and that ground as
   * it's drawn, which is what the flying camera keeps over where it's cut. */
  private shape: GlacierShape | null = null;
  private drawn: DrawnGround | null = null;
  /** Where the player's body was turned when the camera took off, and whether it flew last
   * frame. */
  private bodyYaw = 0;
  private flew = false;
  private renderer: WebGLRenderer | null = null;
  private shadows: SunShadows | null = null;
  private sky: SkyDome | null = null;
  private kit: RouteKit | null = null;
  /** The ropes' physics, and how a rope is drawn (#329). */
  private ropes: RopeWorld | null = null;
  private ropeMaterial: RopeMaterial | null = null;
  private climbers: Climbers | null = null;
  /** What the boots come down on, their prints in the snow and the snow they kick up (#352);
   * who hears each boot put down, and how many have been. */
  private underfoot: Underfoot | null = null;
  private footprints: Footprints | null = null;
  private kicked: KickedSnow | null = null;
  private steps = 0;
  /** The player's last boot put down, and whether it left a print. */
  private lastStep: Footfall | null = null;
  private printed = false;
  /** The player's ears (#371): what the picture's sounds are told to, the hazards as they're
   * heard to go, and the player's tiredness as their breath last read it, and how long ago. */
  private readonly ears = new SceneEars();
  private readonly hazardsHeard = new HazardsHeard();
  private tiredness: Tiredness = "fresh";
  private tirednessRead = Number.POSITIVE_INFINITY;
  /** Where a boot kicked its front points into a face, the middle of its sole (#372). */
  private readonly sole = new Vector3();
  /** The camps' tents (#314), where they stand, and the player's way in and out of them. */
  private camps: Camps | null = null;
  private pitch: TentPitch | null = null;
  private readonly form: TentForm;
  private readonly tentWay = new TentWay();
  private passing: Passing | null = null;
  /** How far the eyes are shut, asleep in a tent; what the tent last had in it; and the gas it
   * had when they came in. */
  private shut = 0;
  private kitState: KitState = {
    burning: false,
    steam: 0,
    home: false,
    meals: 0,
    canisters: 0,
    lit: false,
  };
  private gasAtFirst: number | null = null;
  /** The device in the player's hand (#326), the caps its face holds down and the meter's
   * impeller's turns a second, as the page last said. */
  private held: HeldDevices | null = null;
  private pressed: readonly string[] = [];
  private turns = 0;
  private atmosphere: Atmosphere;
  private sharpness: Sharpness;
  private devicePixelRatio = 1;
  private covered = false;
  private frames = 0;
  private seconds = 0;
  private triangles = 0;
  /** The milliseconds of a frame the page's own code takes, the game's steps and the picture's
   * orders to the graphics card: lately, and at the longest lately. */
  private busy = 0;
  private busiest = 0;

  constructor(
    private readonly host: HTMLElement,
    private readonly world: SceneWorld,
    private quality: GraphicsQuality,
  ) {
    const span = world.physics.terrain.points.at(-1)?.[0] ?? 0;
    this.trail = new Trail(span);
    this.footing = new PlayerFooting(world.physics, world.player);
    this.atmosphere = Atmosphere.at(world.clock.timeOfDay, this.turning, this.altitude);
    this.camera.layers.enable(SunShadows.CLIMBERS);
    this.camera.layers.enable(SunShadows.SKY);
    this.camera.rotation.order = "YXZ";
    this.sharpness = new Sharpness(quality.name);
    this.form = new TentForm(world.tentSizes);
    const still = host.ownerDocument.defaultView?.matchMedia("(prefers-reduced-motion: reduce)");
    this.kick = new StrikeKick(still?.matches ?? false);
  }

  /** Opens the canvas in the host and builds the level, with the models that load in time:
   * false when the browser can't draw. */
  async open(window: Window): Promise<boolean> {
    let renderer: WebGLRenderer;
    try {
      renderer = new WebGLRenderer({ antialias: true, powerPreference: "high-performance" });
    } catch {
      return false;
    }
    this.renderer = renderer;
    this.devicePixelRatio = window.devicePixelRatio;
    this.resize(renderer);
    renderer.autoClear = true;
    this.host.append(renderer.domElement);
    window.addEventListener("resize", () => {
      this.devicePixelRatio = window.devicePixelRatio;
      this.resize(renderer);
    });
    this.look.listen(renderer.domElement, window.document);
    // The places' models are fetched while the level is made, as the climbers' are.
    await this.build(
      renderer,
      Models.load(
        import.meta.env.BASE_URL,
        [...Models.ROCKS, Models.PACK, Models.TOOL, Models.HAND],
        this.light,
      ),
    );
    this.look.face(this.trail.heading(this.world.physics.climber(this.world.player).x));
    return true;
  }

  /** Runs `frame` before each frame is drawn, with the real seconds since the last one and the
   * browser's clock. */
  eachFrame(frame: (seconds: number, nowMilliseconds: number) => void): void {
    let last: number | null = null;
    this.renderer?.setAnimationLoop((now: number) => {
      const began = performance.now();
      frame(last === null ? 0 : (now - last) / 1000, now);
      last = now;
      const took = performance.now() - began;
      this.busy += (took - this.busy) * 0.05;
      this.busiest = Math.max(this.busiest * 0.995, took);
    });
  }

  /** Another level of the graphics setting: the picture as sharp as it allows from now, and
   * the towers and the shadows as fine as it allows from the next time the level is opened. */
  setQuality(quality: GraphicsQuality, devicePixelRatio: number): void {
    this.quality = quality;
    this.sharpness = new Sharpness(quality.name);
    this.devicePixelRatio = devicePixelRatio;
    if (this.renderer !== null) {
      this.resize(this.renderer);
    }
  }

  /** A frame, `between` the steps: the eye where the climber is drawn, looking where the head
   * is turned, the light by the clock and the weather, and the picture drawn. */
  draw(seconds: number, between: BetweenSteps): void {
    const { renderer, world } = this;
    if (renderer === null || this.covered) {
      return;
    }
    this.seconds += seconds;
    if (this.sharpness.frame(seconds)) {
      this.resize(renderer);
    }
    const passing = this.passTents(seconds);
    // Flying, the player's body stays turned as it was, and is seen whole, head and all.
    const { flying } = this.flight;
    // The head turns no further round than the body it's on lets it: flying, carried into a
    // tent, or falling, the body tumbling under it (#375), nothing holds it.
    const { climbers } = this;
    const held =
      !flying && (passing?.body ?? null) === null && climbers !== null && !climbers.playerFalling;
    this.look.follow(seconds, held ? climbers.playerHeading : null, climbers?.playerTurns);
    if (!flying) {
      this.bodyYaw = this.look.yaw;
    }
    if (flying !== this.flew) {
      // The player's own head is drawn for its shadow alone (#327): flying, it's seen too.
      if (flying) {
        this.camera.layers.enable(SunShadows.SHADOW_ONLY);
      } else {
        this.camera.layers.disable(SunShadows.SHADOW_ONLY);
      }
      this.flew = flying;
    }
    // The body turns after where the head is going, not where it has come to yet.
    this.climbers?.update(
      seconds,
      between,
      flying ? this.bodyYaw : this.look.aim.yaw,
      passing?.body ?? null,
    );
    if (passing?.look && !flying) {
      this.look.face(passing.look.yaw, passing.look.pitch);
    }
    const feet = this.climbers?.playerFeet ?? this.eye;
    if (this.kit?.update(feet, seconds) === true) {
      // A ladder broke, or was laid back: its shadow on the ground goes, or comes back.
      this.shadows?.redraw();
    }
    // Down, falling, lying or getting up, the head turns from the body as far as a neck lets it
    // and no further (#375): a look past that is carried round as the body tumbles, and the eyes
    // never look back through it.
    const kept = flying ? null : (climbers?.playerLook(this.look.yaw, this.look.pitch) ?? null);
    if (kept !== null && (kept.yaw !== this.look.yaw || kept.pitch !== this.look.pitch)) {
      this.look.face(kept.yaw, kept.pitch);
      this.bodyYaw = this.look.yaw;
    }
    this.climbers?.eyes(this.bodyYaw, flying ? 0 : this.look.pitch, this.eye);
    this.steady.follow(seconds, feet, this.eye, this.eye);
    this.camera.position.copy(flying ? this.flight.at : this.eye);
    this.camera.rotation.set(this.look.pitch, this.look.yaw, 0);
    // The ropes, held where the climbers' hands and gear hold them, stepped through the frame
    // and drawn where they hang, as finely as they're near the eye, the gear on them with them
    // (#329).
    this.ropes?.step(seconds, IcefallScene.WIND, this.atmosphere.gust, () => this.climbers?.tie());
    this.kit?.lines.draw(this.camera.position);
    this.climbers?.gear();
    this.held?.update(
      seconds,
      world.devices?.hand(world.player) ?? null,
      this.eye,
      // Flying, a device out stays in the hand of the body, turned as it was.
      flying ? this.bodyYaw : this.look.yaw,
      flying ? 0 : this.look.pitch,
      this.pressed,
      this.turns,
      this.tentWay.passage === "inside" ? IcefallScene.ABOVE_THE_PANEL : 0,
    );
    const { innerWidth, innerHeight } = this.host.ownerDocument.defaultView ?? {
      innerWidth: 1,
      innerHeight: 1,
    };
    this.camera.aspect = innerWidth / Math.max(innerHeight, 1);
    this.camera.updateProjectionMatrix();
    this.camera.updateMatrixWorld();
    // The ice's scars grown, its chips and powder flown on; a strike of the player's own jolts
    // their eyes, unless the camera flies.
    this.strikes?.update(
      seconds,
      renderer.domElement.height / (2 * Math.tan((this.camera.fov * Math.PI) / 360)),
    );
    this.kick.advance(seconds);
    if (!flying) {
      this.camera.rotation.x += this.kick.pitch;
      this.camera.rotation.z += this.kick.roll;
      this.camera.translateZ(-this.kick.push);
      this.camera.updateMatrixWorld();
    }
    this.showMark();
    this.tread(seconds);

    this.atmosphere = this.atmosphere.after(
      seconds,
      world.clock.timeOfDay,
      this.turning,
      this.altitude,
      0,
    );
    this.light.set(
      world.clock.timeOfDay,
      this.atmosphere,
      world.lamps.lit(world.player),
      this.seconds,
    );
    this.lightTents(seconds, passing);
    this.hear(seconds, between, passing);
    if (this.ropeMaterial !== null) {
      this.ropeMaterial.pixelsAMetre = this.pixelsAMetre();
    }
    const { uLampPos, uLampDir } = this.light.uniforms;
    uLampPos.value.copy(this.eye).y += 0.07;
    if (flying) {
      // The headlamp stays on the player's head, turned the way their body is.
      uLampDir.value.set(-Math.sin(this.bodyYaw), -0.2, -Math.cos(this.bodyYaw)).normalize();
    } else {
      this.camera.getWorldDirection(uLampDir.value);
    }
    this.sky?.place(this.camera.position);
    this.shadows?.draw(renderer, this.scene, feet, seconds, flying ? this.groundSeen() : feet);
    renderer.render(this.scene, this.camera);
    this.frames += 1;
    this.report();
  }

  /** Has `listener` told of every sound the picture makes from now on, where the player's ears
   * are (#352, #371): the boots put down, the picks, the rope work, the hazards, the player's
   * breath, and the air round them each frame. */
  listen(listener: SceneListener): void {
    this.ears.listen(listener);
  }

  /** Takes the camera off the climber's eyes, to fly from them, or brings it back (#330). */
  fly(on: boolean): void {
    if (on) {
      this.flight.start(this.eye);
    } else {
      this.flight.stop();
    }
  }

  /** Flies over the route `along` metres along the ground: `back` metres behind it down the
   * route and `up` over it, looking at it. */
  flyOver(along: number, up: number, back: number): void {
    const point = this.world.physics.terrain.point(along);
    const at = this.trail.place(point);
    const heading = this.trail.heading(point.x);
    this.flight.place({
      x: at.x + Math.sin(heading) * back,
      y: at.y + up,
      z: at.z + Math.cos(heading) * back,
    });
    this.look.face(heading, -Math.atan2(up, back));
  }

  /** How far along the ground the route is nearest under the flying camera, in metres. */
  get flightAlong(): number {
    const { x, z } = this.flight.at;
    return this.world.physics.terrain.nearest({ x: -z, y: this.groundAt(x, z) }).along;
  }

  /** Where a point of the physics' plane is on the screen, in its pixels: for the page's pins
   * and the stories. Far off the screen when it's behind the eye. */
  screenAt(x: number, y: number): readonly number[] {
    const at = this.trail.place({ x, y });
    const seen = new Vector3(at.x, at.y, at.z).project(this.camera);
    if (seen.z > 1) {
      return [-10000, -10000];
    }
    const { innerWidth, innerHeight } = this.host.ownerDocument.defaultView ?? {
      innerWidth: 1,
      innerHeight: 1,
    };
    return [((seen.x + 1) / 2) * innerWidth, ((1 - seen.y) / 2) * innerHeight];
  }

  /** The way the route heads up where the player stands, as a yaw. */
  get heading(): number {
    return this.trail.heading(this.world.physics.climber(this.world.player).x);
  }

  /** Turns the player's head up the route where they stand, level as it was tipped: where the
   * god mode has just put them, on a trail that heads another way than where they came from. */
  faceTheRoute(): void {
    this.look.face(this.heading);
  }

  /** The way the player's body faces along the route, 1 up it and −1 down: the way they look,
   * near enough, and the way a push forward walks. */
  get way(): 1 | -1 {
    return this.climbers?.playerWay ?? 1;
  }

  /**
   * The tool the player's hand goes to where they look, and the point of the physics' plane it
   * goes to (#344): looking down at their boots, on their feet, the crampons, at the ice under
   * their toes; otherwise the ice axe, into the ground where their look meets it within an arm's
   * reach with a tool (`IceAim`), or over the lip of the face at hand where the look goes over
   * it, as a pick is planted to top out; none where the look meets nothing so near. A swing of
   * `hand`'s puts its pick in as far to the side as they looked. Whether the pick goes in there,
   * and how it bites, is the physics' to say.
   */
  aim(hand?: Hand): Pick<Tool, "tool" | "x" | "y"> | null {
    const { physics, player } = this.world;
    const { climbers } = this;
    if (climbers === null) {
      return null;
    }
    if (this.flight.flying) {
      // The god mode's camera flies (#330): the climber looks where they did, and swings nothing.
      return null;
    }
    const view = physics.climber(player);
    const { AHEAD, FEET } = IcefallScene.ARM;
    if (!view.onIce && this.look.pitch < FEET) {
      return { tool: "crampons", x: view.x + this.way * AHEAD, y: view.y - 2 * AHEAD };
    }
    const pick = this.pickAt(hand);
    if (pick !== null && hand !== undefined) {
      climbers.aimFor(hand, pick.world);
    }
    return pick?.swing ?? null;
  }

  /** Shows the training's mark on the ice where the next pick would go, and how it would bite,
   * or no marks at all (#344). */
  markIce(on: boolean): void {
    this.marking = on;
  }

  /** Where the player's look meets the ice within reach, the swing a click makes there and the
   * point of the world it's aimed at; none where it meets nothing so near (`aim`). On a face of
   * ice or at its foot, the pick goes as high up it as they look (`IceReach`, #372), to `hand`'s
   * side of them, or the side of the hand that's free to swing next. */
  private pickAt(hand?: Hand): IcePick | null {
    const { physics, player } = this.world;
    const { climbers } = this;
    if (climbers === null) {
      return null;
    }
    const along = physics.along(player);
    const { yaw, pitch } = this.look;
    const eyes = climbers.eyes(yaw, pitch, this.aimed);
    const eye = { x: -eyes.z, y: eyes.y };
    const view = physics.climber(player);
    const face = physics.face(along);
    if (face !== null && (view.onIce || physics.iceWall(player) === "foot")) {
      // The hand that swings next is the one not holding the pick they hang from.
      const next = hand ?? (view.pickHands[0] === "right" ? "left" : "right");
      return this.upTheFace(face, view.y, eyes, yaw, pitch, next);
    }
    const level = Math.cos(pitch);
    // The look's direction in the world, a metre long, and its shadow on the physics' plane.
    const way = this.toward.set(-Math.sin(yaw) * level, Math.sin(pitch), -Math.cos(yaw) * level);
    const look = { x: Math.cos(yaw) * level, y: Math.sin(pitch) };
    const aim = new IceAim(physics.terrain);
    const hit = aim.gaze(along, eye, look);
    if (hit !== null) {
      return {
        swing: { tool: "ice-axe", x: hit.x, y: hit.y },
        world: this.gazed.copy(eyes).addScaledVector(way, hit.distance),
        out: this.outAt(hit.along, eye),
      };
    }
    if (face === null || !aim.over(eye, look, physics.terrain.point(face.top))) {
      return null;
    }
    const past = face.top + Math.sign(face.top - face.foot) * IcefallScene.ARM.OVER_LIP;
    const beyond = physics.terrain.point(past);
    // Over the lip, as far to the side as the look is where it passes over the pick's place.
    const across = Math.abs(look.x) < 1e-9 ? 0 : Math.max((beyond.x - eye.x) / look.x, 0);
    return {
      swing: { tool: "ice-axe", x: beyond.x, y: beyond.y },
      world: this.gazed.copy(eyes).addScaledVector(way, across),
      out: this.outAt(past, eye),
    };
  }

  /** A pick of `hand`'s up the face of ice the player is on or at the foot of, as high up it as
   * they look (`IceReach`): to that hand's side of them, the left's to the left and the right's
   * to the right, as far again to the side as they look, where their look, level, meets the face;
   * none looking away from it, or with nowhere in their reach that a pick bites. */
  private upTheFace(
    face: { readonly foot: number; readonly top: number },
    feet: number,
    eyes: Vector3,
    yaw: number,
    pitch: number,
    hand: Hand,
  ): IcePick | null {
    const spot = this.reach.spot(face, feet, pitch);
    if (spot === null) {
      return null;
    }
    const eye = { x: -eyes.z, y: eyes.y };
    // The look's share up the physics' plane, level, and how far it goes to meet the face.
    const ahead = Math.cos(yaw);
    const toIce = spot.at.x - eye.x;
    if (ahead * (Math.sign(toIce) || 1) < IcefallScene.ARM.FACING) {
      return null;
    }
    const across = toIce / ahead;
    const side = (hand === "left" ? -1 : 1) * ClimberTools.ASIDE * this.way;
    return {
      swing: { tool: "ice-axe", x: spot.at.x, y: spot.at.y },
      world: this.gazed.set(eyes.x - Math.sin(yaw) * across + side, spot.at.y, -spot.at.x),
      out: this.outAt(spot.along, eye),
    };
  }

  /** The way out of the ice `along` the ground, in the world, a length of 1: square to the line
   * there, towards the eyes, `eye` in the physics' plane, its `x` the world's `-z`. */
  private outAt(along: number, eye: Point): Vector3 {
    const { terrain } = this.world.physics;
    const before = terrain.point(Math.max(along - 0.05, 0));
    const after = terrain.point(Math.min(along + 0.05, terrain.length));
    const at = terrain.point(along);
    let x = before.y - after.y;
    let y = after.x - before.x;
    if (x * (eye.x - at.x) + y * (eye.y - at.y) < 0) {
      x = -x;
      y = -y;
    }
    const length = Math.hypot(x, y);
    return length < 1e-9
      ? this.outOfIce.set(0, 0, 1)
      : this.outOfIce.set(0, y / length, -x / length);
  }

  /** The training's mark where the next pick would go, at a face of ice or on it, and how it
   * would bite there (#344); none off the ice, or with no marks. */
  private showMark(): void {
    const { mark, climbers } = this;
    if (mark === null || climbers === null) {
      return;
    }
    const { physics, player } = this.world;
    const view = physics.climber(player);
    const wall = physics.iceWall(player);
    const atTheIce =
      this.marking &&
      !this.flight.flying &&
      !view.sheltered &&
      !view.falling &&
      (view.onIce || wall === "foot" || wall === "lip");
    const pick = atTheIce ? this.pickAt() : null;
    const at = pick === null ? null : climbers.pickSpot(pick.swing, pick.world, this.marked);
    const bite: MarkBite = pick === null ? "out" : (physics.pickBite(player, pick.swing) ?? "out");
    mark.show(at, pick?.out ?? this.outOfIce, bite);
  }

  /** Where the face of the device in the player's hand is on the screen (#326): the matrix from
   * its drawing's view, in its millimetres, to the page's pixels, in CSS's `matrix3d` order; none
   * until `device` is in the hand and all the way out, or with nothing drawn. */
  deviceOnScreen(device: DeviceKind): readonly number[] | null {
    const { innerWidth, innerHeight } = this.host.ownerDocument.defaultView ?? {
      innerWidth: 1,
      innerHeight: 1,
    };
    return this.held?.onScreen(device, this.camera, innerWidth, innerHeight) ?? null;
  }

  /** The caps the face of the device in hand holds down, and how many turns a second the
   * weather meter's impeller makes: the next frame draws them. */
  workDevice(pressed: readonly string[], turns: number): void {
    this.pressed = pressed;
    this.turns = turns;
  }

  /** Stops drawing while a screen covers the whole picture, as the tent's inside does. */
  cover(covered: boolean): void {
    this.covered = covered;
    if (this.renderer !== null) {
      this.renderer.domElement.style.visibility = covered ? "hidden" : "";
    }
  }

  /** Where the player is on their way through a tent's door, as the picture shows them (#314):
   * outside, crawling in, sat inside or crawling out. */
  get passage(): Passage {
    if (this.pitch === null) {
      return this.world.physics.climber(this.world.player).sheltered ? "inside" : "outside";
    }
    return this.tentWay.passage;
  }

  /** Where over a camp's tent its door's pin goes on the screen, in its pixels: none while it's
   * behind the eye. */
  tentOnScreen(camp: string, tent: number): readonly number[] | null {
    const pitched = this.camps?.tent(camp, tent) ?? null;
    if (pitched === null) {
      return null;
    }
    const { up, out } = IcefallScene.OVER_TENT;
    const seen = pitched.world(new Vector3(0, up, out), new Vector3()).project(this.camera);
    if (seen.z > 1) {
      return null;
    }
    const { innerWidth, innerHeight } = this.host.ownerDocument.defaultView ?? {
      innerWidth: 1,
      innerHeight: 1,
    };
    return [((seen.x + 1) / 2) * innerWidth, ((1 - seen.y) / 2) * innerHeight];
  }

  /** The colour drawn at a point of the screen, red, green, blue and alpha, 0 to 255. */
  pixelAt(x: number, y: number): readonly number[] {
    const { renderer } = this;
    if (renderer === null) {
      return [0, 0, 0, 0];
    }
    renderer.render(this.scene, this.camera);
    const gl = renderer.getContext();
    const ratio = renderer.getPixelRatio();
    const pixel = new Uint8Array(4);
    gl.readPixels(
      Math.round(x * ratio),
      gl.drawingBufferHeight - 1 - Math.round(y * ratio),
      1,
      1,
      gl.RGBA,
      gl.UNSIGNED_BYTE,
      pixel,
    );
    return [...pixel];
  }

  /** The player's way into a tent and out of it this frame (#314): from where the physics has
   * them, into the tent the simulation has them in. */
  private passTents(seconds: number): Passing | null {
    if (this.pitch === null) {
      return null;
    }
    const { physics, player, tents } = this.world;
    const view = physics.climber(player);
    const inTent = tents?.tent(player) ?? null;
    const pitched = inTent === null ? null : this.pitch.tent(inTent.camp, inTent.tent);
    const stove = inTent?.chore === "melt" || inTent?.chore === "cook";
    this.passing = this.tentWay.advance(
      seconds,
      view.sheltered,
      pitched,
      {
        at: this.trail.place(view, view.side),
        heading: this.climbers?.playerHeading ?? 0,
        yaw: this.look.yaw,
        pitch: this.look.pitch,
      },
      stove,
    );
    return this.passing;
  }

  /** The tent the player is at, its door, its inside and its lantern, and the light inside it;
   * the eyes shut while they sleep. */
  private lightTents(seconds: number, passing: Passing | null): void {
    const { camps } = this;
    if (camps === null) {
      return;
    }
    const inTent = this.world.tents?.tent(this.world.player) ?? null;
    const asleep = inTent?.chore === "nap" || inTent?.chore === "sleep";
    this.shut += ((asleep ? 1 : 0) - this.shut) * Math.min(seconds * IcefallScene.EYELIDS, 1);
    const lantern = this.atmosphere.light.lamps >= IcefallScene.LANTERN_FROM && this.shut < 0.5;
    const pitched = passing?.tent ?? null;
    const tent = pitched === null ? null : camps.tent(pitched.camp, pitched.index);
    const shown = passing !== null && passing.passage !== "outside";
    const home = (passing?.inside ?? 0) > 0.5;
    if (inTent === null) {
      this.gasAtFirst = null;
      this.kitState = { ...this.kitState, burning: false, steam: 0, home, lit: lantern };
    } else {
      const burning = inTent.chore === "melt" || inTent.chore === "cook";
      this.gasAtFirst ??= inTent.gas;
      const { gas } = inTent;
      const half = (this.gasAtFirst ?? 0) / 2;
      this.kitState = {
        burning,
        steam: burning ? 0.5 + 0.5 * inTent.progress : 0,
        home,
        meals: inTent.meals ?? 4,
        canisters: gas === null ? 2 : gas <= 0 ? 0 : gas > half ? 2 : 1,
        lit: lantern,
      };
    }
    camps.update(
      this.seconds,
      pitched === null || passing === null
        ? null
        : {
            camp: pitched.camp,
            index: pitched.index,
            open: passing.open,
            insideShown: shown,
            kit: this.kitState,
          },
      this.pixelsAMetre(),
      this.atmosphere.gust,
    );
    const { form } = this;
    this.light.shelter(
      tent === null || !shown
        ? null
        : { frame: tent.frame, half: form.width / 2 + 0.08, span: form.span, tall: form.tall },
      passing?.inside ?? 0,
      { at: tent?.lantern ?? this.eye, lit: lantern },
      this.shut,
    );
  }

  /** The boots put down this frame (#352): a print pressed and the snow kicked up where each
   * came down in it, as deep as the physics' snow takes it (#357), and each one told to those who
   * hear it, where the ears are. */
  private tread(seconds: number): void {
    const { climbers, underfoot, footprints, kicked } = this;
    if (climbers === null || underfoot === null) {
      return;
    }
    const ears = this.camera.position;
    this.ears.place(this.camera);
    for (const footfall of climbers.footfalls) {
      const printed = footprints?.press(footfall, ears) ?? false;
      kicked?.kick(footfall, ears);
      if (footfall.footing === "face") {
        const { x, y, z } = footfall.at;
        this.strikes?.kickedIn(this.sole.set(x, y, z), footfall.heading);
      }
      this.ears.stepped(footfall, underfoot.softness);
      this.steps += 1;
      if (footfall.own) {
        this.lastStep = footfall;
        this.printed = printed;
      }
    }
    if (kicked !== null) {
      kicked.pixelsAMetre = this.pixelsAMetre();
      kicked.update(seconds);
    }
  }

  /** What the player hears this frame besides the boots (#371): the picks and the rope work's
   * steel, the route's hazards going where their zones are, their own breath at the pace their
   * body breathes, and the air round them: the wind, a tent near or the one they're in and its
   * stove, and the day's warmth the ice moves in. Nothing is worked out with no one listening. */
  private hear(seconds: number, between: BetweenSteps, passing: Passing | null): void {
    const { ears, world } = this;
    if (!ears.listening) {
      return;
    }
    ears.place(this.camera);
    ears.gear(this.climbers?.clinks ?? []);
    for (const going of this.hazardsHeard.hear(world.hazards, between.taken)) {
      const at = this.zoneAt(going);
      if (at !== null) {
        ears.hazard(going, at);
      }
    }
    const { physics, player, oxygen, body } = world;
    const view = physics.climber(player);
    // Tiredness comes on over hours: read once a second, not every frame.
    this.tirednessRead += seconds;
    if (this.tirednessRead >= IcefallScene.TIREDNESS_SECONDS) {
      this.tirednessRead = 0;
      this.tiredness = body.climber(player).tiredness;
    }
    const asleep = this.shut > 0.5;
    ears.breathe(seconds, {
      altitude: view.altitude,
      tiredness: this.tiredness,
      moving: view.moving,
      masked: oxygen.flow(player) > 0,
      heard: !view.dead && !asleep,
    });
    const air: HeardAir = {
      wind: this.atmosphere.gust,
      blowing: this.atmosphere.blowing,
      inside: passing?.inside ?? (view.sheltered ? 1 : 0),
      stove: this.kitState.burning,
      tent: this.nearestTent(),
      warmth: world.hazards.warmth,
      asleep,
    };
    ears.air(seconds, air);
  }

  /** Where a hazard going is heard from (#371): over the middle of its zone's stretch, as high
   * as what comes down falls from; none for a zone the route hasn't. */
  private zoneAt({ zone, kind }: HazardGoing): Spot | null {
    const { hazards, physics } = this.world;
    const stretch =
      hazards.zones.find(({ id }) => id === zone) ?? hazards.events.find(({ id }) => id === zone);
    if (stretch === undefined) {
      return null;
    }
    const at = this.trail.place(physics.terrain.point((stretch.from + stretch.to) / 2));
    return { x: at.x, y: at.y + IcefallScene.FALLS_FROM[kind], z: at.z };
  }

  /** The nearest tent outside within earshot of its cloth in the wind, and where it's heard
   * from (#371): none where no tent is near. */
  private nearestTent(): { readonly distance: number; readonly pan: number } | null {
    const { pitch } = this;
    if (pitch === null) {
      return null;
    }
    const { x, z } = this.camera.position;
    const { far, up } = IcefallScene.TENT_HEARD;
    let nearest: Spot | null = null;
    let best = far;
    for (const tents of [pitch.tents, pitch.far]) {
      for (const { at } of tents) {
        const distance = Math.hypot(at.x - x, at.z - z);
        if (distance < best) {
          best = distance;
          nearest = at;
        }
      }
    }
    if (nearest === null) {
      return null;
    }
    const { distance, pan } = this.ears.from(
      { x: nearest.x, y: nearest.y + up, z: nearest.z },
      false,
    );
    return { distance, pan };
  }

  /** How many of the drawing's pixels a metre is, a metre from the eye. */
  private pixelsAMetre(): number {
    const height = this.renderer?.getContext().drawingBufferHeight ?? 1;
    return height / (2 * Math.tan((IcefallScene.FIELD_OF_VIEW * Math.PI) / 360));
  }

  /** The canvas over the whole page, as sharp as the level and the frame rate allow. */
  private resize(renderer: WebGLRenderer): void {
    const { innerWidth, innerHeight } = this.host.ownerDocument.defaultView ?? {
      innerWidth: 1,
      innerHeight: 1,
    };
    renderer.setPixelRatio(this.sharpness.ratio(innerWidth, innerHeight, this.devicePixelRatio));
    renderer.setSize(innerWidth, innerHeight);
  }

  /** The sky as it turns, or the hazards' weather, steady. */
  private get turning(): SkyTurn {
    const { weather, hazards } = this.world;
    return weather?.turn ?? { from: hazards.weather, to: hazards.weather, share: 1 };
  }

  /** How high the ground is under a point of the world: as it's drawn where it's cut into
   * meshes, the shape's own past them (the far walls'); none before the level is built. */
  private groundAt(x: number, z: number): number {
    const drawn = this.drawn?.heightAt(x, z) ?? Number.NEGATIVE_INFINITY;
    return Number.isFinite(drawn) ? drawn : (this.shape?.heightAt(x, z) ?? drawn);
  }

  /** The ground the flying camera looks at, for the wide shadows to be drawn round: where its
   * look meets the ground near enough, or else under it, a little ahead. */
  private groundSeen(): Vector3 {
    const { REACH, STEP, HALF } = IcefallScene.SHADED;
    const from = this.flight.at;
    const way = this.camera.getWorldDirection(this.gaze);
    for (let ahead = 0; ahead <= REACH; ahead += STEP) {
      const { x, y, z } = this.ray.copy(from).addScaledVector(way, ahead);
      const ground = this.groundAt(x, z);
      if (y <= ground) {
        return this.seenGround.set(x, ground, z);
      }
    }
    way.setY(0).normalize();
    const over = Math.min(Math.max(from.y - this.groundAt(from.x, from.z), 0), HALF);
    const { x, z } = this.ray.copy(from).addScaledVector(way, over);
    return this.seenGround.set(x, this.groundAt(x, z), z);
  }

  private get altitude(): number {
    return this.world.physics.climber(this.world.player).altitude;
  }

  /** The glove hand's model, if it loaded with its skeleton (#342). */
  private static hand(models: Models): HandModel | null {
    const hand = models.model(Models.HAND.name);
    return hand?.bones === undefined ? null : { ...hand, bones: hand.bones };
  }

  /** The level, built once: the textures drawn, the ground cut into meshes, the sky hung, with
   * the places' `models` as they load. */
  private async build(renderer: WebGLRenderer, models: Promise<Models>): Promise<void> {
    // The ropes' physics (#365).
    const ropes = RopeWorld.open();
    // The climbers' real heads, fetched while the level is made; without them, sculpted ones.
    const heads = Promise.all([
      HeadModel.load(HeadModel.PEMBA),
      HeadModel.load(HeadModel.CLIMBER),
    ]).catch((error: unknown) => {
      console.warn("3D: the climbers' heads didn't load", error);
      return null;
    });
    // Their real gear; without it, the sculpt's.
    const gear = GearModels.load().catch((error: unknown) => {
      console.warn("3D: the climbers' gear didn't load", error);
      return null;
    });
    // Their clothes' scanned cloth; without it, plain.
    const clothing = ClothMaps.load().catch((error: unknown) => {
      console.warn("3D: the climbers' cloth didn't load", error);
      return ClothMaps.plain();
    });
    // Their real jackets and trousers; without them, the sculpt's suits.
    const garments = GarmentModels.load().catch((error: unknown) => {
      console.warn("3D: the climbers' garments didn't load", error);
      return null;
    });
    const { physics, parts } = this.world;
    const baker = new TextureBaker(renderer);
    const textures = {
      snow: baker.bake(TextureBaker.SNOW),
      crust: baker.bake(TextureBaker.CRUST),
      ice: baker.bake(TextureBaker.ICE),
      glaze: baker.bake(TextureBaker.GLAZE),
      stone: baker.bake(TextureBaker.STONE),
      tracks: baker.bake(TextureBaker.TRACKS, 512),
      fabric: baker.bake(TextureBaker.FABRIC, 512),
    };
    const shape = new GlacierShape(
      physics.terrain,
      this.trail,
      parts,
      physics.ice,
      IcefallScene.LEVEL_SEED,
    );
    this.shape = shape;
    this.underfoot = new Underfoot(physics, shape, this.trail);
    // The camps' tents beside the trail, their ground levelled before it's cut (#314).
    const pitch = new TentPitch(
      physics.terrain,
      this.trail,
      this.world.camps,
      this.form,
      shape,
      IcefallScene.LEVEL_SEED,
      this.world.tentSizes.dome.width,
    );
    shape.level(pitch.pads);
    this.pitch = pitch;
    const material = new GroundMaterial(this.light, textures);
    const seracs = new SeracField(
      shape,
      material,
      IcefallScene.LEVEL_SEED,
      this.quality.name !== "low",
    );
    const ground = new GlacierGround(shape, material, new SkyShare(seracs.seracs));
    this.drawn = ground.drawn;
    // Off the trail a body stands on the ground as it's drawn, so the eyes never go under it.
    const free = new FreeFooting(this.trail, ground.drawn, seracs.seracs, pitch.pads);
    this.footing.ready(free);
    const walls = new ValleyWalls(
      shape,
      this.light,
      textures.snow,
      textures.stone,
      IcefallScene.LEVEL_SEED,
    );
    this.scene.add(ground.group, seracs.group, walls.mesh);
    const cloth = new KitMaterial(this.light, 0.07, 10, textures.snow);
    const metal = new KitMaterial(this.light, 0.8, 50);
    // The fixed lines and the climbers' cowstails, each a rope in the ropes' world (#329),
    // drawn with the sheath's braid.
    const world = ropes;
    this.ropes = world;
    const rope = new RopeMaterial(this.light, baker.bake(TextureBaker.ROPE, 512));
    this.ropeMaterial = rope;
    const lines = new FixedLines(physics, this.trail, world, rope, metal);
    this.kit = new RouteKit(physics, this.trail, metal, lines);
    const [pemba, climber] = (await heads) ?? [null, null];
    const worn = await garments;
    const real = await gear;
    const placed = await models;
    const figures = new FigureMaterial(this.light, textures.fabric, await clothing);
    // The ice tools in the hands (#344): the real axe off the pack, and the technical tool's
    // model; whichever is missing, drawn in code. The player holds each in the scanned glove,
    // closed round its shaft.
    const tool = placed.model(Models.TOOL.name);
    const hand = IcefallScene.hand(placed);
    const looks = {
      axe: { geometry: ClimberBody.tool("axe", real), material: figures },
      tool:
        tool === null
          ? { geometry: ClimberBody.tool("tool", real), material: figures }
          : { geometry: tool.geometry, material: tool.material },
    };
    const held = (kind: "axe" | "tool"): ToolHands | null => {
      const { grip } = ClimberTools.SHAPES[kind];
      return hand === null
        ? null
        : new ToolHands(hand, grip, ToolHands.shaft(looks[kind].geometry, grip), cloth);
    };
    const tools = {
      axe: { ...looks.axe, hands: held("axe") },
      tool: { ...looks.tool, hands: held("tool") },
    };
    // The craters, plates, chips and powder the picks knock off the ice, and the boots' front
    // points (#372).
    this.strikes = new IceStrikes(
      this.light,
      baker.bake(TextureBaker.CRATERS, 1024, 512),
      ground.group,
      new KitMaterial(this.light, 0.9, 60),
      this.kick,
    );
    this.scene.add(this.strikes.group);
    this.climbers = new Climbers(
      this.world,
      this.trail,
      this.kit,
      {
        hardware: new RopeHardware(),
        metal,
        rope,
        world,
        lines,
        // The player's hands on the devices in the scanned glove, as on the tools, and wherever
        // else they're seen.
        gloves: hand === null ? null : new RopeGloves(hand, cloth),
        own: hand === null ? null : new OwnHands(hand, cloth),
      },
      figures,
      {
        // Weeks in the sun and the wind at altitude: a Sherpa's face is dark and weathered.
        sherpa:
          pemba === null
            ? null
            : {
                model: pemba,
                material: new FaceMaterial(this.light, pemba, new Color(0.8, 0.64, 0.52)),
              },
        other:
          climber === null
            ? null
            : {
                model: climber,
                material: new FaceMaterial(this.light, climber, new Color(1, 0.9, 0.84)),
              },
      },
      real,
      worn === null
        ? null
        : {
            model: worn,
            material: (outfit: Outfit) => new GarmentMaterial(this.light, worn, outfit),
          },
      tools,
      this.ears.picksInto(this.strikes),
    );
    this.climbers.standOn(free);
    this.triangles =
      ground.triangles + seracs.triangles + walls.triangles + this.climbers.triangles;
    this.scene.add(this.kit.group, this.climbers.group);
    this.climbers.tread(this.underfoot);
    this.camps = new Camps(
      pitch,
      this.form,
      this.world.tentSizes,
      this.light,
      textures.snow,
      cloth,
      metal,
      (x, z) => shape.heightAt(x, z),
      placed,
    );
    this.scene.add(this.camps.group);
    this.triangles += this.camps.triangles;
    // The devices taken out into the hand (#326), their plastic, their steel and their glass.
    this.held = new HeldDevices(
      {
        plastic: new KitMaterial(this.light, 0.3, 36),
        metal,
        glass: new KitMaterial(this.light, 1.4, 140),
      },
      cloth,
      IcefallScene.hand(await models),
    );
    this.scene.add(this.held.group);
    // The training's mark on the ice (#344), by its own light; the page says when it's shown.
    this.mark = new IceMark(new GlowMaterial(this.light, IcefallScene.MARK_LIGHT));
    this.scene.add(this.mark.group);
    // The boots' prints in the snow, and the snow they kick up (#352).
    this.footprints = new Footprints(this.light, baker.bake(TextureBaker.PRINT, 256));
    this.kicked = new KickedSnow(this.light, IcefallScene.LEVEL_SEED);
    this.scene.add(this.footprints.mesh, this.kicked.points);
    this.sky = new SkyDome(this.light, baker.bake(TextureBaker.CLOUD));
    this.scene.add(this.sky.group);
    this.shadows = new SunShadows(this.light, this.quality.name === "low" ? 1024 : 2048);
    // Every material's program made now, while the level opens, hidden ones too: a tent's inside,
    // its stove's flame and its steam don't stall the frame they're first seen in; and the
    // garments' maps sent to the graphics card, so the first climber seen near doesn't either.
    renderer.compile(this.scene, this.camera);
    if (worn !== null) {
      for (const map of [worn.jacketRelief, worn.trouserColour, worn.trouserRelief]) {
        renderer.initTexture(map);
      }
    }
  }

  /** What the picture drew, in `#slope`'s data attributes, for the page's stories. */
  private report(): void {
    const { dataset } = this.host;
    const { x, y, z } = this.camera.position;
    dataset.view = "3d";
    dataset.quality = this.quality.name;
    dataset.frames = String(this.frames);
    // The ropes and the rope work as they're drawn now, near the eye (#329).
    const ropes = (this.kit?.lines.triangles ?? 0) + (this.climbers?.ropeTriangles ?? 0);
    dataset.triangles = String(this.triangles + ropes);
    dataset.busy = `${this.busy.toFixed(1)} ${this.busiest.toFixed(1)}`;
    dataset.shadows = String(this.shadows?.redrawn ?? 0);
    dataset.scars = String(this.strikes?.count ?? 0);
    dataset.sharpness = (this.renderer?.getPixelRatio() ?? 0).toFixed(2);
    dataset.camera = `${x.toFixed(2)} ${y.toFixed(2)} ${z.toFixed(2)}`;
    dataset.facing = `${this.look.yaw.toFixed(2)} ${this.look.pitch.toFixed(2)}`;
    dataset.side = this.footing.side.toFixed(2);
    dataset.flying = String(this.flight.flying);
    dataset.phase = this.atmosphere.light.phase;
    dataset.weather = this.atmosphere.look.weather;
    dataset.passage = this.passage;
    dataset.door = (this.passing?.open ?? 0).toFixed(2);
    dataset.mark = this.mark?.bite ?? "none";
    dataset.steps = String(this.steps);
    dataset.prints = String(this.footprints?.prints ?? 0);
    dataset.grains = String(this.kicked?.flying ?? 0);
    const { lastStep } = this;
    dataset.underfoot =
      lastStep === null ? "none" : `${lastStep.footing} ${lastStep.sink.toFixed(3)}`;
    dataset.printed = String(this.printed);
    // The player's rope work (#329): each hand's job and each device's place, the carabiner's
    // then the jumar's; and whether the ropes move by their physics.
    const work = this.climbers?.playerRopes;
    dataset.hands = work?.hands.join(" ") ?? "free free";
    dataset.rope = work?.devices.join(" ") ?? "harness harness";
    dataset.ropes = this.ropes === null ? "none" : this.ropes.moving ? "moving" : "still";
  }
}
