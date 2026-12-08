import { describe, expect, it } from "vitest";

import { SeededRandom } from "../simulation";
import type { SoundBank } from "./sound-bank";
import type { SoundOut } from "./sound-out";
import { LOOPS, TAKES } from "./takes";
import { FakeContext } from "./testing/fakes";
import type { FakeNode } from "./testing/fakes";
import { Voices } from "./voices";

/** Sound on, into a fake context, with every sprite decoded. */
function playing(on = true, decoded = true): { voices: Voices; context: FakeContext } {
  const context = new FakeContext();
  const into = context.createGain();
  const echo = context.createGain();
  const sound = { out: on ? { context, into, echo } : null } as unknown as SoundOut;
  const bank = { sprite: (name: string) => (decoded ? { name } : null) } as unknown as SoundBank;
  return { voices: new Voices(sound, bank, SeededRandom.fromSeed(7)), context };
}

describe("The one way the game's sounds are played (#371)", () => {
  it("plays a take of the kind asked, from its sprite, at its level, side, pitch and speed", () => {
    const { voices, context } = playing();

    expect(
      voices.play("strike", { gain: 0.5, pan: 0.4, cutoff: 3000, rate: 0.9, echo: 0.3, after: 1 }),
    ).toBe(true);

    const [source] = context.sources;
    const [when, start, length] = source?.started[0] ?? [];
    expect(source?.buffer).toEqual({ name: "gear" });
    expect(source?.playbackRate.value).toBe(0.9);
    expect(when).toBe(11);
    expect(TAKES.strike.takes.some(([from, long]) => from === start && long === length)).toBe(true);
    const after = source === undefined ? [] : context.downstream(source);
    expect(after.find(({ kind }) => kind === "gain")?.gain.value).toBe(0.5);
    expect(after.find(({ kind }) => kind === "filter")?.frequency.value).toBe(3000);
    expect(after.find(({ kind }) => kind === "pan")?.pan.value).toBe(0.4);
    expect(after.filter(({ kind }) => kind === "gain").map(({ gain }) => gain.value)).toContain(
      0.3,
    );
    expect(voices.played).toEqual({ strike: 1 });
  });

  it("never plays the same take of a kind twice running", () => {
    const { voices, context } = playing();
    const mix = { gain: 1, pan: 0, cutoff: 20000, rate: 1, echo: 0 };

    for (let step = 0; step < 40; step += 1) {
      voices.play("snow-cold", mix);
    }

    const starts = context.sources.map(({ started }) => started[0]?.[1]);
    expect(new Set(starts).size).toBeGreaterThan(6);
    for (let index = 1; index < starts.length; index += 1) {
      expect(starts[index]).not.toBe(starts[index - 1]);
    }
  });

  it("plays nothing before sound is on or the sprite has come, or too quiet to hear", () => {
    const mix = { gain: 1, pan: 0, cutoff: 20000, rate: 1, echo: 0 };

    expect(playing(false).voices.play("clip", mix)).toBe(false);
    expect(playing(true, false).voices.play("clip", mix)).toBe(false);
    expect(playing().voices.play("clip", { ...mix, gain: 0.001 })).toBe(false);
    expect(playing(false).voices.loop("wind", true)).toBeNull();
  });

  it("plays nothing, and changes no loop, mixed with a setting that isn't a number", () => {
    const { voices, context } = playing();
    const mix = { gain: 1, pan: 0, cutoff: 20000, rate: 1, echo: 0 };

    expect(voices.play("clip", { ...mix, gain: Number.NaN })).toBe(false);
    expect(voices.play("clip", { ...mix, rate: Number.POSITIVE_INFINITY })).toBe(false);
    expect(voices.play("clip", { ...mix, after: Number.NaN })).toBe(false);
    const loop = voices.loop("wind", true);
    loop?.set(Number.NaN, 2500, 0, 1);
    expect(context.nodes.some(({ gain }) => gain.target !== null)).toBe(false);
  });

  it("starts a loop once, wide twice half a cycle apart, round its stretch, silent till set", () => {
    const { voices, context } = playing();

    const loop = voices.loop("wind", true);
    expect(voices.loop("wind", true)).toBe(loop);
    loop?.set(0.4, 2500, -0.2, 1);

    const sources = context.sources;
    expect(sources).toHaveLength(2);
    const { from, length } = LOOPS.wind;
    for (const source of sources) {
      expect(source.loop).toBe(true);
      expect(source.loopStart).toBe(from);
      expect(source.loopEnd).toBe(from + length);
    }
    const [first, second] = sources.map(({ started }) => started[0]?.[1] ?? 0);
    expect(Math.abs(Math.abs((first ?? 0) - (second ?? 0)) - length / 2)).toBeLessThan(1e-9);
    const level = context.nodes.find(({ kind, gain }) => kind === "gain" && gain.target !== null);
    expect(level?.gain.target).toBe(0.4);
    expect(voices.played).toEqual({ wind: 1 });
  });

  it("sends a loop's settings on only when they change, not every frame", () => {
    const { voices, context } = playing();
    const loop = voices.loop("stove", false);
    const level = (): FakeNode | undefined =>
      context.nodes.find(({ kind, gain }) => kind === "gain" && gain.target !== null);

    loop?.set(0.3, 12000, 0.3, 0.4);
    const sent = level();
    if (sent !== undefined) {
      sent.gain.target = -1;
    }
    loop?.set(0.3005, 12010, 0.3, 0.4);
    expect(level()?.gain.target).toBe(-1);
    loop?.set(0.2, 12000, 0.3, 0.4);
    expect(level()?.gain.target).toBe(0.2);
  });
});
