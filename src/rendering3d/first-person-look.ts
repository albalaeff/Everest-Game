/** What the look needs of the page: the element it listens on, and the document that holds the
 * pointer while the mouse turns the head. */
export interface LookHost {
  addEventListener(type: string, listener: (event: Event) => void): void;
  requestPointerLock?(options?: { unadjustedMovement?: boolean }): Promise<void> | undefined;
}

export interface LookDocument {
  readonly pointerLockElement: unknown;
  addEventListener(type: string, listener: (event: Event) => void): void;
}

/** A mouse or a finger moving, as the look reads it. */
interface Moved {
  readonly movementX?: number;
  readonly movementY?: number;
  readonly clientX?: number;
  readonly clientY?: number;
  readonly buttons?: number;
  readonly pointerType?: string;
}

/**
 * Which way the climber looks: the head turned left and right (`yaw`) and up and down (`pitch`),
 * in radians, by the mouse once a click on the picture has taken hold of it, as first-person
 * games do, or by a finger dragged over the picture. It's the picture's own, as the 2D camera's
 * zoom is: the simulation never hears where a climber looks. A head turns no further than a
 * neck and shoulders let it from the way the body faces, and looks down to its own boots.
 *
 * The mouse and the finger turn where the head is going; the head itself, which the picture is
 * drawn from, follows a few hundredths of a second behind, by the same share of the way each
 * second however many frames that second is cut into, as first-person games smooth a look: a
 * mouse that reports unevenly, or a frame late, doesn't jolt the picture.
 */
export class FirstPersonLook {
  /** Radians a pixel of mouse turns the head, and a pixel of a finger's drag. */
  private static readonly MOUSE = 0.0022;
  private static readonly DRAG = 0.005;
  /** How far the head tips: down to the boots, and up past the towers' tops. */
  static readonly DOWN = -1.45;
  static readonly UP = 1.3;
  /** How far round from the way the body faces the head turns, neck and shoulders together, in
   * radians, either way: past it, a body that can turn turns, and one that can't, on a ladder or
   * a face, keeps the head from looking through its own back. */
  static readonly AROUND = 1.9;
  /** How long the head takes to come most of the way (1 − 1/e) to where it's turned, seconds. */
  static readonly SETTLE = 0.035;

  /** Where the head is going, and where it is. */
  private aimedYaw = 0;
  private aimedPitch = -0.08;
  private turned = 0;
  private tipped = -0.08;
  private last: { x: number; y: number } | null = null;
  /** How far round from the body the head was going last frame, where it was going, and where
   * the body faced: none while nothing holds it. */
  private held: { off: number; yaw: number; body: number } | null = null;

  /** The head's turn about the vertical: 0 looks up the valley, and it grows to the left. */
  get yaw(): number {
    return this.turned;
  }

  /** The head's tip: 0 level, up positive. */
  get pitch(): number {
    return this.tipped;
  }

  /** Where the head is going: the turn and the tip it comes to once it settles. */
  get aim(): { readonly yaw: number; readonly pitch: number } {
    return { yaw: this.aimedYaw, pitch: this.aimedPitch };
  }

  /** Looks a way, at once: where the climb starts, a tent's way in, and a test's. */
  face(yaw: number, pitch = this.aimedPitch): void {
    this.aimedYaw = yaw;
    this.aimedPitch = FirstPersonLook.tip(pitch);
    this.turned = this.aimedYaw;
    this.tipped = this.aimedPitch;
    this.held = null;
  }

  /** Turns where the head is going by so many radians, left and up positive. */
  turn(left: number, up: number): void {
    this.aimedYaw += left;
    this.aimedPitch = FirstPersonLook.tip(this.aimedPitch + up);
  }

  /**
   * A frame, `seconds` after the last, the body facing `body` about the vertical: the head
   * brought that much nearer to where it's going, and kept within `AROUND` of the body. A body
   * that `turns`, on its feet, turns after the head, and the head comes round with it; one that
   * doesn't, on a ladder or a face, holds where the head is going too, so the mouse turned past
   * the limit doesn't have to be turned back as far before the head moves. None for `body` when
   * nothing holds the head, as the god mode's camera flies.
   */
  follow(seconds: number, body: number | null, turns = true): void {
    if (body === null || turns) {
      this.held = null;
    } else {
      // How far round from the body the head is going: from where it was last frame, by as far
      // as it was turned since and the body turned, so a fast turn of the mouse past the
      // limit is held at its own side, not at the other.
      const { held } = this;
      const off =
        held === null
          ? FirstPersonLook.round(this.aimedYaw - body)
          : held.off + (this.aimedYaw - held.yaw) - FirstPersonLook.round(body - held.body);
      const kept = FirstPersonLook.within(off);
      // Moved by as much as it's over, so the turn keeps its count of whole turns.
      this.aimedYaw += kept - off;
      this.held = { off: kept, yaw: this.aimedYaw, body };
    }
    const share = seconds > 0 ? 1 - Math.exp(-seconds / FirstPersonLook.SETTLE) : 0;
    this.turned += (this.aimedYaw - this.turned) * share;
    this.tipped += (this.aimedPitch - this.tipped) * share;
    if (body !== null) {
      const off = FirstPersonLook.round(this.turned - body);
      this.turned += FirstPersonLook.within(off) - off;
    }
  }

  /** An angle round from the body, kept within `AROUND` of it. */
  private static within(off: number): number {
    return Math.min(Math.max(off, -FirstPersonLook.AROUND), FirstPersonLook.AROUND);
  }

  /** An angle the short way round, from −π to π. */
  private static round(angle: number): number {
    return Math.atan2(Math.sin(angle), Math.cos(angle));
  }

  private static tip(pitch: number): number {
    return Math.min(Math.max(pitch, FirstPersonLook.DOWN), FirstPersonLook.UP);
  }

  /** Listens on the picture: a click takes hold of the mouse, which then turns the head; a
   * finger, or a mouse with its button down before it's held, drags it. */
  listen(host: LookHost, document: LookDocument): void {
    host.addEventListener("click", () => {
      if (document.pointerLockElement === null) {
        // The mouse as it moved, without the system's acceleration, as games read it; where the
        // browser can't, as the system moves the pointer.
        const asked = host.requestPointerLock?.({ unadjustedMovement: true });
        void asked?.catch(() => host.requestPointerLock?.()?.catch(() => undefined));
      }
    });
    host.addEventListener("pointerdown", (event) => {
      const { clientX = 0, clientY = 0 } = event as Moved;
      this.last = { x: clientX, y: clientY };
    });
    for (const type of ["pointerup", "pointercancel", "pointerleave"]) {
      host.addEventListener(type, () => {
        this.last = null;
      });
    }
    host.addEventListener("pointermove", (event) => {
      const moved = event as Moved;
      if (document.pointerLockElement !== null) {
        this.turn(
          -(moved.movementX ?? 0) * FirstPersonLook.MOUSE,
          -(moved.movementY ?? 0) * FirstPersonLook.MOUSE,
        );
        return;
      }
      const { last } = this;
      if (last === null || (moved.pointerType === "mouse" && (moved.buttons ?? 0) === 0)) {
        return;
      }
      const { clientX = last.x, clientY = last.y } = moved;
      this.turn(
        (clientX - last.x) * FirstPersonLook.DRAG,
        (clientY - last.y) * FirstPersonLook.DRAG,
      );
      this.last = { x: clientX, y: clientY };
    });
  }
}
