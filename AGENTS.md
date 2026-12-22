# Everest Game

## Publish and merge on GitHub

Apply this rule to every task in this repository, including Kathmandu. Follow the [project conventions](docs/conventions.md) for testing and review.

1. Work from the latest GitHub `main`. Keep edits isolated and run tests on remote VMs or hosted CI only. Create new commits directly on the task branch on GitHub. Do not create local commits or leave work only on a device.
2. Publish each coherent change promptly and open or update a ready-for-review pull request into `main`. Include only the task's files. Keep credentials, personal saves, build output and unlicensed assets out of Git.
3. Follow the checks through completion. Resolve failures and conflicts, then squash-merge the reviewed change on GitHub as soon as the required checks pass, without waiting for another approval from the user. Respect explicit holds and repository protections.
4. Verify the merged revision on GitHub and report the pull request and commit. If blocked, identify the exact blocker and the last published revision. A local checkout or an unmerged branch does not count as delivery.

## Unattended work

- At each scheduled run, check the last verified result, active owners, open issues, task branches and pull requests in your scope. An empty PR list or an unavailable chat feed cannot establish that the queue is empty.
- Resume unfinished work when its owner is inactive and the next step is clear. Set a timeout for unattended tests. If a check stalls, inspect its last output before retrying. Avoid duplicate runs and competing edits. Record the affected revision, blocker and next action in the existing handoff, then continue with an independent ready task in scope. Respect explicit holds.
- Run automated tests, playtests, renders and benchmarks on remote VMs or hosted CI only. Never fall back to a personal computer. Use the existing [Godot workflow](.github/workflows/godot.yml) on eligible task branches or PRs for the C# suites, build and Windows export.
- For Windows gameplay or visual checks, use a Windows VM with the required graphics support. If unavailable, keep those checks pending and proceed with other work. Report the environment and results actually observed. A passing export alone cannot verify gameplay.

## Vehicle work

For cars, driving physics, vehicle models and Kathmandu traffic, use the relevant tools and checks in [Vehicle work in Everest](docs/vehicles.md).
