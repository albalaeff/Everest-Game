# Browser retirement dependency inventory (#402 / #337)

Scope: retire the player-facing PixiJS and three.js browser clients, not the Godot
migration's reference implementation. This inventory is based on the main tree at
`cc1661a` before the retirement changes.

| Surface | Dependency / consumer | Disposition |
| --- | --- | --- |
| `index.html`, `src/main.ts`, `src/style.css`, `src/page`, `src/input`, `src/interface` | Player page (2D/3D), also driven by the two Godot extraction tools below | Remove the public root and npm player launch/build commands; retain a clearly named internal reference page and its implementation for extraction. |
| `src/rendering` (PixiJS), `src/rendering3d` (three.js), `public/models`, `public/sounds` | Godot fixture generators import both renderer trees; the export tools load the 3D scene, and Godot tests compare sound assets directly | Retain source, assets, credits and reference tests. Full deletion requires replacing these consumers first. |
| `godot/tools/export-level.mjs`, `capture-views.mjs` | Use Vite, Chromium and Playwright to drive the old page, extract meshes/light and record matching views | Retain; point explicitly at the reference page. No browser game E2E in CI. |
| `godot/tools/*-fixtures.ts` | Import renderer geometry, gait, ropes, camps, content, shared physics and reference assets | Retain; these are Godot test fixture regeneration tools, not shipped clients. |
| `godot/tests/Sound/MixTests.cs` | Reads `src/sound/takes.ts` and compares `public/sounds` with `godot/sounds` | Preserve both source and assets. |
| `src/content/godot-replays.test.ts`, `src/content/testing`, `godot/core-tests/Replays` | Cross-engine replay checks and fixture regeneration | Preserve, including Vitest and Vite's JSON/glob support. |
| `e2e/`, `playwright.config.ts`, `playwright.2d.config.ts` | Browser user stories (PC and mobile), including old browser-room integration | Remove. Keep pure room protocol/server tests in `src/room` and reference room-client tests. |
| `package.json`, `package-lock.json`, TypeScript/ESLint/Prettier configs | Shared worker and TS reference checks, Vite reference tooling, three.js/PixiJS | Keep shared packages and checks; replace E2E-only `@playwright/test` with direct `playwright` for Godot tools. |
| `src/room`, `wrangler.jsonc`, `src/simulation`, `src/physics`, `src/agents`, `src/content`, `src/saves`, `content/` | Worker authoritative simulation, durable rooms, facts, replay tests, ported Godot systems | Preserve for planned Godot co-op; no protocol, storage, migrations, or knowledge changes. |
| `.github/workflows/ci.yml` | Required `checks` and `secrets`; `preview` deploys the room Worker before the browser build; `pages` publishes the browser artifact | Keep Python and TS checks, secrets and Dependabot. Remove browser E2E and Pages publishing only; separate Worker deployment into an explicit, compatibility-verified manual workflow; leave the live binding untouched. |
| `.github/workflows/godot.yml`, `godot/` | .NET 10/Godot 4.8 Mono tests, import, strict C# build, Windows export and release | Preserve pipeline, C# sources, tests and Windows release behavior. |
| `.github/workflows/audit.yml`, `.github/dependabot.yml`, `.gitleaksignore`, licensing/credits | Security and attribution for retained code | Preserve. |

Stopping automatic Pages and Worker deployment leaves the last published site and the deployed Worker version unchanged. It does not delete releases,
saved browser data or Cloudflare Durable Objects. Production decommissioning and
any retirement of the internal reference implementation require separate review.
