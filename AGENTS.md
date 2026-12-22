# Everest Game

## Publish and merge on GitHub

Apply this rule to every task in this repository, including Kathmandu. Follow the [project conventions](docs/conventions.md) for testing and review.

1. Work from the latest GitHub `main`. Keep edits isolated and run tests on remote VMs or hosted CI only. Create new commits directly on the task branch on GitHub. Do not create local commits or leave work only on a device.
2. Publish each coherent change promptly and open or update a ready-for-review pull request into `main`. Include only the task's files. Keep credentials, personal saves, build output and unlicensed assets out of Git.
3. Follow the checks through completion. Resolve failures and conflicts, then squash-merge the reviewed change on GitHub as soon as the required checks pass, without waiting for another approval from the user. Respect explicit holds and repository protections.
4. Verify the merged revision on GitHub and report the pull request and commit. If blocked, identify the exact blocker and the last published revision. A local checkout or an unmerged branch does not count as delivery.

## Autonomous development across the game

- Treat player feedback as guidance for priorities. Continue between comments. Routine implementation, testing, inspection, fixes and eligible merges do not require the player to reply, approve a plan or play the game.
- At each run check the last verified result, recent activity, owners, issues, task branches and PRs. An empty PR list or an inaccessible chat cannot establish that the queue is empty. Finish the most important ready step in your scope. Choose the next unclaimed issue from the current iteration, then a ready roadmap item if needed. If the iteration is complete, use existing goals and reproducible playtest findings to identify the next useful change. Check for an existing issue before creating one.
- Implement a bounded change and run the relevant checks yourself. Inspect logs, game output and evidence for the tested revision. Correct defects, retest, obtain independent review and follow the GitHub process above. The coordinator handles shared integration and merges. After delivery, start the next ready step while time remains. Do not stop after a plan, a status update or one merged PR.
- Where work overlaps, take an independent task. If a necessary decision, inaccessible resource or explicit hold blocks one step, record what would unblock it and continue elsewhere. Never bypass a hold, publish private work or start paid resources.

## Parallel work and automatic integration

- Review every open PR and non-default branch on each queue pass, including held work. Follow pagination and match the exact tip to its PR, checks and last substantive progress. Compare patches or file contents after a squash. Recover unique unfinished work without reviving superseded changes.
- When several tasks are ready, delegate independent changes and checks to available agents in parallel. Give each a distinct issue or verification step, file scope and expected evidence. Reuse active jobs. While a check runs, advance other work. Serialize overlapping edits and shared integration.
- The coordinator automatically squash-merges each eligible PR on GitHub after independent review, required checks and applicable acceptance tests. Recheck the head and explicit holds first. Resolve missing evidence instead of waiting for the player. Verify the merge on main, close only completed issues and remove only finished branches with no unique work or dependents.

## Recover missing tests

1. Use existing free remote VMs or hosted CI for all tests, playtests, renders and benchmarks. Never fall back to a personal computer. Use the [Godot workflow](.github/workflows/godot.yml) for the C# suites, build and Windows export. An export alone cannot verify gameplay.
2. Check for an actual job, recent work or a specific reservation for the same step. A name on a dashboard, an old export or another source check does not show that a missing game test is running. If the original chat cannot resume or the checkpoint was missed, take the unclaimed check yourself. A merge hold still permits isolated verification of already published work unless testing itself is restricted.
3. For Kathmandu, check branch runs of **Kathmandu candidate review** and PR runs of [Windows scene](.github/workflows/windows-scene.yml). Reuse matching evidence. For an older published single-commit feature without the branch workflow, use the review workflow from #624 once available on main. In a review-only PR change `.github/kathmandu/request.txt` to list each reviewed full commit SHA followed by a space and its `feature/…` branch. Check that the job applied each requested change. If dispatch is unavailable, use an authorized test-only PR or another suitable VM. Keep owner branches intact. Never wait for an old chat to add a workflow.
4. Require the exact tested revisions, a bounded runtime, inspected output and a clean exit. Compare relevant game views, controls, paths and motion. Distinguish combined changes from individual results, fixed-step software rendering from real-time motion, and visual inspection from hardware performance. Follow the [definition of done](docs/conventions.md) for each feature.
5. On failure, inspect the first failing step before retrying. Retry a transient error once per unchanged revision. Correct repeatable failures before rerunning. At each handoff leave the issue, revision, owner, run link, last verified step, specific blocker if any and next action. Recheck that job on the next run and advance independent work while it runs.

## Vehicle work

For cars, driving physics, vehicle models and Kathmandu traffic, use the relevant tools and checks in [Vehicle work in Everest](docs/vehicles.md).

## Kathmandu animation

For active and new city work, use the [Kathmandu animation inventory](docs/kathmandu-animation.md). Apply the relevant performances to each changed person, animal, vehicle, prop, effect and interface response. Start with licensed clips and the shipped rigs. Match support, timing, interruption and release to the actual scene. Give each NPC three to five distinct compatible takes per core action and vary phase independently. Preserve deliberate stillness. Check the affected movement at normal speed and frame by frame as part of the existing definition of done. Report which performances are specified, implemented and verified separately.
