/** The air round the player this frame, as the 3D picture tells it (#371): how hard the wind
 * blows, 0 to 1, as it gusts, and how hard a gust on its way to jolt the climbers does; how far
 * into a tent they are, 0 outside to 1 sat in it, and whether its stove burns; how far off the
 * nearest tent outside is, in metres, and to which side, if one is near; how warm the day is for
 * the ice, 0 in the cold of the night to 1 at its warmest; and whether they sleep. */
export interface AirHeard {
  readonly wind: number;
  readonly blowing: number;
  readonly inside: number;
  readonly stove: boolean;
  readonly tent: { readonly distance: number; readonly pan: number } | null;
  readonly warmth: number;
  readonly asleep: boolean;
}
