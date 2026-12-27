# Everest Game

## Publish and merge on GitHub

These rules apply across Everest, including Kathmandu. Follow the [project conventions](docs/conventions.md) for testing and review. The supported game is [Godot .NET](godot/README.md). The browser project is a migration reference.

1. Work from the latest GitHub `main`. Keep edits isolated and run tests on remote VMs or hosted CI only. Create new commits directly on the task branch on GitHub. Do not create local commits or leave work only on a device.
2. Publish each permitted change promptly and open or update a ready-for-review pull request into `main` when its publication gates are met. Use `Refs #n` for partial work and `Closes #n` only for a completed issue. Include only the task's files. Keep credentials, personal saves, build output and unlicensed assets out of Git.
3. Workers follow checks to completion, resolve failures and conflicts, and give the coordinator the PR, tested revision, independent review, acceptance evidence and remaining holds. Only the coordinator merges. Respect explicit holds and repository protections.
4. Verify the merged revision on GitHub and report the pull request and commit. If blocked, identify the exact blocker and the last published revision. A local checkout or an unmerged branch does not count as delivery.

### Synchronize a task worktree

After committing on GitHub, fetch the task branch and verify its exact revision. In your own isolated worktree, compare your edits against that commit, including file contents, deletions and modes. Reconcile only files that you changed in this run and verified match the published change. Fast-forward the clean worktree to the verified revision. If the branch moved, a file differs or other changes are present, preserve the worktree and identify the discrepancy in the handoff. Never reset or clean the whole tree to pass a check.

## Autonomous development across the game

- Treat player feedback as guidance for priorities. Continue between comments. Routine implementation, testing, inspection, fixes and eligible merges do not require the player to reply, approve a plan or play the game.
- At each run check the last verified result, recent activity, owners, issues, task branches and PRs. An empty PR list or an inaccessible chat cannot establish that the queue is empty. Finish the most important ready step in your scope. Choose the next unclaimed issue from the current iteration, then a ready roadmap item if needed. If the iteration is complete, use existing goals and reproducible playtest findings to identify the next useful change. Check for an existing issue before creating one.
- Implement a bounded change and run the relevant checks yourself. Inspect logs, game output and evidence for the tested revision. Correct defects, retest, obtain independent review and follow the GitHub process above. The coordinator handles shared integration and merges. After delivery, start the next ready step while time remains. Do not stop after a plan, a status update or one merged PR.
- Where work overlaps, take an independent task. If a necessary decision, inaccessible resource or explicit hold blocks one step, record what would unblock it and continue elsewhere. Never bypass a hold, publish private work or start paid resources.

## Parallel work and automatic integration

- Queue owners review every open PR and non-default branch on each queue pass, including held work. Follow pagination and match the exact tip to its PR, checks and last substantive progress. Compare patches or file contents after a squash. Recover unique unfinished work without reviving superseded changes.
- Keep one owner per step. Check the issue, branch, PR and active jobs before taking it. Record the scope, owner, revision and next checkpoint in the existing handoff. A schedule is not evidence of a run. If activity is unclear, verify independently without editing the owner's branch or starting a duplicate job.
- When several tasks are ready, delegate independent changes and checks to available agents in parallel. Give each a distinct issue or verification step, file scope and expected evidence. Reuse active jobs. While a check runs, advance other work. Serialize overlapping edits and shared integration.
- The coordinator automatically squash-merges each eligible PR on GitHub after independent review, required checks and applicable acceptance tests. Recheck the head, review and explicit holds first. Pin the expected head when merging. If it moved, evaluate the new revision. Never merge a test-only PR as a feature. Resolve missing evidence instead of waiting for the player. Verify the merge on main, close only completed issues and remove only finished branches with no unique work or dependents.

## Recover missing tests

1. Use existing free remote VMs or hosted CI for all tests, playtests, renders and benchmarks. Never fall back to a personal computer. Use the [Godot workflow](.github/workflows/godot.yml) for the C# suites, build and Windows export. An export alone cannot verify gameplay.
2. Check for an actual job, recent work or a specific reservation for the same step. A name on a dashboard, an old export or another source check does not show that a missing game test is running. If the original chat cannot resume or the checkpoint was missed, take the unclaimed check yourself. A merge hold still permits isolated verification of already published work unless testing itself is restricted.
3. Check the workflow's event, branch and path filters before diagnosing a missing job. [CI](.github/workflows/ci.yml) runs on PRs into main. Godot runs on relevant PRs and on matching pushes to `main`, `claude/**` and `feature/**`. Reuse matching evidence and obtain any missing acceptance test on an authorized runner.
   - [Kathmandu candidate review](.github/workflows/kathmandu-review.yml) runs on pushes to `feature/**`, `fix/**`, `codex/**` and `chore/**` that change `godot/src/Kathmandu/**`, `godot/src/Core/Kathmandu/**` or `godot/scenes/kathmandu.tscn`. [Windows scene](.github/workflows/windows-scene.yml) runs separately on same-repository PRs into `main` that change those paths or that workflow. Both require a public repository. Check dispatches too.
   - For older public single-commit features, use a review-only PR from current main. Replace the **entire** `.github/kathmandu/request.txt` with one to six lines of `<full SHA> feature/<branch>`. Verify each current tip changes only .cs or .cs.uid files under `godot/src/Kathmandu/`. Confirm every `REVIEW APPLIED` line in the candidate log. Leave the owner branches intact. For ineligible patches use another authorized test path.
4. Require the exact tested revisions, a bounded runtime, inspected output and a clean exit. Compare relevant game views, controls, paths and motion. Distinguish combined changes from individual results, fixed-step software rendering from real-time motion, and visual inspection from hardware performance. Follow the [definition of done](docs/conventions.md) for each feature.
5. On failure, inspect the first failing step before retrying. Retry a transient error once per unchanged revision. Correct repeatable failures before rerunning. At each handoff leave the issue, revision, owner, run link, last verified step, specific blocker if any and next action. Recheck that job on the next run and advance independent work while it runs.

## Vehicle work

For cars, driving physics, vehicle models and Kathmandu traffic, use the relevant tools and checks in [Vehicle work in Everest](docs/vehicles.md).

## Kathmandu animation

For active and new city work, use the [Kathmandu animation inventory](docs/kathmandu-animation.md). Apply the relevant performances to each changed person, animal, vehicle, prop, effect and interface response. Start with licensed clips and the shipped rigs. Match support, timing, interruption and release to the actual scene. Give each NPC three to five distinct compatible takes per core action and vary phase independently. Preserve deliberate stillness. Check the affected movement at normal speed and frame by frame as part of the existing definition of done. Report which performances are specified, implemented and verified separately.
