# Everest

A 2D browser game: a simulator-trainer for climbing Everest by the South route. The player completes a whole expedition in about 2 hours and learns the decisions that save lives in real mountains: the turnaround time, the symptoms of altitude illness, the oxygen arithmetic, staying clipped in. Every number and piece of advice comes from an open source and says so; the game replaces no course, instructor or doctor, and says that too. [spec.md](spec.md) is the plan: the concept, the systems, the gameplay, co-op, the training, the real accidents, the architecture and the development plan.

The game is moving to Godot, as a Windows desktop game (#397). Its newest build is always [Everest-Windows.zip](https://github.com/albalaeff/Everest-Game/releases/latest/download/Everest-Windows.zip), made again on every merge that touches `godot/`; [godot/README.md](godot/README.md) → Running it says how to start it.

## Contents

- [Architecture](#architecture)
- [Local development](#local-development)
- [God mode](#god-mode)
- [The game in 3D](#the-game-in-3d)
- [Agents](#agents)
- [Tests](#tests)
- [Deployment](#deployment)
- [The project board](#the-project-board)
- [Repository settings](#repository-settings)

## Architecture

The game is a static TypeScript site that runs in the browser ([spec.md](spec.md) → Technical architecture): a simulation core (body, oxygen, weather, time, hazards; the same result for the same seed), agents and slope physics on it, PixiJS rendering with HTML and CSS for the interface and Web Audio for sound, and JSON content: the route, the scenarios, and the knowledge base of facts with their sources. For co-op, a room server on Cloudflare Workers runs the same core. [docs/conventions.md](docs/conventions.md) → Modules has the rules between them, and [docs/guidelines.md](docs/guidelines.md) how the game looks, sounds and handles.

The game's project is at the root of the repository: Vite builds `index.html` and `src/` into the static site, on Node 24 and npm. So far it's the simulation core in `src/simulation/` ([docs/conventions/simulation-core.md](docs/conventions/simulation-core.md)), the slope physics on it in `src/physics/` ([docs/conventions/slope-physics.md](docs/conventions/slope-physics.md)), the agents in `src/agents/`, Pemba the climbers' Sherpa first ([docs/conventions/agents.md](docs/conventions/agents.md)), the input layer in `src/input/` ([docs/conventions/input.md](docs/conventions/input.md)), the interface in `src/interface/` (the disclaimer the game opens on, with its beta mark while any record of the knowledge base isn't `expert-reviewed`), the PixiJS rendering in `src/rendering/` and the page that runs the game in `src/page/` ([docs/conventions/rendering.md](docs/conventions/rendering.md)), with the three.js picture of the Icefall in first person beside it in `src/rendering3d/`, opened with `?3d` ([docs/conventions/rendering-3d.md](docs/conventions/rendering-3d.md), #311), and what's heard in it, real recordings played by Web Audio in `src/sound/` (#352, #371; `public/sounds/CREDITS.md`): a climber crossing the Khumbu Icefall from Base Camp to Camp 1 (`content/route/icefall.json`, read by `src/content/`), with the camera following, alone, saved on the device (`src/saves/`), or with a friend, in a room of the room server (`src/room/`, [docs/conventions/room-server.md](docs/conventions/room-server.md)); the other modules come with their issues. Beside it the repository holds the spec, the workflow ([CLAUDE.md](CLAUDE.md), `scripts/`, `.claude/`), the docs and the knowledge base: the fact records in `content/facts/` ([docs/conventions/knowledge-base.md](docs/conventions/knowledge-base.md)).

## Local development

New here, or on a new workstation? [docs/developer-setup.md](docs/developer-setup.md) goes from a bare machine to a working checkout, with Claude Code doing most of it, and `uv run python scripts/check_setup.py` shows what's still missing.

You need Python 3.14 and [uv](https://docs.astral.sh/uv/) for the workflow's scripts, and Node 24 or later, with its npm, for the game.

```
uv sync                                  # the scripts' dependencies, including the dev tools
npm ci                                   # the game's
npx playwright install chromium webkit   # the browsers of its page tests, once per machine
```

The game:

```
npm run dev                    # at http://localhost:5173, reloading as you edit
npm run dev -- --host          # on your network too, to open it on a phone
npm run build                  # the static site, in dist/
npm run preview                # what's in dist/, at http://localhost:4173
npm run room                   # the room server, at http://localhost:8787, for [Together]
npm run room -- --ip 0.0.0.0   # on your network too, for a phone's
```

A page served on this machine finds the room server on its own host; `npm run room` keeps its rooms in `.wrangler/state/`.

## God mode

`?god` in the address (`http://localhost:4173/?god`, or the live site's) gives the climb alone a tester's powers (#245): go anywhere on the route and set a scenario up there, rather than walk from Base Camp for minutes. It keeps a climb of its own on the device, so the player's own climb isn't touched; a room has none. To look at a part of the route or a scenario, by hand or as Claude in a browser, use it.

- **The panel:** `[God mode]`, beside `[Graphics]`, opens it. Go to a place of the list (the camps, the parts of the route, the ladders, the steps of ice, the hazards' stretches and where the seed staged its training), to metres along the ground, or to where the next click on the slope lands: you arrive on your feet, clipped to the rope there, Pemba with you; under a ladder you stand at its nearer end, on a step of ice at its foot or its top. Set the clock on to a time of day, the speed (×1, ×5, ×20) and the weather; stage a serac collapse over you, the ladder ahead breaking, a gust, a twist on a lashed ladder, a slip or a broken leg, for Pemba to rescue you; stay immortal.
- **A script** (a story, Claude in a browser) has the same on `window.everest.god`:

  ```js
  const god = window.everest.god;
  god.places; // [{ id: "ladder:big-crevasse", kind: "ladder", name: "big-crevasse", along: 318.75 }, ...]
  god.teleport("face:upper-icefall"); // the crux; or metres along: god.teleport(312.5)
  god.teleport("camp:camp-1", "pemba"); // Pemba alone
  god.where; // { along, altitude, sherpa }
  god.hour("13:00"); // the next 13:00: the clock never runs back
  god.weather("snow"); // clear, cloud, snow or wind
  god.speed(20);
  god.serac(); // a collapse over you: it cracks at once
  god.ladder(); // the next ladder long enough to break, or god.ladder("big-crevasse")
  god.jolt("gust"); // or "twist", on a lashed ladder
  god.slip();
  god.calm(); // no gust nor twist from now on: for a long scenario with no chance of its own
  god.injure(); // your leg breaks where you stand, and Pemba comes to you
  god.injure({ part: "arm", kind: "open-fracture" }, "pemba", 52); // his arm, on a crevasse's floor
  god.immortal(true);
  ```

- **Flying, in 3D** (#330): with `?3d&god`, `V` takes the camera off the climber's eyes, to fly anywhere over the Icefall and back; while it flies, `W` and `S` go where you look, `A` and `D` to the sides, `Space` up and `C` down, `Shift` five times faster, and `L` puts you down on the route under the camera, Pemba with you. The climb hears none of these keys, and a click on the picture only takes hold of the mouse to look; you see your own climber whole. A script has the same on `window.everest.fly`:

  ```js
  const fly = window.everest.fly;
  fly.over("ladder:big-crevasse"); // 25 m over a place of god.places and 35 m behind it, looking at it
  fly.over(400, 300, 400); // or metres along the ground, from 300 m up and 400 m back
  fly.to(0, 120, -150, 0, -0.6); // a point of the world, x right, y up, z down the valley; yaw, pitch
  fly.move(20, 0, 5); // metres ahead where it looks, to the right, and up
  fly.where; // { x, y, z, yaw, pitch, along }: along, the route's metres under the camera
  fly.land(); // the climber on the route under the camera, and the eyes theirs again
  fly.off(); // back to the eyes, the climber where they were
  ```

- **In a story:** `openTheGameAsGod` in `e2e/climb.ts` sets off with it, and `e2e/god.spec.ts` uses it; `e2e/rescue.spec.ts` stages an injury with it and runs a rescue's long waits faster.

## The game in 3D

`?3d` in the address (`http://localhost:5173/?3d`, or the live site's) draws the climb alone through the climber's own eyes, in three dimensions (#311): the Icefall, on the same simulation as the 2D game, which stays as it is without it. `?3d&god` adds the god mode's powers, and its flight over the level (README → God mode).

- **Looking:** a click on the picture takes hold of the mouse, which then turns the head (Esc lets it go); looking down shows your own body. `A` and `D` turn the head too.
- **Walking:** `W` goes forward, the way you look along the route, onto the ladders and up them; `S` goes back. The other keys are the 2D game's.
- **Tools:** a click swings the ice axe into the ice in front of you, as high as you look; looking down at your boots, it's the crampons.
- **Ropes:** the fixed lines and the cowstails hang, sag, swing and lie on the snow by a rope physics of the game's own (`SoftRope`), stepped in short steps each frame, every piece at its length. Holding `Space` on a fixed line takes the jumar in hand and slides it up the rope with each step; the clips, the changeovers at the anchors and the lowers are drawn as the 2D game's keys make them, the body bending and turning for a rope lying low and the carabiner's gate opening as the rope goes in, and the player's own hands are a scanned glove, open or closed round what they hold ([docs/conventions/rendering-3d.md](docs/conventions/rendering-3d.md) → The ropes are physical).
- **Tents:** at a camp, `T` at a tent's door, or the button over it once you turn to it, takes you in, in first person; inside, the tent's panel lies over the picture, and `T` again takes you out.
- **Sound** (#371): what you hear is real recordings, CC0 or CC BY 4.0 from [Freesound](https://freesound.org), each credited in `public/sounds/CREDITS.md`: the boots in cold and in softened snow, on ice, the moraine's stones and the ladders' rungs, the picks and the rope work's steel, the wind and its gusts, the tents and the stove, the glacier creaking and its seracs falling, and your own breath. It starts with your first key or click, as browsers ask. A new sound is takes cut from a recording, mono, levelled to the others' loudness and faded in and out, packed into one of the six sprites in `public/sounds/` (MP3, 64 to 96 kbit/s) and placed by its times in `src/sound/takes.ts`, with its credit. A script reads `window.everest.heard()`: how many takes of each kind have played.
- **Models:** the places' models (#314) are in `public/models/`, the climbers' beside their code (below), each credited in `public/models/CREDITS.md` with its maker, licence and page: CC0 or CC BY only, never NoDerivatives, since the game ships a changed copy. Shrink a model before you commit it, with [glTF-Transform](https://gltf-transform.dev/): `npx @gltf-transform/cli weld in.glb a.glb`, then `simplify a.glb b.glb --ratio 0.5 --error 0.001` while it looks the same, `resize b.glb c.glb --width 512 --height 512`, and `prune c.glb out.glb`; a rock or a tool is a few thousand triangles and a few hundred kilobytes.
- **How fast it draws:** the test machine is a laptop with Intel UHD graphics at 1920×1080, and the game holds 60 frames a second there. `#slope`'s `data-triangles` says how much the level asks of a graphics card, and `[Graphics]` sets the budget of pixels; a picture whose frames run long is drawn softer by itself ([docs/conventions/rendering-3d.md](docs/conventions/rendering-3d.md)). Started with `--disable-gpu-vsync --disable-frame-rate-limit`, Chromium isn't held to the screen's 60 a second: the frames `requestAnimationFrame` gets in a few seconds then say what the card can do.
- **Measuring a change:** [scripts/frame-times.js](scripts/frame-times.js), run in the page of a climb set off with `?3d&god` (Chrome DevTools' `evaluate_script` with `sourcePath`, or pasted into the console and called), takes the climber to Base Camp at night, the maze by day, the big crevasse, the Upper Icefall and Camp 1, and looks down there. At each place it times the frames for 4 seconds, with the screen's 60 a second left on. It gives the median and worst frame, the late ones, and how long the page's code and the graphics card took of each frame. The card's time comes from WebGL's timer query, which costs the frame nothing, and is what a change adds to. A PR states those before and after, on a page just opened each time: a picture that drew softer after long frames (`sharpness` in the result) has fewer pixels to draw. Not a DevTools trace: it takes a screenshot every frame, and under one the same page's frames ran a median of 16.9 ms and at worst 29.9 ms, against 16.7 and 17.5 timed in the page (#323).
- **A script** has `window.everest.look(yaw, pitch)`, the head's turn in radians, left of up the valley and up from level.
- **What it loads, and whose it is** (#324): the climbers' faces are Microsoft Rocketbox avatars' heads (MIT, [src/rendering3d/heads/LICENSE.md](src/rendering3d/heads/LICENSE.md)); their clothes' cloth is from Poly Haven's scans (CC0, [src/rendering3d/cloth/LICENSE.md](src/rendering3d/cloth/LICENSE.md)); their helmets, goggles, boots, crampons, ice axes and packs are Sketchfab models under CC BY 4.0 by Mayday Academy, BlurryRender, inciprocal, Amad Junaid, KwintenH and Marco Workspace ([src/rendering3d/gear/LICENSE.md](src/rendering3d/gear/LICENSE.md)), thinned and recoloured for the game, the pack the camps' tents' own (#334); their down jackets and trousers are Sketchfab models under CC BY 4.0 by oluwaphemi and Alexander Kurmanin ([src/rendering3d/garments/LICENSE.md](src/rendering3d/garments/LICENSE.md)), thinned and fitted to the climbers.

## Agents

Work happens on GitHub issues ([CLAUDE.md](CLAUDE.md)). Instead of a Claude Code session in
VS Code taking each one, the **agent manager** can: it watches your issues and starts one
headless Claude Code agent per task, each in its own git worktree. An agent works as a session
would: it posts its plan or preview on the issue, stops, and your reply there starts the next
agent, which goes on to the PR, CI, the merge and the issue's closing. You talk to the agents
on the issues; there's no session to restart and no handoff to watch.

**Setting up.** On a fresh clone, in a terminal (Git Bash on Windows):

```
scripts/setup.sh
```

It checks for Git and uv, installs the dependencies, runs the machine check
(`scripts/check_setup.py`, which includes Claude Code's command line and its sign-in), puts
the `model:*`, `effort:*`, `priority:*` and `compact:*` labels on the repository, and prints
the command that starts the manager. It's safe to run again. Each developer signs in with their own accounts: Git
keeps your GitHub token, and `claude` uses the account your VS Code extension uses (`claude
auth login` if it asks). No secret goes into the repository.

Once per machine, run `claude` in the checkout, accept its trust dialog, then `/exit`. Until
you do, Claude Code ignores the allow list in `.claude/settings.json`, so each agent is
refused nearly every command. The VS Code extension doesn't record this trust, and the
machine check says when it's missing.

**The toolchain first.** An agent runs the checks the definition of done names, so it needs
uv, Claude Code and its trust, and the project's own tools (`PROJECT_CHECKS` in
`scripts/check_setup.py`: Node now, Playwright's browsers with the page). The manager looks at
them as it starts and before each agent. While one is missing, code work waits: the manager
says what and the fix once in its log ("Agents on code work wait: Node: not installed (fix:
winget install …)"), and once on each issue it holds, as a handoff whose next move is
Claude's. A green PR's merge and new prices aren't held. A tool installed after the manager
started isn't on its PATH, which its agents get, so it says when the PATH a new terminal gets
has the tool: restart the manager from a new terminal, and the work held starts. Run
`scripts/check_setup.py` and fix what it names before you start the manager: #16, #17 and #18
each wrote their code blind for want of Node, then stopped, at $7 to $15 a run.

**Running it.** Leave it running in a terminal of its own:

```
uv run python scripts/agent_manager.py             # until Ctrl+C
uv run python scripts/agent_manager.py --dry-run   # what it would run now, running nothing
uv run python scripts/agent_manager.py --once      # what needs doing now, then ends
uv run python scripts/agent_manager.py --issue 7   # a trial: only issue 7's tasks
```

`--once` starts the agents for what needs doing now and ends once they've all stopped, instead
of watching on.

A task whose agent can't start is tried again at the watcher's next look, two minutes later,
and the manager says why once. Most often its branch is checked out in the checkout, after you
ran commands an agent asked for: `git switch main` there, and the next try starts it.

When the account hits Claude's usage limit, an agent ends at once, having done nothing. The
manager keeps its task and starts no agent until the time the limit names, saying so once
("Usage limit: agents wait until 12:00."), or for an hour when it names none. Agents still
running go on, and the next agent on that task carries on in its worktree.

An agent in a new worktree doesn't start cold: the manager first copies the checkout's mypy
cache into it and makes its `.venv` (`uv sync --locked`), and the log's first line says so.
Without the cache, `mypy` took an agent a minute or more.

**How strong an agent is.** An issue's labels choose the agent's model and effort, in Claude
Code's own words: `model:haiku`, `model:sonnet`, `model:opus` or `model:fable`, and
`effort:high`, `effort:xhigh` or `effort:max`. With none, an agent runs on `opus` with
`xhigh` effort. With two in one family, the stronger wins. Fable is on some accounts' plans
only: when a run ends at once because the account lacks its model, the manager starts the job
again on the next model down (`opus`), runs that model's agents on it for the rest of the run,
and says so once; the issue's label stays. The defaults, how
many agents run at once (`max_parallel`, 3), where the worktrees go (`../worktrees`), the
tests' database server (`test_database_url`, for a project with one) and how often the
watcher looks at GitHub (`watch_every_seconds`, 120) are in
[agent-manager.toml](agent-manager.toml). A look that finds nothing changed costs nothing
against GitHub's rate limit: it only asks whether each answer changed.

**Which goes first.** A PR whose CI is green has a lane of its own beside the
`max_parallel` agents, one merge at a time ("at most 3 agents and a merge"), so a merge never
waits behind code work. The rest start in turn: by the issue's `priority:high`,
`priority:medium` or `priority:low` (none is medium), then mid-work (Claude has spoken on it,
or an agent left its worktree) before new, then first come first served. A label changed while
a task waits counts at the next look; a running agent is never stopped for a higher one.

**What an issue builds on.** An issue blocked by #16 in GitHub's own relation
(`scripts/github.py blocked 18 --by 16`), or with a `Depends on #16` line or an `after:16`
label, is blocked while #16 is open: no agent starts on it or its PR, and the console says what it waits
on. When #16 closes, the next look wakes it, and its agent merges `main` in first
(docs/workflow.md → What an issue builds on).

**A green PR's merge.** The agent that opens a PR leaves the closing comment in its
handoff, so once CI is green the manager merges with no agent. First it checks that the PR is
open and mergeable, every CI run passed, and its description closes the issue; that neither
the issue nor the PR is postponed or waits on a person; and that the last word on them is that
handoff, with no review since. Then it does what the agent would: `title --done`, the closing
comment with the cost line (signed `_Claude Code agent manager (<login>)_`), the squash merge,
and the worktree's removal. When a check fails, an agent merges as before, and its prompt and
the console line say which check failed. `--dry-run` says which merges the manager would do
itself.

**The wiki.** Every 6 hours (`wiki_every_hours` in agent-manager.toml) the watcher looks for PRs
merged into `main` since the wiki was last brought up to date (#126), chores
aside. When there are some, the manager clones the
[wiki](https://github.com/albalaeff/Everest-Game/wiki) into a worktree on `main`
(`.agent-runs/wiki`), and an agent reads those PRs and their issues' closing comments and
updates the pages they touch, the "where it stands" dates and the Changelog. Then the manager
commits the pages and pushes them straight to the wiki, with no review: the wiki's history
undoes any edit. The commit's `Main: <sha>` trailer (`Develop:` before #300) names the last `main` commit covered,
and the next run starts from there. A person's own edit to the wiki is kept, and moves nothing.
When two machines' managers update it at once, the first to push wins, and the other drops its
pages, as its log says.

**The wiki with no manager.** Where no manager runs, `uv run python scripts/agent_manager.py
wiki` does the same once, then ends (#295): the look, the agent in `<worktree_dir>/wiki` (its
log in `.agent-runs/wiki.log`), the push, and a line on what it pushed. `--dry-run` says what
it would run; `--model` and `--effort` give its agent a power of its own. It takes no issue
and holds no manager's lock, so a session's watcher goes on; while a manager runs, in this
checkout or the main one, it leaves the wiki to the manager. It exits 1 when the wiki couldn't
be read or its pages weren't pushed. Run it every day from a checkout of its own on `main`,
not the one you work in, whose branch may lack it: a worktree, made once, brought to
`origin/main` before each run.

```
git worktree add --detach ../Everest-Game-wiki origin/main        # once
git -C ../Everest-Game-wiki fetch -q origin
git -C ../Everest-Game-wiki switch -q --detach origin/main
cd ../Everest-Game-wiki && uv run python scripts/agent_manager.py wiki --effort high
```

A scheduled task of the Claude app runs the last three every morning on albalaeff's PC ("Everest
wiki: daily update"); cron or Task Scheduler can do the same. The app starts its runs in the
project's folder, on whatever branch is checked out there, so the task's prompt names the wiki's
checkout.

**How much it reads.** Every reply of an agent's reads its whole conversation again, so Claude
Code compacts an agent's early, and a long run costs less: at a quarter of the window, about
240K tokens, where a session's waits for about 967K (`compact_at_percent` in
agent-manager.toml). For the same reason `scripts/github.py` prints it little:
`api` answers in brief (`--full` for the whole JSON), `pr`, `merge`
and `close` say what they did in a line or a few, and `show <n> --new` prints only the
comments since Claude's last. And an agent is offered only what it can use: Claude
Code's tools for files and commands (`Agent.TOOLS` in `scripts/agent_manager.py`), the
project's settings and hooks, none of yours (`--setting-sources project,local`), one MCP
server, the game's browser (below), none of yours either (`--strict-mcp-config`), and the
web (`WebSearch`, `WebFetch`) only for the sites `.claude/settings.json` names: the
knowledge base's sources. No Skill tool, PowerShell or auto-memory either:
a skill it needs it reads as a file, such as the handoff's format in
`.claude/skills/handoff/SKILL.md`. CLAUDE.md keeps only what agents and sessions both obey;
a session's start and close are in the carryon and handoff skills, and the long form of the
rules in [docs/workflow.md](docs/workflow.md).

**A browser for the game.** An agent has Chrome DevTools (#323): the `chrome-devtools` server
of [.claude/agent-mcp.json](.claude/agent-mcp.json), the manager checkout's, for agents
alone. It's [scripts/devtools_mcp.py](scripts/devtools_mcp.py), which runs
chrome-devtools-mcp 1.14.0 with the flags of the test laptop's user-scope entry: a headless
Chrome at 1920×1080 with WebGL on the graphics card, through D3D11 on Windows. That Chrome
opens this machine's pages alone (`localhost`, `127.0.0.1`), so the browser reads no site the
web rules don't let an agent fetch; `mcp__chrome-devtools` in `.claude/settings.json` lets it
use the tools unasked. The browser draws on the one graphics card, and two at once spoil each
other's frame times, so agents take turns. Before passing on a tool call, the server takes
`gpu.lock` in the main checkout's `.agent-runs/`. While another agent's browser holds it, the
call waits, at most 10 minutes, then fails saying whose it is. Five minutes after the last
call, the server closes its Chrome and lets the lock go; the next call opens a new Chrome with
one blank page, to open the game in again (`list_pages`, then `navigate_page`). To measure a
3D issue's change, an agent starts the game with `npm run dev` in the background and takes the
address it prints, then opens `http://localhost:<port>/?3d&god`. It goes through I understand,
Alone, Climb (the climber's form), Next: the gear check, the three boxes and Set off, and runs
`evaluate_script` with `sourcePath: "scripts/frame-times.js"` and `waitForStableDom: false`
(README → The game in 3D): first before its change, then after it, on a page opened again each
time. When one place's worst frame stands out, it measures again: one long frame in one run
says little. Its PR states both, and it leaves the page on `about:blank`. Tried on 28 Nov 2026:
a Sonnet agent with the manager's flags measured the six places in 1.4 minutes for $0.22.

**An issue that needs more of the window.** An agent that reads more than its share to begin
reads it all again after each compaction, until Claude Code stops it ("Autocompact is
thrashing", #152). The manager then puts `compact:50` on its issue, or `compact:100` after a
run at 50%, and the watcher's next look brings the issue back for an agent that compacts
there; at 100% its log says to split the issue. Put one on yourself for an issue you know is
big. So that it needn't read it all again, the project's hooks (`scripts/handoff_due.py`,
#155) have it write `.agent-runs/notes.md` in its worktree past 80% of its share, as a
session writes its handoff, and put the notes back once Claude Code has compacted it.

**What it leaves.** Each agent's run goes to `.agent-runs/<issue>.log`: its command,
everything it did, and at the end what it cost, how many tokens its first reply read (what
it's offered, before any work) and any command it was refused (those it may run unasked are
listed in `.claude/settings.json`; one it needs is added there by a person, in a PR). An
agent's comments are signed `_Claude Code agent (<login>, <model>/<effort>)_`. Its worktree
goes when it's done, unless something in it isn't on GitHub yet: then it stays, the log says
why, and the next agent on that issue goes on in it.

**Stopping it.** Ctrl+C stops it softly: the watcher stops and no agent starts, the
agents running finish their work, and the manager ends once they have. Ctrl+C again stops
them too; their worktrees stay as they are. Esc meanwhile cancels the soft stop, for a
Ctrl+C pressed by mistake: the watcher starts again, and what waited is taken again at its
first look. Esc needs a terminal: in a pipe or a service the soft stop can't be cancelled.
While the manager runs, a Claude Code session, in VS Code or the Claude app, doesn't watch
or take issues (its watcher ends, saying so), so the two never start the same issue; it
watches again once the manager is stopped. A second session beside one that watches takes
none either: one watcher runs per machine. That holds in every worktree of the repository,
such as the one of its own the Claude app gives each session: the locks that say what runs
are in the main checkout's `.agent-runs/` (#307). To move to another machine, stop the
manager here first.

## Tests

```
uv run pytest                 # everything, in parallel
uv run pytest -m unit         # only the pure tests
uv run pytest tests/x.py      # files or tests named: in one process, as with -n 0
uv run ruff check && uv run ruff format --check && uv run mypy scripts

npm run lint && npm run format:check && npm run typecheck
npm run format                # rewrites what format:check refuses
npm test                      # Vitest
npm run e2e                   # Playwright: the 3D game's stories, on a PC
npm run e2e:2d                # the 2D game's, on a PC and phones: not in CI
npm run e2e:2d -- --project=iphone   # on one of them
```

- **In parallel.** A run of the suite, or of a folder of it, goes to pytest-xdist workers:
  two, and more while there are cores and memory for them, at about half a GiB each
  (`tests/parallel.py`). So tests run in any order, at once: none may rely on another's
  leftovers or write outside its `tmp_path`. A worker takes seconds to start, so a run
  naming files or tests stays in one process.
- **The knowledge base** is checked with the tests: `uv run pytest` fails on a record in
  `content/facts/` without a source or a check date, and on a chronicle short of the
  Himalayan Database's totals (#14); `uv run python scripts/check_facts.py` lists every
  problem by file and record. It fails too on a `medicine` record whose source isn't in the
  medical library, `content/library.json`, and on a source there that no record cites:
  `uv run python scripts/check_library.py` lists those.
  `uv run python scripts/expert_questions.py` prints the questions and `source only` records
  for the guide and for the doctor
  ([docs/conventions/knowledge-base.md](docs/conventions/knowledge-base.md)).
- **The game's checks** run in CI beside these. ESLint and Prettier read `src/`, `e2e/` and
  the config files; `tsc` checks `tsconfig.json`, the browser's code, `tsconfig.core.json`,
  the simulation core alone with no DOM, Node or test tool in scope
  ([docs/conventions/simulation-core.md](docs/conventions/simulation-core.md)),
  `tsconfig.node.json`, what runs on Node, and `tsconfig.worker.json`, the room server's
  Worker, with Cloudflare's types. Vitest runs `src/**/*.test.ts`. Playwright builds the game,
  serves the build and runs the 3D game's stories, `e2e/*3d.spec.ts`, on a PC in Chromium
  (`playwright.config.ts`): the game is made in 3D now, and CI checks only that one. The 2D
  game's stories stay in `e2e/` for a change to what both games share: `npm run e2e:2d`
  (`playwright.2d.config.ts`) runs them with the room server (`npm run room`) on `pc` and
  `android` in Chromium and `iphone` in WebKit, on request only. A headless browser draws
  WebGL in software, so the stories run two browsers at once at most (`workers`), Chromium
  with `--enable-unsafe-swiftshader`, on graphics Low but for the picture's own
  (`e2e/slope.spec.ts`), on a small screen, and the frame rate they see says nothing
  about the game's targets. TypeScript stays on 6.0: typescript-eslint refuses 7.
- **The database test.** The agent manager's one `db` test, for a project whose agents get
  test databases of their own, is skipped without `TEST_DATABASE_URL`.

How to write code and tests here, and the definition of done, are in
[docs/conventions.md](docs/conventions.md). Every change goes through a pull request into
`main`, and CI runs all of the above but the 2D game's stories.

CI also scans for what mustn't be in the repository:

- **Secrets.** Every PR and every push to `main` runs gitleaks over the
  branch's whole history, a PR's with `main`'s (the job `secrets` in `ci.yml`), and prints
  what it finds redacted. Not every branch's, so a finding on one branch fails only
  that branch's PR. `.gitleaksignore` lists the findings that aren't secrets, by fingerprint.
  By hand, every branch: `gitleaks git --log-opts=--all`.
- **Vulnerable dependencies.** `audit.yml` runs pip-audit over `uv.lock`'s packages and
  `npm audit` over `package-lock.json`'s every Monday and on a PR that changes either. A
  vulnerability found on a Monday isn't a PR's fault, so no PR needs this check: GitHub mails
  a failed scheduled run to whoever last changed its schedule. Actions → Dependency audit →
  Run workflow runs it now. The game's audit fails on any advisory in what ships to players
  (`npm audit --omit=dev`), but only on a high or critical one in the build and test tools
  (`--audit-level=high`): a moderate one there waits for the fix to reach them.
  Dependabot (`.github/dependabot.yml`) brings the fixes and the new releases: every Monday a PR
  for each group, the game's tools, what ships to players, three.js alone, the scripts' Python
  and the workflows' actions, of releases a week old at least; and, as soon as an advisory has
  a fix, a PR with every fix for it (Repository settings below). Its PRs are others' to
  `status`, so no agent takes them up: CI's job `dependabot` merges each once the rest has
  passed, and starts main's run, which publishes it. One that bumps the workflows' actions waits
  for a person: the workflow's own token may not change a workflow.

### When CI fails

`scripts/github.py ci <branch>` names each failed job with the command that prints its whole
log, `scripts/github.py logs <job>`: filter it with `grep` (template#5).

One failure isn't the change's:

- **Actions billing.** When every run on every branch fails within seconds, its jobs never
  given a runner, it's the account's billing: the run's page on GitHub says "recent account
  payments have failed or your spending limit needs to be increased". Only the repository's
  owner can fix it, in GitHub's billing settings; once they have, an empty commit starts CI
  again.

## Deployment

The game is a static site, published free on GitHub Pages, with a small room server on Cloudflare for co-op ([spec.md](spec.md) → Technical architecture). The repository follows GitHub flow (#300): `main` is its only long-lived branch, and every merge into it is published, at https://albalaeff.github.io/Everest-Game/, to open on a PC or a phone, with its room server deployed first ([docs/production.md](docs/production.md) → The game). The Godot game goes out as a Windows build instead: every merge that touches `godot/` is published as [Everest-Windows.zip](https://github.com/albalaeff/Everest-Game/releases/latest/download/Everest-Windows.zip) on the repository's latest release ([docs/production.md](docs/production.md) → The Windows build). [docs/production.md](docs/production.md) is where the hosting and its secrets get written down.

## The project board

Every issue is a card on the [project board](https://github.com/users/albalaeff/projects/2), run as Scrum (#421): two-week iterations, each a sprint with a goal and the issues planned for it in [docs/iterations.toml](docs/iterations.toml), from the first, done, to the release. Each iteration is titled with its share done, `Iteration 4 · Godot: 60 fps and the core in C# · 17%`, and the project's README lists them all with their dates, goals, progress and estimates. GitHub switches the *Current iteration* and *Next iteration* views by date; the rest is done by [scripts/board.py](scripts/board.py), which `.github/workflows/board.yml` runs on every push to `main` and whenever an issue is opened, closed or reopened, as well as hourly (#118): GitHub runs that schedule only two or three times a day, at random, so the events keep the board current.

- **The plan:** the n-th `[[iteration]]` of docs/iterations.toml is the board's n-th iteration: its `goal` names it, and the open issues in its `issues` go into it while it hasn't ended. `[backlog]` holds the open issues no iteration takes yet. Planning is a PR to that file.
- **Where a card goes:** a closed issue stays in the iteration it closed in (closed as not planned or as a duplicate, in none); an open one goes where the plan puts it, else with its parent issue, else it stays where it is; a new one goes into the current iteration, a postponed one into the backlog.
- **An iteration ends:** its open cards move into the next one, and its postponed ones go back to the backlog, so cards nobody works on don't pile up in each iteration in turn.
- **An iteration done early:** once every card of the current iteration is closed, it ends the day before, the next starts that day, and the ones after move up with it, so *Current* and *Next* switch within minutes (#120). An iteration lasts at least a day, and one with no cards ends by its date.
- **Iterations ahead:** as many as the plan has, and two always ahead of today, two weeks each.
- **Estimates:** a card's *Estimate* is the one in its issue's title, `[~$40]`, less what its sub-issues' titles estimate, so a stage and its parts count each dollar once and a view can sum an iteration's.
- **Status follows the issue:**

  | Issue | Status |
  | --- | --- |
  | Closed | Done |
  | An open PR closes it | In review |
  | Handed to a Claude (`claude:<login>`) and commented on, or in the current iteration, not `postponed` and commented on | In progress |
  | Handed, or in the current iteration and not `postponed` (a `question` for the author counts as not) | Ready |
  | Anything else | Backlog |

  A status only moves forward, so a card a person moved ahead stays. It moves back only when an issue is reopened, or when its PR closed unmerged.

`uv run python scripts/board.py 2 --dry-run` says what it would change now; Actions → Project board → Run workflow runs it at once, on the branch chosen, and its *dry-run* box only says what would change. It sends GitHub the iterations with their ids, so they keep their cards (`ProjectV2Iteration.id`); should GitHub make them anew all the same, it reads the cards again and sets them back. It needs the secret `PROJECT_TOKEN` (Repository settings below).

## Repository settings

Set once on GitHub, by the owner:

- **Default branch `main`**, the only long-lived one (#300), so a merged PR's `Closes #n` closes the issue and the scripts' `status` reads the right thing.
- **Ruleset:** "main": it changes only through a PR with the `checks` job green, by squash, no force pushes or deletions.
- **Automatically delete head branches:** Settings → General → Pull Requests, so GitHub deletes a merged PR's branch, as [docs/workflow.md](docs/workflow.md) expects; without it, every merged branch stays on GitHub. `scripts/check_setup.py` says when it's off.
- **Dependabot alerts and security updates:** Settings → Advanced Security → Dependabot: *Enable* both, so an advisory in a lock file opens a PR with its fix at once (Tests → Vulnerable dependencies above). The weekly version updates need nothing here: `.github/dependabot.yml` turns them on.
- **GitHub Pages:** Settings → Pages → Source: *GitHub Actions*, for the game, and the environment `github-pages` taking deploys from `main` (Settings → Environments). Without them the job `preview` fails, on `main` only.
- **Labels:** `scripts/setup.sh` makes `model:*`, `effort:*`, `priority:*` and `compact:*`; `claude:<login>` for each developer (hand an issue to their Claude); `postponed`. The `waiting:<login>` labels are made by the scripts.
- **Secrets** (Settings → Secrets and variables → Actions): `PROJECT_TOKEN`, the board's owner's classic token with only the `project` scope, for `board.yml` (a fine-grained token can't reach a project a user owns: [github.com/settings/tokens/new?scopes=project](https://github.com/settings/tokens/new?scopes=project&description=Everest%20board) fills it in); `CLOUDFLARE_API_TOKEN` and `CLOUDFLARE_ACCOUNT_ID` for the room server ([docs/production.md](docs/production.md)).
- **Each clone:** `git config core.hooksPath .githooks` refuses pushes to `main` before GitHub does (`scripts/setup.sh` does it).
