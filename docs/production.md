# Production

The supported game is a Godot Windows desktop build distributed via GitHub releases. The Cloudflare Worker and Durable Objects are retained for planned Godot co-op. The standalone browser game and its Pages deployment are retired (#402, #337).

## The hosting

- **The game:** Windows release (The Windows build, below).
- **The room server:** the Worker `everest-room`, at https://everest-room.alexalbalaeff.workers.dev, on the Cloudflare account **Everest Cloudflare (albalaeff)**, albalaeff's, on the free plan with no card ([conventions/room-server.md](conventions/room-server.md)). Each room is a Durable Object of the class `RoomObject`, stored in SQLite, the only kind the free plan runs. Its deployment is manual only (The room deployment, below).
  - **Rooms are never deleted:** a paused room waits with its climbers where they were. A room saved by a build the current one can't go on with is kept as well, and its players are told so.
  - **The free plan's daily limits** are 100,000 requests and 13,000 GB·s of Durable Objects. A room in play counts 128 MB for every second anyone's in it, so the day holds about 28 hours of rooms in play. Writes are limited too, to 100,000 rows: a room writes a few every ten seconds of play. albalaeff watches them, on the dashboard: Workers & Pages → `everest-room` → Metrics.
- **Secrets:** in the repository's Actions secrets, nothing in git. `CLOUDFLARE_API_TOKEN` is the token `everest-room-server-deploy` (Workers Scripts · Edit, no expiry), and `CLOUDFLARE_ACCOUNT_ID` the account's ID. Nobody can read them back: to change the token, albalaeff edits its rights on Cloudflare, or makes a new one and pastes it over the secret.

## The room deployment

CI no longer deploys the room Worker on a push, PR, Dependabot merge or ordinary manual CI run. The existing Worker, its deployed `GAME_VERSION`, SQLite Durable Objects, migrations and saved rooms are left untouched. The frozen Pages client was built with a specific commit, not necessarily the latest `main`. The Worker rejects any client whose `hello.version` differs from its `GAME_VERSION`, so changing that binding without matching client compatibility would stop existing browser co-op.

For a future deliberate deployment, use Actions → **Room server deployment (manual)** (`room-deploy.yml`) on `main` only. Before dispatching:

1. Establish the exact supported client's full build SHA from verified release/deployment evidence (not a guess based on `main`), and verify that the Worker at that same revision is compatible with the client handshake, simulation and persisted-room format. Review the existing Worker configuration/migrations and test compatibility without modifying production rooms. If the matching source or compatibility cannot be established, do not deploy.
2. Enter that full SHA as `compatible_version`, and set `compatibility_confirmed` only after that review. The workflow rejects non-commit or non-main-ancestor revisions, checks out the specified revision rather than latest main, runs the shared TypeScript tests/type checks and bundles the Worker in dry-run mode.
3. Only this explicitly confirmed workflow can invoke Wrangler with production credentials, deploying the chosen revision with the same explicit `GAME_VERSION`. Do not use it to bypass the version check, change storage or retire the hosted site. A later Godot co-op versioning transition needs its own compatibility review before deployment.

Do not rerun pre-retirement CI workflows: historical workflow definitions still contain the old automatic deploy and Pages steps. Check that any earlier publishing run has finished before the cutover.

The last published GitHub Pages site and the repository's Pages configuration are not deleted by this PR. No new Pages artifacts or deployments are produced. Any live site decommissioning or saved-data changes require separate review.

## The Windows build

The Godot game (`godot/`, the move of #397) is built for Windows by `godot.yml` on every push that touches `godot/`; a branch's build is its run's artifact, kept 14 days. On `main`, the job `publish` then puts the build on a GitHub release kept for it and marked latest, so https://github.com/albalaeff/Everest-Game/releases/latest/download/Everest-Windows.zip is always the newest, for anyone, with no login (#405). Each time, the new zip goes up beside the old one and takes its name the moment the old one is deleted, so the link never breaks; then the release moves to a tag of its own on the commit, `windows-<commit>`, the old tags are deleted, and the notes name the commit, as `build.txt` in the zip does. A new tag each time, because the workflow's token may not move a tag past a change to any workflow (GitHub answers 403); making one on the newest commit is allowed. A run older than the build on the release publishes nothing, so re-running an old run is safe; Actions → Godot → Run workflow on `main` publishes `main` again.

Two things keep it working: the release stays the only one marked latest (a release of another kind, later, needs `publish` changed first), and release immutability stays off (Settings → General → Releases), as it forbids replacing the zip.

### Verifying a build and its sources

For the [Windows download](../README.md#verify-the-windows-download), the publish job attests the finished ZIP and `Credits/Everest-source.sha256` together before upload. It compares the uploaded asset’s SHA-256 with the local ZIP before replacing the previous download. Only the official repository’s `main` release job has signing permissions in this workflow.

Keep the ZIP, the attestation and the commit URL from `build.txt` together when documenting a release. The inventory contains hashes of the tracked files in the clean Linux checkout before import, including third-party materials. To verify the inventory separately, run the README command with the inventory path in place of the ZIP and add `--source-digest` followed by the full commit ID. From a clean Linux checkout of that commit, run `sha256sum --check --strict --quiet /path/to/Everest-source.sha256`. Check the license of each matching file before drawing conclusions about reuse. These records document what the workflow built and when. They do not establish who owns each work.

## A release elsewhere, later

When the game goes to itch.io too, a release can be a tag on `main`, which a workflow builds and uploads with butler, beside the room server's Worker of its own; nothing builds one yet. `main` stays the only long-lived branch (#300).

## Monitoring

<What watches the site and the room server, and where their errors are read.>
