import { BufferAttribute, Color, Group, Mesh, RingGeometry, Vector3 } from "three";
import type { Material } from "three";

import { SunShadows } from "./sun-shadows";

/** How a pick swung where the climber looks would bite, as the mark shows it (#344): soundly,
 * poorly, or not at all, out of their reach. */
export type MarkBite = "sound" | "poor" | "out";

/**
 * The training's mark on the ice (#344): a small ring where the next swing's pick would go, in
 * the colour of how it would bite: pale green on sound ice within reach, amber where a pick swung
 * at full stretch or into brittle ice bites poorly, red where the hand can't reach. Its edges are
 * dark, so it reads on the ice in full sun as in the dark. It lies on the ice, facing out of it,
 * by its own light, on the sky's layer: seen, and casting no shadow. The page shows it while the
 * coach still teaches the ice; once the player has climbed a face on their tools there's none,
 * and the ice is read by eye, as on the mountain.
 */
export class IceMark {
  private static readonly COLOURS: Readonly<Record<MarkBite, number>> = {
    sound: 0x9cf08c,
    poor: 0xf2a33a,
    out: 0xe0483c,
  };
  /** The dark of its edges. */
  private static readonly EDGE = 0x0b0f14;
  /** The ring's inside and outside, in metres, and how far off the ice it lies, so the ice
   * doesn't hide it. */
  private static readonly RING = { inner: 0.011, outer: 0.026, off: 0.012 };

  readonly group = new Group();
  private readonly rings: Readonly<Record<MarkBite, Mesh>>;
  private readonly toward = new Vector3();

  constructor(material: Material) {
    const ring = (bite: MarkBite): Mesh => {
      const { inner, outer } = IceMark.RING;
      // Four rows of points across the band: the inside and outside rows dark, the two between
      // in the bite's colour.
      const geometry = new RingGeometry(inner, outer, 48, 3);
      const position = geometry.getAttribute("position");
      const colour = new Color(IceMark.COLOURS[bite]);
      const edge = new Color(IceMark.EDGE);
      const band = (outer - inner) / 6;
      const colours = new Float32Array(position.count * 3);
      for (let point = 0; point < position.count; point += 1) {
        const across = Math.hypot(position.getX(point), position.getY(point));
        const { r, g, b } = across < inner + band || across > outer - band ? edge : colour;
        colours.set([r, g, b], point * 3);
      }
      geometry.setAttribute("aColor", new BufferAttribute(colours, 3));
      const mesh = new Mesh(geometry, material);
      mesh.layers.set(SunShadows.SKY);
      mesh.visible = false;
      mesh.matrixAutoUpdate = true;
      this.group.add(mesh);
      return mesh;
    };
    this.rings = { sound: ring("sound"), poor: ring("poor"), out: ring("out") };
  }

  /** How the pick the mark is on the ice for would bite, or none with no mark. */
  get bite(): MarkBite | null {
    const shown = Object.entries(this.rings).find(([, mesh]) => mesh.visible);
    return shown === undefined ? null : (shown[0] as MarkBite);
  }

  /** The mark at a point of the world, facing `out`, the way out of the ice there, a length of 1,
   * for how a pick there would bite; or none. */
  show(at: Vector3 | null, out: Vector3, bite: MarkBite): void {
    for (const [kind, mesh] of Object.entries(this.rings)) {
      mesh.visible = at !== null && kind === bite;
      if (at !== null && mesh.visible) {
        mesh.position.copy(at).addScaledVector(out, IceMark.RING.off);
        mesh.lookAt(this.toward.copy(mesh.position).add(out));
      }
    }
  }
}
