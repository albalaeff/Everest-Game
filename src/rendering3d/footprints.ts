import { InstancedBufferAttribute, InstancedMesh, Matrix4, PlaneGeometry, Vector3 } from "three";
import type { Texture } from "three";

import { FootprintMaterial } from "./footprint-material";
import type { SceneLight } from "./scene-light";
import { SunShadows } from "./sun-shadows";
import type { Footfall } from "./underfoot";

/**
 * The boots' prints in the snow (#352): where each climber's boot came down on snow, a print as
 * deep as it sank, the player's own behind them and Pemba's ahead, each lying on the ground the
 * way the boot pointed and tilted as the ground is. They're drawn over the ground as its own light
 * shaded by a hollow of their shape (`FootprintMaterial`), all of them at once, so a trail of them
 * costs the graphics card a draw. The last few hundred are kept: a new one takes the oldest's
 * place, which has faded out by then, as one far off does. The picture's own, as the boots' steps
 * are: no rule, replay or room knows of them.
 */
export class Footprints {
  /** How many prints are kept, how far from the eye a boot's is pressed, in metres, and how far
   * over the snow a print lies, against the ground drawn through it. */
  static readonly KEPT = 384;
  private static readonly REACH = 32;
  private static readonly LIFT = 0.006;

  readonly mesh: InstancedMesh<PlaneGeometry, FootprintMaterial>;
  private readonly marks: InstancedBufferAttribute;
  private readonly placed = new Matrix4();
  private readonly right = new Vector3();
  private readonly up = new Vector3();
  private readonly back = new Vector3();
  private next = 0;
  private pressed = 0;

  constructor(
    light: SceneLight,
    print: Texture,
    private readonly kept = Footprints.KEPT,
  ) {
    // Lying on the ground, its texture's top towards the toe.
    const { across, along } = FootprintMaterial.SIZE;
    const geometry = new PlaneGeometry(across, along);
    geometry.rotateX(-Math.PI / 2);
    this.marks = new InstancedBufferAttribute(new Float32Array(kept * 2), 2);
    geometry.setAttribute("aPrint", this.marks);
    this.mesh = new InstancedMesh(geometry, new FootprintMaterial(light, print), kept);
    this.mesh.count = 0;
    // Laid over the ground wherever a boot was: never culled by where the first was, and casting
    // no shadow.
    this.mesh.frustumCulled = false;
    this.mesh.layers.set(SunShadows.SKY);
  }

  /** How many prints are kept now. */
  get prints(): number {
    return this.pressed;
  }

  /** Presses a print where a boot came down, if it came down on snow within sight of `eye`:
   * true when it did. */
  press(footfall: Footfall, eye: Vector3): boolean {
    const { at, footing, heading, slope, sink, foot } = footfall;
    if (
      footing !== "snow" ||
      eye.distanceToSquared(this.up.set(at.x, at.y, at.z)) > Footprints.REACH ** 2
    ) {
      return false;
    }
    // The way the boot points, tilted up the slope, and its right; the ground's up between them.
    this.back.set(Math.sin(heading), -slope, Math.cos(heading)).normalize();
    this.right.set(Math.cos(heading), 0, -Math.sin(heading));
    this.up.crossVectors(this.back, this.right).normalize();
    this.placed
      .makeBasis(this.right, this.up, this.back)
      .setPosition(
        at.x + this.up.x * Footprints.LIFT,
        at.y + this.up.y * Footprints.LIFT,
        at.z + this.up.z * Footprints.LIFT,
      );
    const index = this.next;
    this.mesh.setMatrixAt(index, this.placed);
    this.marks.setXY(index, sink, foot === 0 ? -1 : 1);
    this.mesh.instanceMatrix.addUpdateRange(index * 16, 16);
    this.mesh.instanceMatrix.needsUpdate = true;
    this.marks.addUpdateRange(index * 2, 2);
    this.marks.needsUpdate = true;
    this.mesh.material.newest(index, this.kept);
    this.next = (index + 1) % this.kept;
    this.pressed = Math.min(this.pressed + 1, this.kept);
    this.mesh.count = this.pressed;
    return true;
  }
}
