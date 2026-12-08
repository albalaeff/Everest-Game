/**
 * The recordings' takes as they're packed in `public/sounds/` (#371): each kind of take, the
 * sprite it's in, and each take's start and length there in seconds, the silence after it
 * in its length; each loop, its sprite, where its cycle starts and how long the cycle is, the
 * cycle's own end before it and its own start after it, so the loop plays seamless from
 * anywhere. Written with the sprites from the recordings `public/sounds/CREDITS.md` lists.
 */

export const SPRITES = ["steps", "gear", "air", "glacier", "breath", "camp"] as const;
export type SpriteName = (typeof SPRITES)[number];

/** A take: where it starts in its sprite, and how long it is, in seconds. */
export type Take = readonly [start: number, length: number];

export const TAKES = {
  /** A boot in hard, cold snow, crunching. */
  "snow-cold": {
    sprite: "steps",
    takes: [
      [0.15, 0.4175],
      [0.6675, 0.53],
      [1.2975, 0.5475],
      [1.945, 0.485],
      [2.53, 0.6725],
      [3.3025, 0.5125],
      [3.915, 0.4025],
      [4.4175, 0.4075],
      [4.925, 0.5375],
      [5.5625, 0.7925],
    ],
  },
  /** A boot in snow the sun has softened. */
  "snow-soft": {
    sprite: "steps",
    takes: [
      [6.455, 0.4675],
      [7.0225, 0.345],
      [7.4675, 0.4125],
      [7.98, 0.3625],
      [8.4425, 0.4875],
      [9.03, 0.595],
      [9.725, 0.4225],
      [10.2475, 0.5375],
      [10.885, 0.48],
      [11.465, 0.5025],
    ],
  },
  /** Crampons on hard ice. */
  ice: {
    sprite: "steps",
    takes: [
      [12.0675, 0.4625],
      [12.63, 0.535],
      [13.265, 0.325],
      [13.69, 0.3975],
      [14.1876, 0.585],
      [14.8725, 0.73],
      [15.7025, 0.4775],
      [16.28, 0.3325],
    ],
  },
  /** The crampons' points biting, steel on a hard face. */
  points: {
    sprite: "steps",
    takes: [
      [16.7125, 0.2575],
      [17.07, 0.425],
      [17.595, 0.59],
      [18.285, 0.63],
      [19.015, 0.63],
      [19.745, 0.3975],
      [20.2425, 0.4575],
      [20.8, 0.4025],
    ],
  },
  /** A boot on the moraine's stones. */
  rock: {
    sprite: "steps",
    takes: [
      [21.3025, 0.53],
      [21.9325, 0.41],
      [22.4425, 0.4575],
      [23, 0.52],
      [23.62, 0.45],
      [24.17, 0.3],
      [24.57, 0.3175],
      [24.9876, 0.6275],
      [25.7151, 0.585],
      [26.4, 0.3775],
    ],
  },
  /** A boot on a ladder's aluminium rung. */
  rung: {
    sprite: "steps",
    takes: [
      [26.8776, 0.3],
      [27.2776, 0.395],
      [27.7726, 0.3675],
      [28.24, 0.3975],
      [28.7376, 0.4],
      [29.2376, 0.4375],
      [29.775, 0.315],
      [30.19, 0.27],
      [30.56, 0.8075],
      [31.4675, 0.3725],
    ],
  },
  /** The front points kicked into a face of ice. */
  face: {
    sprite: "steps",
    takes: [
      [31.94, 0.26],
      [32.3, 0.27],
      [32.67, 0.36],
      [33.13, 0.42],
      [33.65, 0.26],
      [34.01, 0.24],
    ],
  },
  /** An ice tool's pick going into the ice. */
  strike: {
    sprite: "gear",
    takes: [
      [0.15, 0.356],
      [0.606, 0.356],
      [1.062, 0.356],
      [1.518, 0.356],
      [1.974, 0.25],
      [2.324, 0.265],
      [2.689, 0.275],
    ],
  },
  /** A pick that shatters the ice and bites poorly. */
  "strike-poor": {
    sprite: "gear",
    takes: [
      [3.0641, 0.63],
      [3.7941, 0.65],
      [4.5441, 0.49],
      [5.1341, 0.45],
      [5.6841, 0.445],
    ],
  },
  /** A pick worked out of the ice. */
  pull: {
    sprite: "gear",
    takes: [
      [6.2291, 0.41],
      [6.7391, 0.4],
      [7.2391, 0.39],
    ],
  },
  /** A carabiner's gate opened. */
  gate: {
    sprite: "gear",
    takes: [
      [7.7291, 0.216],
      [8.0451, 0.216],
      [8.3611, 0.216],
      [8.6771, 0.216],
      [8.9931, 0.216],
      [9.3091, 0.216],
    ],
  },
  /** A carabiner's gate snapped shut on a rope. */
  clip: {
    sprite: "gear",
    takes: [
      [9.6251, 0.247],
      [9.9721, 0.238],
      [10.3101, 0.237],
      [10.6471, 0.25],
      [10.9971, 0.226],
      [11.3232, 0.226],
      [11.6492, 0.226],
    ],
  },
  /** A carabiner off a rope, its gate open and shut. */
  unclip: {
    sprite: "gear",
    takes: [
      [11.9752, 0.357],
      [12.4322, 0.362],
      [12.8942, 0.35],
    ],
  },
  /** A carabiner off the harness's gear loop, or back on it. */
  jingle: {
    sprite: "gear",
    takes: [
      [13.3442, 0.38],
      [13.8242, 0.48],
      [14.4042, 0.54],
      [15.0442, 0.5],
      [15.6442, 0.5],
      [16.2442, 0.5],
      [16.8442, 0.51],
      [17.4542, 0.41],
    ],
  },
  /** The jumar slid up a rope, its cam biting. */
  jumar: {
    sprite: "gear",
    takes: [
      [17.9642, 0.774],
      [18.8382, 0.774],
      [19.7122, 0.724],
      [20.5361, 0.724],
    ],
  },
  /** A gust of wind. */
  gust: {
    sprite: "air",
    takes: [
      [0.15, 5.85],
      [6.1, 5.85],
      [12.05, 5.65],
      [17.8, 5.85],
    ],
  },
  /** The glacier's ice creaking and cracking. */
  creak: {
    sprite: "glacier",
    takes: [
      [0.15, 1.9],
      [2.15, 1.65],
      [3.9, 1.81],
      [5.81, 2.28],
    ],
  },
  /** A deep crack in the ice. */
  crack: {
    sprite: "glacier",
    takes: [
      [8.19, 1.62],
      [9.91, 1.67],
      [11.68, 1.15],
      [12.93, 1.67],
      [14.7, 1.87],
    ],
  },
  /** The ice moving, a low groan. */
  groan: {
    sprite: "glacier",
    takes: [
      [16.67, 3.9],
      [20.67, 3.75],
    ],
  },
  /** A serac coming down. */
  collapse: {
    sprite: "glacier",
    takes: [
      [24.52, 11.05],
      [35.67, 9.35],
      [45.12, 9.75],
    ],
  },
  /** An avalanche. */
  avalanche: {
    sprite: "glacier",
    takes: [
      [54.97, 12.05],
      [67.12, 12.05],
    ],
  },
  /** Snow giving way and pouring down. */
  slough: {
    sprite: "glacier",
    takes: [
      [79.27, 4.85],
      [84.22, 2.85],
      [87.17, 2.85],
    ],
  },
  /** A breath out, hard. */
  "breath-out": {
    sprite: "breath",
    takes: [
      [0.15, 0.61],
      [0.86, 0.629],
      [1.589, 0.595],
      [2.284, 0.6],
      [2.984, 0.632],
      [3.716, 0.623],
      [4.439, 0.62],
      [5.159, 0.635],
    ],
  },
  /** A breath in. */
  "breath-in": {
    sprite: "breath",
    takes: [
      [5.8941, 0.55],
      [6.5441, 0.522],
      [7.1661, 0.598],
      [7.8641, 0.515],
      [8.4791, 0.56],
      [9.1391, 0.552],
      [9.7911, 0.57],
      [10.4611, 0.543],
    ],
  },
} as const satisfies Readonly<Record<string, { sprite: SpriteName; takes: readonly Take[] }>>;
export type TakeKind = keyof typeof TAKES;

export const LOOPS = {
  /** The wind over the glacier. */
  wind: { sprite: "air", from: 24, length: 20 },
  /** A snowstorm's wind. */
  storm: { sprite: "air", from: 44.65, length: 20 },
  /** The wind whistling over ridges. */
  whistle: { sprite: "air", from: 65.3, length: 17.5 },
  /** A gas stove's roar. */
  stove: { sprite: "camp", from: 0.4, length: 6.8 },
  /** A tent's fabric in the wind. */
  tent: { sprite: "camp", from: 7.85, length: 14 },
} as const satisfies Readonly<Record<string, { sprite: SpriteName; from: number; length: number }>>;
export type LoopKind = keyof typeof LOOPS;
