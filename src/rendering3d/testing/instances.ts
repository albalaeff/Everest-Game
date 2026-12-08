/** A class's constructor, abstract or not, whatever it takes. */
type Constructor = abstract new (...args: never) => object;

/**
 * The value, as the instance of `type` it must be, checked: a 3D picture's test that meets
 * something else fails there, instead of going on as if it were what it isn't. Lint refuses a bare
 * `as` that makes a value an instance its class's constructor didn't make
 * (`@typescript-eslint/no-unsafe-class-instance-assignment`).
 */
export function instanceOf<C extends Constructor>(value: unknown, type: C): InstanceType<C> {
  if (!(value instanceof type)) {
    throw new Error(`Not a ${type.name}`);
  }
  return value as InstanceType<C>;
}

/** Each of the values, as the instance of `type` each must be, checked as `instanceOf` does. */
export function instancesOf<C extends Constructor>(
  values: readonly unknown[],
  type: C,
): InstanceType<C>[] {
  return values.map((value) => instanceOf(value, type));
}
