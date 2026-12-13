import fs from "node:fs";

import { describe, expect, it } from "vitest";

import { KnowledgeBase } from "./knowledge-base";
import { KNOWLEDGE_FILES } from "./knowledge-files";
import { ReplayDigest } from "./testing/replay-digest";
import { RECORDINGS, divergence, record } from "./testing/replays";
import type { Replay } from "./testing/replays";

const knowledge = new KnowledgeBase(KNOWLEDGE_FILES);
/** Where the Godot game's tests read the replays (#399). */
const FOLDER = new URL("../../godot/core-tests/Replays/", import.meta.url);
/** `UPDATE_REPLAYS=1` records them afresh, when today's game plays differently on purpose. */
const UPDATE = process.env["UPDATE_REPLAYS"] === "1";
/** The digest is checked every this many steps, and at each replay's last. */
const EVERY = 10;

const file = (name: string): URL => new URL(`${name}.json`, FOLDER);

/** Plain data, and its digest: the same as `ReplayDigestTests.cs` pins in the Godot game. */
const PINNED: readonly (readonly [unknown, string])[] = [
  [null, "050c5d1f"],
  [true, "070c6045"],
  [false, "040c5b8c"],
  [0, "ea2e42f2"],
  [[0.1 + 0.2, 1e21, -1.5, 3, 5e-324, 1.7976931348623157e308], "6f66dc80"],
  ["Khumbu Icefall – Camp 1, 6,065 m", "83339755"],
  [{ b: 1, a: [true, false, "é"], c: { d: -0 } }, "60529466"],
  [{}, "ca71aada"],
  [{ a: null }, "63060d98"],
  [
    {
      rules: { "mountain-clock": { date: "2026-04-20", time: "04:00", steps: 0, skipped: 0 } },
      random: [1, -2, 3, -4],
    },
    "c53b9ee6",
  ],
];

describe("ReplayDigest", () => {
  it("gives the digests the Godot game's tests pin", () => {
    for (const [value, digest] of PINNED) {
      expect(ReplayDigest.of(value)).toBe(digest);
    }
  });

  it("reads an object's keys in order, whatever order they came in", () => {
    expect(ReplayDigest.of({ c: { d: 0 }, a: [true, false, "é"], b: 1 })).toBe("60529466");
  });

  it("leaves out a key left undefined, as JSON does, but not one that's null", () => {
    expect(ReplayDigest.of({ a: undefined })).toBe(ReplayDigest.of({}));
    expect(ReplayDigest.of({ a: null })).not.toBe(ReplayDigest.of({}));
  });

  it("reads nought as nought, whatever its sign, and tells every kind of value apart", () => {
    expect(ReplayDigest.of(-0)).toBe(ReplayDigest.of(0));
    const kinds = [null, false, true, 0, "", [], {}, [null], { "": null }];
    expect(new Set(kinds.map((kind) => ReplayDigest.of(kind))).size).toBe(kinds.length);
  });
});

/**
 * The expeditions the Godot game plays the same as today's (#399): each recorded once, a careful
 * player's crossings and a day at Base Camp, played here again from what its players did, and
 * held to the digests of its states, so that a change to today's rules shows until the replays
 * are recorded afresh and the Godot game plays them the same again.
 */
describe("The replays the Godot game plays the same", () => {
  for (const recording of RECORDINGS) {
    it(`plays ${recording.name} as it was recorded`, () => {
      if (UPDATE) {
        fs.writeFileSync(file(recording.name), `${JSON.stringify(record(recording, knowledge))}\n`);
      }
      const replay = JSON.parse(fs.readFileSync(file(recording.name), "utf8")) as Replay;

      expect(
        divergence(replay, recording, knowledge, EVERY),
        "Today's rules play it otherwise: if that's meant, UPDATE_REPLAYS=1 records it afresh, and the Godot game's core has to follow (godot/core/README.md → Replays)",
      ).toBeNull();
    }, 120_000);
  }
});
