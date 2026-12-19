import { defineConfig } from "vitest/config";

export default defineConfig({
  // Vite is retained for Vitest and the internal Godot migration reference page.
  base: "./",
  test: {
    include: ["src/**/*.test.ts"],
  },
});
