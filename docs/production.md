# Production

Where the game runs for real: the hosting, how a change gets there, its secrets. Whoever changes the hosting keeps this page true. The game is published free as a static site on GitHub Pages, with a small room server on Cloudflare Workers and Durable Objects for co-op ([../spec.md](../spec.md) → Technical architecture): every merge into `main` goes live (GitHub flow, #300). The Godot game, which the game is moving to (#397), goes out as a Windows build on a GitHub release instead (The Windows build, below).

## The hosting

- **The game:** GitHub Pages of this repository, https://albalaeff.github.io/Everest-Game/: The game, below.
- **The room server:** the Worker `everest-room`, at https://everest-room.alexalbalaeff.workers.dev, on the Cloudflare account **Everest Cloudflare (albalaeff)**, albalaeff's, on the free plan with no card ([conventions/room-server.md](conventions/room-server.md)). Each room is a Durable Object of the class `RoomObject`, stored in SQLite, the only kind the free plan runs. The job that publishes the game deploys it (The game, below); its address is the build's `VITE_ROOM_SERVER`.
  - **Rooms are never deleted:** a paused room waits with its climbers where they were. A room saved by a build the current one can't go on with is kept as well, and its players are told so.
  - **The free plan's daily limits** are 100,000 requests and 13,000 GB·s of Durable Objects. A room in play counts 128 MB for every second anyone's in it, so the day holds about 28 hours of rooms in play. Writes are limited too, to 100,000 rows: a room writes a few every ten seconds of play. albalaeff watches them, on the dashboard: Workers & Pages → `everest-room` → Metrics.
- **Secrets:** in the repository's Actions secrets, nothing in git. `CLOUDFLARE_API_TOKEN` is the token `everest-room-server-deploy` (Workers Scripts · Edit, no expiry), and `CLOUDFLARE_ACCOUNT_ID` the account's ID. Nobody can read them back: to change the token, albalaeff edits its rights on Cloudflare, or makes a new one and pastes it over the secret.

## The game

Every merge into `main` is published to https://albalaeff.github.io/Everest-Game/, to open on a PC or a phone; the page's last line names the commit. The job `preview` in `ci.yml` does it once `checks` and `secrets` pass. It deploys the room server first, `wrangler deploy` with the Cloudflare secrets and the commit as `GAME_VERSION`, then builds the page with the same commit, and the job `pages` publishes it with GitHub Pages' own actions: in a job of its own, as `deploy-pages` in the job that uploaded the page found no page to publish (#371). Between the two, a page still open on the old build is asked to reload, and says the game is being updated until the new page is published. Actions → CI → Run workflow on `main` publishes `main` again; re-running an older run would publish its older commit. A merge that breaks the game is undone with a PR that reverts it.

Pages is turned on once, by the repository's owner: Settings → Pages → Source: *GitHub Actions*; its environment, `github-pages`, takes deploys from `main` only (Settings → Environments). Each publish replaces the whole site.

## The Windows build

The Godot game (`godot/`, the move of #397) is built for Windows by `godot.yml` on every push that touches `godot/`; a branch's build is its run's artifact, kept 14 days. On `main`, the job `publish` then puts the build on a GitHub release kept for it and marked latest, so https://github.com/albalaeff/Everest-Game/releases/latest/download/Everest-Windows.zip is always the newest, for anyone, with no login (#405). Each time, the new zip goes up beside the old one and takes its name the moment the old one is deleted, so the link never breaks; then the release moves to a tag of its own on the commit, `windows-<commit>`, the old tags are deleted, and the notes name the commit, as `build.txt` in the zip does. A new tag each time, because the workflow's token may not move a tag past a change to any workflow (GitHub answers 403); making one on the newest commit is allowed. A run older than the build on the release publishes nothing, so re-running an old run is safe; Actions → Godot → Run workflow on `main` publishes `main` again.

Two things keep it working: the release stays the only one marked latest (a release of another kind, later, needs `publish` changed first), and release immutability stays off (Settings → General → Releases), as it forbids replacing the zip.

## A release elsewhere, later

When the game goes to itch.io too, a release can be a tag on `main`, which a workflow builds and uploads with butler, beside the room server's Worker of its own; nothing builds one yet. `main` stays the only long-lived branch (#300).

## Monitoring

<What watches the site and the room server, and where their errors are read.>
