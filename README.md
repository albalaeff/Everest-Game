# Everest

Everest is a Windows desktop simulator-trainer for climbing Everest by the South route, made with Godot 4.8 .NET. It teaches the decisions that save lives in real mountains: turnaround time, altitude illness, oxygen arithmetic and staying clipped in. The game replaces no course, instructor or doctor.

Download [Everest-Windows.zip](https://github.com/albalaeff/Everest-Game/releases/latest/download/Everest-Windows.zip), extract it and run `Everest.exe`. Choose **Kathmandu** for the airport arrivals preview, **Swayambhu** for [the Monkey Temple](docs/swayambhu.md) or **Everest** for the climb. The [Kathmandu preview guide](godot/KATHMANDU.md) walks you through your first visit. See [godot/README.md](godot/README.md) for running, building and testing it. The standalone 2D and three.js browser clients, including mobile play and Pages publishing, are retired (#402, #337).

**[Copyright and permissions](LICENSE.md)** · © 2026–2027 Aleksandr Balaev and other Everest contributors. All rights reserved. Please share the official release link. Reposting, selling or rebranding the game requires permission unless otherwise allowed by law or a separate license. Third-party licenses still apply.

GitHub’s **Download ZIP** and source tar archives contain only the notice. Contributors working on the game need a Git checkout for the development steps below.

## Verify the Windows download

Before opening the ZIP, compare its SHA-256 with the one on the [official release](https://github.com/albalaeff/Everest-Game/releases/latest). In PowerShell, run `Get-FileHash .\Everest-Windows.zip -Algorithm SHA256` in the download folder. If it differs, do not run the game.

With [GitHub CLI](https://cli.github.com/), you can also verify the signed build provenance against this repository’s release workflow on `main`.

```powershell
gh attestation verify .\Everest-Windows.zip --repo albalaeff/Everest-Game --signer-workflow albalaeff/Everest-Game/.github/workflows/godot.yml --source-ref refs/heads/main --deny-self-hosted-runners
```

The ZIP includes the source commit in `build.txt`, a list of file hashes in `Credits/Everest-source.sha256` and the applicable notices. See [how the release is verified](docs/production.md#the-windows-build).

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

The supported game is `godot/`: Godot 4.8 .NET, with the C# simulation core in `godot/core/` and JSON knowledge and route data in `content/`. The retained TypeScript simulation, physics, agents, saves and room protocol support the Cloudflare Worker and migration parity. The planned Godot co-op client will use that shared room server (`src/room/`). See [browser retirement inventory](docs/browser-retirement.md) for the retained reference dependencies.

## Local development

Install Godot 4.8 .NET and the .NET 10 SDK. Open `godot/project.godot` in Godot; see [godot/README.md](godot/README.md) for the native build and test commands.

For shared server, reference and workflow tooling, install Node 24, Python 3.14 and uv:

```sh
uv sync --locked
npm ci
npm run room   # local shared room server
```

The room server's durable data is not deleted by this retirement.

## God mode

Use the native game and its benchmark/climb-through tools as described in [godot/README.md](godot/README.md). The old page's god-mode controls are only a [migration reference](docs/browser-reference.md).

## The game in 3D

The Windows Godot game is the supported 3D client. The old PixiJS/three.js implementation, assets and credits remain as internal reference inputs to Godot's fixture and level extraction tools. If regenerating those fixtures, the instructions are in [godot/README.md](godot/README.md); the reference page is not a supported player client or a deployment target.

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

**Migration references.** The existing local Chrome DevTools tooling is retained for Godot reference work only. Use the native Windows build for gameplay QA. The old browser frame measurements are not required release checks.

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
# Native game (from the repository root)
dotnet test godot/tests
dotnet test godot/core-tests
dotnet build godot/Everest.csproj --warnaserror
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
- **The shared TypeScript checks** run in CI beside these. ESLint, Prettier, TypeScript and Vitest cover the retained reference, room server and simulation, including replay parity. Browser Playwright E2E is retired; Playwright remains a dependency only for Godot's extraction tools.
- **The native game** is checked by the Godot workflow: C# tests, core tests, headless import, strict C# build and Windows export. See [godot/README.md](godot/README.md). A run of `main` keeps what the importer made of the textures, sounds and models, and the other runs, Windows' too, take it from there as long as none of them has changed (`.github/actions/last-import`).
- **The database test.** The agent manager's one `db` test, for a project whose agents get
  test databases of their own, is skipped without `TEST_DATABASE_URL`.

How to write code and tests here, and the definition of done, are in
[docs/conventions.md](docs/conventions.md). Every change goes through a pull request into
`main`, and CI runs the shared checks, and the Godot workflow runs native checks on relevant changes.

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

The supported distribution is [Everest-Windows.zip](https://github.com/albalaeff/Everest-Game/releases/latest/download/Everest-Windows.zip), published by the existing Godot release workflow. The shared Cloudflare room server is left deployed as-is; future deployments are explicit, compatibility-verified manual operations. Browser Pages publishing has ended; existing published data is not removed by this change. See [docs/production.md](docs/production.md).

## The project board

Every issue is a card on the [project board](https://github.com/users/albalaeff/projects/2), run as Scrum (#421): two-week iterations, each a sprint with a goal and the issues planned for it in [docs/iterations.toml](docs/iterations.toml), from the first, done, to the release. Each iteration is titled with its share done, `Iteration 4 · Godot: 60 fps and the core in C# · 17%`, and the project's README lists them all with their dates, goals, progress and estimates. GitHub switches the *Current iteration* and *Next iteration* views by date; the rest is done by [scripts/board.py](scripts/board.py), which `.github/workflows/board.yml` runs on every push to `main` and on issue changes including labels and milestones, as well as hourly (#118): GitHub runs that schedule only two or three times a day, at random, so the events keep the board current.

- **The plan:** the n-th `[[iteration]]` of docs/iterations.toml is the board's n-th iteration: its `goal` names it, and the open issues in its `issues` go into it while it hasn't ended. `[backlog]` holds the open issues no iteration takes yet. Planning is a PR to that file.
- **Milestones and iterations.** Each iteration lists GitHub milestone numbers in `milestones`. An explicit backlog entry wins. Within the milestone, open work follows its planned iteration, then its parent, then an existing assignment, then the earliest remaining matching sprint. Changing milestones overrides a conflicting sprint. With no matching sprint, unscheduled work defaults to the current iteration unless postponed. Completed work keeps its history. Duplicates and issues closed as unplanned have no sprint.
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
- **Ruleset:** "main": it changes only through a PR with the `checks` and `secrets` jobs green and review threads resolved, by squash, no force pushes or deletions. Actions from external fork contributors require approval.
- **Automatically delete head branches:** Settings → General → Pull Requests, so GitHub deletes a merged PR's branch, as [docs/workflow.md](docs/workflow.md) expects; without it, every merged branch stays on GitHub. `scripts/check_setup.py` says when it's off.
- **Dependabot alerts and security updates:** Settings → Advanced Security → Dependabot: *Enable* both, so an advisory in a lock file opens a PR with its fix at once (Tests → Vulnerable dependencies above). The weekly version updates need nothing here: `.github/dependabot.yml` turns them on.
- **Labels:** `scripts/setup.sh` makes `model:*`, `effort:*`, `priority:*` and `compact:*`; `claude:<login>` for each developer (hand an issue to their Claude); `postponed`. The `waiting:<login>` labels are made by the scripts.
- **Secrets** (Settings → Secrets and variables → Actions): `PROJECT_TOKEN`, the board's owner's classic token with only the `project` scope, for `board.yml` (a fine-grained token can't reach a project a user owns: [github.com/settings/tokens/new?scopes=project](https://github.com/settings/tokens/new?scopes=project&description=Everest%20board) fills it in); `CLOUDFLARE_API_TOKEN` and `CLOUDFLARE_ACCOUNT_ID` for the room server ([docs/production.md](docs/production.md)).
- **Each clone:** `git config core.hooksPath .githooks` refuses pushes to `main` before GitHub does (`scripts/setup.sh` does it).
