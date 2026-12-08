import { SeededRandom } from "../simulation";
import type { AirHeard } from "./air";
import { BreathSound } from "./breath-sound";
import type { BreathHeard } from "./breath-sound";
import { CampSounds } from "./camp-sounds";
import { Footsteps } from "./footsteps";
import type { StepHeard } from "./footsteps";
import { GearSounds } from "./gear-sounds";
import type { RopeHeard, StrikeHeard } from "./gear-sounds";
import { GlacierSounds } from "./glacier-sounds";
import type { HazardHeard } from "./glacier-sounds";
import type { SoundBank } from "./sound-bank";
import type { SoundOut } from "./sound-out";
import { Voices } from "./voices";
import { WindSound } from "./wind-sound";

/**
 * What the player hears of the climb in 3D (#352, #371), all from real recordings
 * (`public/sounds/CREDITS.md`): the boots' steps, the picks and the rope work's steel, the
 * player's own breath, the wind, the camps' tents and stoves, and the glacier moving and its
 * hazards going, each where the 3D picture says it is. One `Voices` plays them all into the
 * page's `SoundOut`, from the sprites the `SoundBank` fetches; each kind of sound draws its
 * chances from a generator of its own, seeded from the scenario's seed, as the picture's do. Until
 * the player has pressed a key, clicked or touched, or before the recordings have come, nothing
 * sounds, and the climb goes on.
 */
export class ClimbSounds {
  private readonly voices: Voices;
  private readonly footsteps: Footsteps;
  private readonly gear: GearSounds;
  private readonly wind: WindSound;
  private readonly camp: CampSounds;
  private readonly glacier: GlacierSounds;
  private readonly breath: BreathSound;
  /** How far into a tent the player was last frame, for what the walls muffle. */
  private inside = 0;

  constructor(
    private readonly sound: SoundOut,
    private readonly bank: SoundBank,
    seed: number,
  ) {
    const seeds = SeededRandom.fromSeed(seed);
    const next = (): SeededRandom => SeededRandom.fromSeed(seeds.word());
    this.voices = new Voices(sound, bank, next());
    this.footsteps = new Footsteps(this.voices, next());
    this.gear = new GearSounds(this.voices, next());
    this.wind = new WindSound(this.voices, next());
    this.camp = new CampSounds(this.voices);
    this.glacier = new GlacierSounds(this.voices, next());
    this.breath = new BreathSound(this.voices, next());
  }

  /** Starts fetching the recordings: once the 3D picture is open. */
  load(): void {
    this.bank.load();
  }

  /** How many takes of each kind have been played, and which loops started: for the page's
   * stories. */
  get played(): Readonly<Record<string, number>> {
    return this.voices.played;
  }

  stepped(step: StepHeard): void {
    this.footsteps.play(step);
  }

  struck(strike: StrikeHeard): void {
    this.gear.play(strike);
  }

  roped(rope: RopeHeard): void {
    this.gear.play(rope);
  }

  hazard(hazard: HazardHeard): void {
    this.glacier.hazard(hazard, this.inside);
  }

  breathed(breath: BreathHeard): void {
    this.breath.breathe(breath);
  }

  /** Each frame, `seconds` after the last, in the air as it is: the recordings fetched decoded
   * once sound is on, the wind, the camps and the glacier's own sounds. */
  heard(seconds: number, air: AirHeard): void {
    const out = this.sound.out;
    if (out === null) {
      return;
    }
    this.bank.decode(out.context);
    this.inside = air.inside;
    this.wind.blow(seconds, air);
    this.camp.listen(air);
    this.glacier.listen(seconds, air);
  }
}
