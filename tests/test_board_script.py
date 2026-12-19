"""scripts/board.py: the project board kept current, iteration by iteration (#118, #120, #421)."""

import json
import re
from datetime import date, timedelta
from typing import Any

import httpx
import pytest

from scripts.board import (
    Board,
    Card,
    Estimates,
    Graph,
    Iteration,
    IterationPlan,
    Placement,
    Plan,
    Progress,
    Readme,
    StatusRule,
)
from scripts.github import GitHub

pytestmark = pytest.mark.unit

START = date(2026, 10, 31)  # iteration 1, as on the real board
DAYS = 14
TODAY = date(2026, 12, 13)  # iteration 4's second day, as when #421 was planned


def iterations(count: int, titled: str = "Iteration {n} · Goal {n}") -> list[dict[str, Any]]:
    return [
        {
            "id": f"it-{n}",
            "title": titled.format(n=n),
            "startDate": str(START + timedelta(days=DAYS * (n - 1))),
            "duration": DAYS,
        }
        for n in range(1, count + 1)
    ]


def card(
    number: int,
    *,
    state: str = "OPEN",
    labels: tuple[str, ...] = (),
    comments: int = 0,
    prs: int = 0,
    status: str | None = "Backlog",
    iteration: str | None = "it-1",
    title: str | None = None,
    closed: str | None = None,
    reason: str | None = None,
    parent: int | None = None,
    milestone: int | None = None,
    estimate: float | None = None,
) -> dict[str, Any]:
    return {
        "id": f"item-{number}",
        "content": {
            "number": number,
            "milestone": {"number": milestone} if milestone else None,
            "title": title or f"Issue {number}",
            "state": state,
            "stateReason": reason or ("COMPLETED" if state == "CLOSED" else None),
            "closedAt": f"{closed}T12:00:00Z" if closed else None,
            "labels": {"nodes": [{"name": name} for name in labels]},
            "comments": {"totalCount": comments},
            "closedByPullRequestsReferences": {"totalCount": prs},
            "parent": {"number": parent} if parent else None,
        },
        "status": {"name": status} if status else None,
        "iteration": {"iterationId": iteration} if iteration else None,
        "estimate": {"number": estimate} if estimate is not None else None,
    }


def plan(
    *goals: str,
    planned: dict[int, int] | None = None,
    backlog: tuple[int, ...] = (),
    about: str = "",
) -> Plan:
    return Plan(goals, planned or {}, frozenset(backlog), about)


NO_PLAN = plan()


class FakeBoard:
    """A stand-in for GitHub's GraphQL API with one project on it: its Status, Iteration and
    Estimate fields, its README and its cards. It answers scripts/board.py's operations by
    name, splits the iterations into coming and completed as GitHub does on `today`, and
    applies the mutations, keeping each one it was sent. With `keeps_ids` off it makes the
    iterations it's sent anew, as GitHub did before `ProjectV2Iteration.id`: every card loses
    its iteration."""

    STATUSES: tuple[str, ...] = ("Backlog", "Ready", "In progress", "In review", "Done")

    def __init__(
        self,
        today: date,
        its: list[dict[str, Any]],
        cards: list[dict[str, Any]],
        page: int = 2,
        *,
        keeps_ids: bool = True,
        estimates: bool = True,
    ) -> None:
        self.today = today
        self.iterations = its
        self.cards = cards
        self.page = page
        self.keeps_ids = keeps_ids
        self.estimates = estimates
        self.readme = "The backlog of the 2D game."
        self.short = "The backlog by milestone"
        self.sent: list[tuple[str, dict[str, Any]]] = []

    def __call__(self, request: httpx.Request) -> httpx.Response:
        assert request.url.path == "/graphql"
        body = json.loads(request.content)
        found = re.match(r"\s*(?:query|mutation) (\w+)", body["query"])
        assert found, body["query"]
        answer = getattr(self, found.group(1))(body["variables"])
        return httpx.Response(200, json={"data": answer})

    def card(self, number: int) -> dict[str, Any]:
        return next(c for c in self.cards if c["content"] and c["content"]["number"] == number)

    def status(self, number: int) -> str | None:
        return (self.card(number)["status"] or {}).get("name")

    def iteration(self, number: int) -> str | None:
        return (self.card(number)["iteration"] or {}).get("iterationId")

    def iteration_titled(self, number: int) -> str | None:
        """The title of the iteration card #`number` is in."""
        named = {it["id"]: it["title"] for it in self.iterations}
        return named.get(self.iteration(number) or "")

    def estimate(self, number: int) -> float | None:
        return (self.card(number)["estimate"] or {}).get("number")

    def titles(self) -> list[str]:
        return [it["title"] for it in self.iterations]

    def mutations(self, name: str) -> list[dict[str, Any]]:
        return [variables for sent, variables in self.sent if sent == name]

    # --- the operations ------------------------------------------------------------------

    def BoardFields(self, variables: dict[str, Any]) -> dict[str, Any]:
        assert variables == {"owner": "albalaeff", "number": 2}
        fields = [
            {"id": "f-title", "name": "Title"},
            {
                "id": "f-status",
                "name": "Status",
                "options": [{"id": f"opt-{name}", "name": name} for name in self.STATUSES],
            },
            self._iteration_field(),
        ]
        if self.estimates:
            fields.append({"id": "f-estimate", "name": "Estimate"})
        project = {
            "id": "project",
            "readme": self.readme,
            "shortDescription": self.short,
            "fields": {"nodes": fields},
        }
        return {"repositoryOwner": {"projectV2": project}}

    def BoardCards(self, variables: dict[str, Any]) -> dict[str, Any]:
        first = int(variables["after"] or 0)
        nodes = self.cards[first : first + self.page]
        more = first + self.page < len(self.cards)
        items = {
            "pageInfo": {"hasNextPage": more, "endCursor": str(first + self.page)},
            "nodes": nodes,
        }
        return {"repositoryOwner": {"projectV2": {"items": items}}}

    def SetIterations(self, variables: dict[str, Any]) -> dict[str, Any]:
        self.sent.append(("SetIterations", variables))
        assert variables["field"] == "f-iteration"
        made = []
        for n, iteration in enumerate(variables["config"]["iterations"], start=1):
            kept = iteration.get("id", f"it-new-{n}") if self.keeps_ids else f"it-made-{n}"
            made.append({**iteration, "id": kept})
        self.iterations = made
        if not self.keeps_ids:
            for item in self.cards:
                item["iteration"] = None
        return {"updateProjectV2Field": {"projectV2Field": self._iteration_field()}}

    def SetValue(self, variables: dict[str, Any]) -> dict[str, Any]:
        self.sent.append(("SetValue", variables))
        assert variables["project"] == "project"
        item = next(c for c in self.cards if c["id"] == variables["item"])
        value = variables["value"]
        if variables["field"] == "f-status":
            name = value["singleSelectOptionId"].removeprefix("opt-")
            item["status"] = {"name": name}
        elif variables["field"] == "f-estimate":
            item["estimate"] = {"number": value["number"]}
        else:
            assert variables["field"] == "f-iteration"
            assert value["iterationId"] in {it["id"] for it in self.iterations}
            item["iteration"] = {"iterationId": value["iterationId"]}
        return {"updateProjectV2ItemFieldValue": {"clientMutationId": None}}

    def ClearValue(self, variables: dict[str, Any]) -> dict[str, Any]:
        self.sent.append(("ClearValue", variables))
        assert variables["project"] == "project" and variables["field"] == "f-iteration"
        item = next(c for c in self.cards if c["id"] == variables["item"])
        item["iteration"] = None
        return {"clearProjectV2ItemFieldValue": {"clientMutationId": None}}

    def Describe(self, variables: dict[str, Any]) -> dict[str, Any]:
        self.sent.append(("Describe", variables))
        assert variables["project"] == "project"
        self.readme = variables["readme"] + "\n"  # GitHub's own ending, which counts for nothing
        self.short = variables["short"]
        return {"updateProjectV2": {"clientMutationId": None}}

    def _iteration_field(self) -> dict[str, Any]:
        def ended(it: dict[str, Any]) -> bool:
            end = date.fromisoformat(it["startDate"]) + timedelta(days=it["duration"])
            return end <= self.today

        return {
            "id": "f-iteration",
            "name": "Iteration",
            "configuration": {
                "duration": DAYS,
                "iterations": [it for it in self.iterations if not ended(it)],
                "completedIterations": [it for it in self.iterations if ended(it)],
            },
        }


def board_on(fake: FakeBoard, goals: Plan = NO_PLAN) -> Board:
    github = GitHub("albalaeff/Everest-Game", "a-token", httpx.MockTransport(fake))
    return Board(Graph(github), "albalaeff", 2, goals, "albalaeff/Everest-Game")


# --- the iterations -------------------------------------------------------------------------


def plan_of(its: list[dict[str, Any]]) -> IterationPlan:
    return IterationPlan("f-iteration", tuple(Iteration.from_graph(it) for it in its), DAYS)


def test_an_iteration_holds_its_days_and_has_ended_the_day_after() -> None:
    first = Iteration.from_graph(iterations(1)[0])

    assert first.holds(date(2026, 10, 31))
    assert first.holds(date(2026, 11, 13))
    assert not first.holds(date(2026, 11, 14))
    assert first.ended(date(2026, 11, 14))
    assert not first.ended(date(2026, 11, 13))


def test_the_current_iteration_is_the_one_holding_today() -> None:
    plan = plan_of(iterations(3))

    assert plan.current(date(2026, 11, 14)) == Iteration.from_graph(iterations(3)[1])
    assert plan.current(date(2027, 1, 1)) is None  # past the last one


def test_a_day_is_in_the_iteration_holding_it_or_the_last_begun_before_it() -> None:
    plan = plan_of(iterations(3))

    assert plan.at(date(2026, 11, 20)) == plan.iterations[1]
    assert plan.at(date(2027, 1, 1)) == plan.iterations[2]  # past the last one
    assert plan.at(date(2026, 10, 1)) is None  # before the first


def test_two_iterations_ahead_are_left_as_they_are() -> None:
    plan = plan_of(iterations(8))

    assert plan.kept_ahead(date(2027, 1, 9)) == plan  # iteration 6: 7 and 8 lie ahead


def test_with_one_iteration_ahead_another_comes_after_the_last() -> None:
    plan = plan_of(iterations(8, titled="Iteration {n} · Goal"))

    kept = plan.kept_ahead(date(2027, 1, 23))  # iteration 7: only 8 lies ahead

    assert kept.iterations[:8] == plan.iterations
    assert kept.iterations[8:] == (Iteration(None, "Iteration 9", date(2027, 2, 20), DAYS),)


def test_past_the_last_iteration_the_gap_is_filled_up_to_two_ahead() -> None:
    # The workflow was off for a while: the iterations run on, one after another, to today.
    plan = plan_of(iterations(2, titled="Iteration {n}"))

    kept = plan.kept_ahead(date(2026, 12, 15))  # iteration 4's days

    assert [it.title for it in kept.iterations] == [f"Iteration {n}" for n in range(1, 7)]
    current = kept.current(date(2026, 12, 15))
    assert current is not None and current.title == "Iteration 4"
    assert [it.title for it in kept.ahead(date(2026, 12, 15))] == ["Iteration 5", "Iteration 6"]


def test_the_board_gets_as_many_iterations_as_the_plan_has() -> None:
    plan = plan_of(iterations(8))

    kept = plan.kept_to(15, TODAY)

    assert len(kept.iterations) == 15
    assert kept.iterations[14] == Iteration(None, "Iteration 15", date(2027, 5, 15), DAYS)


def test_an_iteration_done_early_ends_yesterday_and_the_rest_move_up_with_it() -> None:
    plan = plan_of(iterations(4))

    early = plan.closed_early(date(2026, 11, 10))  # iteration 1, ten days in

    assert [(it.id, it.start, it.days) for it in early.iterations] == [
        ("it-1", date(2026, 10, 31), 10),  # its last day: 9 November
        ("it-2", date(2026, 11, 10), DAYS),
        ("it-3", date(2026, 11, 24), DAYS),
        ("it-4", date(2026, 12, 8), DAYS),
    ]
    current = early.current(date(2026, 11, 10))
    assert current is not None and current.id == "it-2"


def test_an_iteration_done_on_its_first_day_ends_the_next() -> None:
    plan = plan_of(iterations(4))

    assert plan.closed_early(date(2026, 11, 14)) == plan  # iteration 2's first day


def test_the_iterations_go_back_whole_with_their_ids() -> None:
    # GitHub replaces the iterations it's sent: an ended one left out would take its cards'
    # history with it, and one sent without its id would be made anew.
    plan = plan_of(iterations(1)).kept_ahead(date(2026, 11, 1))

    assert plan.sent() == {
        "startDate": "2026-10-31",
        "duration": DAYS,
        "iterations": [
            {
                "id": "it-1",
                "title": "Iteration 1 · Goal 1",
                "startDate": "2026-10-31",
                "duration": 14,
            },
            {"title": "Iteration 2", "startDate": "2026-11-14", "duration": 14},
            {"title": "Iteration 3", "startDate": "2026-11-28", "duration": 14},
        ],
    }


@pytest.mark.parametrize(
    ("title", "goal"),
    [
        ("Iteration 4 · The summit push · 25%", "The summit push"),
        ("Iteration 4 · Training and real accidents", "Training and real accidents"),
        ("Iteration 9", None),
        ("Iteration 9 · 17%", None),
        ("Iteration 2 · 50% more ice", "50% more ice"),
        ("Iteration 3 · Godot · stage 2 · 40%", "Godot · stage 2"),
        ("Hackathon", "Hackathon"),  # a person's own title is all goal
    ],
)
def test_an_iteration_s_goal_is_read_from_its_title(title: str, goal: str | None) -> None:
    assert Iteration(None, title, START, DAYS).goal() == goal


@pytest.mark.parametrize(
    ("start", "days", "dates"),
    [
        (date(2026, 12, 12), 14, "12 – 25 Dec 2026"),
        (date(2026, 10, 31), 14, "31 Oct – 13 Nov 2026"),
        (date(2026, 12, 26), 14, "26 Dec 2026 – 8 Jan 2027"),
    ],
)
def test_an_iteration_s_dates_run_from_its_first_day_to_its_last(
    start: date, days: int, dates: str
) -> None:
    assert Iteration(None, "Iteration 1", start, days).dates() == dates


# --- the plan -------------------------------------------------------------------------------


def test_the_plan_names_each_iteration_s_goal_its_issues_and_the_backlog() -> None:
    read = Plan.of(
        {
            "about": "  The game.  ",
            "iteration": [
                {"goal": "The core"},
                {"goal": "Godot", "issues": [398, 399]},
                {"issues": [400]},
            ],
            "backlog": {"issues": [61]},
        }
    )

    assert read.goals == ("The core", "Godot", "")
    assert read.goal(2) == "Godot"
    assert read.goal(3) is None and read.goal(4) is None
    assert read.iteration_of(399) == 2 and read.iteration_of(400) == 3
    assert read.iteration_of(1) is None
    assert read.holds_back(61) and not read.holds_back(398)
    assert read.about == "The game."


def test_an_issue_planned_twice_stops_the_run() -> None:
    with pytest.raises(SystemExit, match="#398 is planned for iterations 1 and 2"):
        Plan.of({"iteration": [{"issues": [398]}, {"issues": [398]}]})


def test_an_issue_both_planned_and_in_the_backlog_stops_the_run() -> None:
    with pytest.raises(SystemExit, match="#61"):
        Plan.of({"iteration": [{"issues": [61]}], "backlog": {"issues": [61]}})


def test_the_repository_s_plan_reads() -> None:
    read = Plan.read()

    assert len(read.goals) >= 4 and all(read.goals)
    assert read.iteration_of(398) == 4  # the speed-up, under way when the plan was made
    assert read.about


# --- where each card goes -------------------------------------------------------------------


def placed(cards: list[dict[str, Any]], goals: Plan = NO_PLAN, count: int = 10) -> list[int | None]:
    """The iteration, by number, each card goes to on TODAY, with `count` iterations."""
    its = plan_of(iterations(count))
    found = [Card.from_graph(node) for node in cards]
    real = [c for c in found if c is not None]
    placement = Placement(goals, its, TODAY, real)
    return [its.number(at) if (at := placement.of(c)) else None for c in real]


def test_a_closed_issue_in_no_iteration_goes_to_the_one_it_closed_in() -> None:
    cards = [
        card(212, state="CLOSED", closed="2026-11-15", iteration=None),
        card(311, state="CLOSED", closed="2026-11-28", iteration=None),
        card(393, state="CLOSED", closed="2026-12-13", iteration=None),
    ]

    assert placed(cards) == [2, 3, 4]


def test_a_closed_issue_stays_in_the_iteration_it_was_done_in() -> None:
    cards = [
        card(9, state="CLOSED", closed="2026-11-02", iteration="it-1"),
        # The last of iteration 1 closed on 14 November, and so ended it early on 13 November.
        card(31, state="CLOSED", closed="2026-11-14", iteration="it-1"),
    ]

    assert placed(cards) == [1, 1]


def test_a_closed_issue_leaves_an_iteration_it_wasn_t_done_in() -> None:
    cards = [
        card(86, state="CLOSED", closed="2026-11-06", iteration="it-6"),  # planned for later
        card(32, state="CLOSED", closed="2026-11-20", iteration="it-1"),  # done after it ended
    ]

    assert placed(cards) == [1, 2]


def test_an_issue_closed_as_not_planned_or_as_a_duplicate_was_no_iteration_s_work() -> None:
    cards = [
        card(317, state="CLOSED", closed="2026-12-13", reason="DUPLICATE", iteration="it-4"),
        card(318, state="CLOSED", closed="2026-11-29", reason="NOT_PLANNED", iteration=None),
    ]

    assert placed(cards) == [None, None]


def test_an_open_issue_goes_where_the_plan_puts_it() -> None:
    goals = plan(planned={35: 9, 398: 4, 61: 5}, backlog=(224,))
    cards = [
        card(35, labels=("postponed",), iteration="it-4"),  # rolled over, planned for later
        card(398, iteration=None),
        card(224, iteration="it-4"),
    ]

    assert placed(cards, goals) == [9, 4, None]


def test_an_open_issue_planned_for_an_iteration_that_ended_goes_on_or_back_to_the_backlog() -> None:
    goals = plan(planned={26: 3, 31: 3})
    cards = [
        card(26, comments=2, iteration="it-3"),  # work going on: into the current iteration
        card(31, labels=("postponed",), iteration="it-3"),  # nobody's: back to the backlog
    ]

    assert placed(cards, goals) == [4, None]


def test_an_issue_the_plan_names_nowhere_goes_with_its_parent() -> None:
    goals = plan(planned={399: 4, 400: 5})
    cards = [
        card(399, iteration=None),
        card(400, iteration=None),
        card(408, parent=399, iteration=None),
        card(450, parent=400, iteration="it-4"),
    ]

    assert placed(cards, goals) == [4, 5, 4, 5]


def test_a_new_issue_goes_into_the_current_iteration_and_a_postponed_one_into_the_backlog() -> None:
    cards = [
        card(500, iteration=None),
        card(501, labels=("postponed",), iteration=None),
        card(502, labels=("postponed", "question"), iteration=None),  # for the author, now
    ]

    assert placed(cards) == [4, None, 4]


def test_an_open_issue_a_person_put_in_an_iteration_ahead_stays_there() -> None:
    assert placed([card(52, iteration="it-7")]) == [7]


def test_an_open_issue_in_an_iteration_that_ended_moves_into_the_current_one() -> None:
    cards = [card(26, comments=2, iteration="it-2"), card(31, labels=("postponed",))]

    assert placed(cards) == [4, None]


def test_parents_that_lead_back_to_each_other_end_in_the_current_iteration() -> None:
    cards = [card(1, parent=2, iteration=None), card(2, parent=1, iteration=None)]

    assert placed(cards) == [4, 4]


# --- the share done, the titles and the README ----------------------------------------------


def progress(number: int, done: int, total: int, goal: str | None = "The core") -> Progress:
    it = Iteration.from_graph(iterations(number)[-1])
    return Progress(number, it, goal, done, total, 0.0)


@pytest.mark.parametrize(
    ("row", "title"),
    [
        (
            progress(4, 1, 5, "Godot: 60 fps and the core in C#"),
            "Iteration 4 · Godot: 60 fps and the core in C# · 20%",
        ),
        (progress(4, 2, 3), "Iteration 4 · The core · 66%"),  # rounded down: 100 only when done
        (progress(4, 3, 3), "Iteration 4 · The core · 100%"),
        (progress(9, 0, 0, "The summit push"), "Iteration 9 · The summit push"),  # no issues
        (progress(16, 0, 2, None), "Iteration 16 · 0%"),
        (progress(17, 0, 0, None), "Iteration 17"),
    ],
)
def test_an_iteration_is_titled_with_its_goal_and_the_share_of_its_issues_done(
    row: Progress, title: str
) -> None:
    assert row.title() == title


def readme() -> Readme:
    rows = (
        Progress(1, Iteration.from_graph(iterations(1)[0]), "The core", 67, 67, 1234.0),
        Progress(4, Iteration.from_graph(iterations(4)[3]), "Godot", 3, 18, 1240.0),
        Progress(9, Iteration.from_graph(iterations(9)[8]), "The summit push", 0, 0, 0.0),
    )
    return Readme("**Everest.**", rows, 4, "albalaeff/Everest-Game")


def test_the_readme_lists_every_iteration_with_its_dates_goal_and_progress() -> None:
    lines = readme().text().splitlines()

    assert lines[0] == "**Everest.**"
    assert lines[2] == "**Now: Iteration 4, Godot**, 12 – 25 Dec 2026: 3 of 18 done (16%)."
    assert "| Iteration | Dates | Goal | Done | Progress | Estimate |" in lines
    assert "| 1 | 31 Oct – 13 Nov 2026 | The core | 67 of 67 | ██████████ 100% | $1,234 |" in lines
    assert (
        "| **4** | **12 – 25 Dec 2026** | **Godot**, under way | **3 of 18** "
        "| **█░░░░░░░░░ 16%** | **$1,240** |"
    ) in lines
    assert "| 9 | 20 Feb – 5 Mar 2027 | The summit push | – | – | – |" in lines
    assert "docs/iterations.toml](https://github.com/albalaeff/Everest-Game/blob/main/" in lines[-1]


def test_the_short_description_says_where_the_work_is() -> None:
    assert readme().short() == "Iteration 4 of 3: Godot · 16% done · until 25 Dec"


# --- the statuses ---------------------------------------------------------------------------


def a_card(**fields: Any) -> Card:
    found = Card.from_graph(card(7, **fields))
    assert found is not None
    return found


@pytest.mark.parametrize(
    ("fields", "status"),
    [
        ({"state": "CLOSED"}, "Done"),
        ({"prs": 1, "labels": ("claude:bateks",), "comments": 3}, "In review"),
        ({"labels": ("claude:bateks",), "comments": 2}, "In progress"),
        ({"labels": ("claude:albalaeff",)}, "Ready"),
        ({"iteration": "it-2"}, "Ready"),  # in the current iteration
        ({"iteration": "it-2", "comments": 1}, "In progress"),  # and a project thread on it
        ({"iteration": "it-3"}, "Backlog"),
        ({"iteration": "it-3", "comments": 4}, "Backlog"),  # talked about, handed to nobody
        ({"iteration": "it-2", "labels": ("postponed",)}, "Backlog"),  # nobody may start it
        ({"iteration": "it-2", "labels": ("postponed", "question")}, "Ready"),  # for the author
    ],
)
def test_a_status_follows_the_issue(fields: dict[str, Any], status: str) -> None:
    rule = StatusRule("it-2")
    found = a_card(status=None, **fields)

    assert rule.wanted(found, found.iteration) == status
    assert rule.next(found, found.iteration) == status


def test_a_status_a_person_moved_ahead_stays() -> None:
    rule = StatusRule("it-2")

    assert rule.next(a_card(status="In progress", iteration="it-3"), "it-3") is None
    assert rule.next(a_card(status="Ready", iteration="it-3"), "it-3") is None


def test_a_status_already_right_is_left_alone() -> None:
    assert StatusRule("it-2").next(a_card(status="Ready", iteration="it-2"), "it-2") is None


def test_a_reopened_issue_leaves_done() -> None:
    reopened = a_card(status="Done", labels=("claude:bateks",), comments=5)

    assert StatusRule("it-2").next(reopened, "it-2") == "In progress"


def test_a_pr_closed_unmerged_takes_the_card_out_of_review() -> None:
    left = a_card(status="In review", labels=("claude:bateks",), comments=5, prs=0)

    assert StatusRule("it-2").next(left, "it-2") == "In progress"


def test_an_item_that_isnt_an_issue_is_no_card() -> None:
    assert (
        Card.from_graph({"id": "item-x", "content": {}, "status": None, "iteration": None}) is None
    )
    assert (
        Card.from_graph({"id": "item-y", "content": None, "status": None, "iteration": None})
        is None
    )


@pytest.mark.parametrize(
    ("title", "estimate"),
    [
        ("[~$40] Cliffs", 40.0),
        ("[$26] [~$30] Rendering: the slope in layers", 30.0),  # cost so far, then the estimate
        ("[~$2,000] Move the game to Godot 4.8", 2000.0),
        ("[~$0.5] A line", 0.5),
        ("Up the slope", None),
    ],
)
def test_a_card_s_estimate_is_the_one_in_its_title(title: str, estimate: float | None) -> None:
    assert a_card(title=title).estimated() == estimate


def test_a_stage_and_its_parts_count_each_dollar_once() -> None:
    cards = [
        Card.from_graph(raw)
        for raw in (
            card(397, title="[~$2000] Move the game to Godot"),
            card(399, parent=397, title="[~$400] Stage 1: the core"),
            card(400, parent=397, title="[~$800] Stage 2: the Icefall"),
            card(408, parent=399, title="[~$50] Stage 1: ground"),
            card(405, parent=400, state="CLOSED", title="[~$30] The Windows build"),  # done
            card(317, parent=400, state="CLOSED", reason="DUPLICATE", title="[~$90] Snow"),
            card(315, parent=400, title="Hazards seen"),  # no estimate of its own
            card(413, parent=399, title="[~$500] More than the stage was"),
        )
    ]
    estimates = Estimates.of(card for card in cards if card is not None)

    assert estimates.own == {
        397: 800.0,  # 2,000, less its stages' 400 and 800
        399: 0.0,  # its parts were estimated at more than it: none left of its own
        400: 770.0,  # less the done Windows build's 30; the duplicate was nobody's work
        408: 50.0,
        405: 30.0,
        317: 90.0,
        413: 500.0,
    }


# --- the board, as the workflow runs it -----------------------------------------------------


def iteration_1_ended() -> FakeBoard:
    """14 November 2026: iteration 1 has ended, and iteration 2 is under way."""
    return FakeBoard(
        date(2026, 11, 14),
        iterations(8),
        [
            card(10, state="CLOSED", closed="2026-11-13", status="In review"),  # the last day
            card(26, labels=("claude:bateks",), comments=2, status="In progress"),  # not done
            card(31, labels=("postponed",), status="Backlog"),  # the playtest, nobody's yet
            card(34, iteration="it-2", labels=("postponed", "question"), status="Backlog"),
            card(35, iteration="it-2", status="Backlog"),  # the summit push
            card(52, iteration="it-3", status="Backlog"),  # the trek
            {"id": "item-draft", "content": {}, "status": None, "iteration": None},
        ],
    )


def test_when_an_iteration_ends_its_open_cards_move_into_the_next_and_postponed_ones_out() -> None:
    fake = iteration_1_ended()

    said = board_on(fake).keep(date(2026, 11, 14))

    assert fake.iteration(10) == "it-1" and fake.status(10) == "Done"  # where it was done
    assert fake.iteration(26) == "it-2" and fake.status(26) == "In progress"
    assert fake.iteration(31) is None and fake.status(31) == "Backlog"  # nobody's: no pile-up
    assert fake.status(34) == "Ready"  # the author's question, to answer now
    assert fake.iteration(35) == "it-2" and fake.status(35) == "Ready"
    assert fake.iteration(52) == "it-3" and fake.status(52) == "Backlog"
    assert fake.titles()[:4] == [
        "Iteration 1 · Goal 1 · 100%",
        "Iteration 2 · Goal 2 · 0%",
        "Iteration 3 · Goal 3 · 0%",
        "Iteration 4 · Goal 4",  # nothing in it yet
    ]
    assert said == [
        "Iteration 1 · Goal 1 · 100% (was Iteration 1 · Goal 1)",
        "Iteration 2 · Goal 2 · 0% (was Iteration 2 · Goal 2)",
        "Iteration 3 · Goal 3 · 0% (was Iteration 3 · Goal 3)",
        "#10: In review → Done",
        "#26: Iteration 1 → Iteration 2",
        "#31: Iteration 1 → backlog",
        "#34: Backlog → Ready",
        "#35: Backlog → Ready",
        "The README, rewritten",
    ]
    assert {it["id"] for it in fake.iterations} == {f"it-{n}" for n in range(1, 9)}  # kept


def test_a_second_run_changes_nothing() -> None:
    fake = iteration_1_ended()
    board_on(fake).keep(date(2026, 11, 14))
    fake.sent.clear()

    assert board_on(fake).keep(date(2026, 11, 14)) == []
    assert fake.sent == []


def test_a_dry_run_says_the_same_and_changes_nothing() -> None:
    fake = iteration_1_ended()

    said = board_on(fake).keep(date(2026, 11, 14), dry_run=True)

    assert said[3] == "#10: In review → Done"
    assert said[-1].startswith("The README, rewritten:\n")
    assert len(said) == 9
    assert fake.sent == []


def test_near_the_last_iteration_the_board_gets_more_and_the_open_cards_move_into_them() -> None:
    fake = FakeBoard(
        date(2027, 2, 20),  # iteration 8 has ended: none lies ahead
        iterations(8),
        [card(96, iteration="it-8", status="Ready")],
    )

    said = board_on(fake).keep(date(2027, 2, 20))

    assert fake.titles()[8:] == ["Iteration 9 · 0%", "Iteration 10", "Iteration 11"]
    assert {it["id"] for it in fake.iterations[:8]} == {f"it-{n}" for n in range(1, 9)}
    assert fake.iteration(96) == "it-new-9"
    assert said == [
        "Iterations added: Iteration 9, Iteration 10, Iteration 11",
        "Iteration 9 · 0% (was Iteration 9)",
        "#96: Iteration 8 → Iteration 9",
        "The README, rewritten",
    ]


def iteration_1_done_early(*, one_open: bool = False) -> FakeBoard:
    """10 November 2026, four days before iteration 1's end: every card of it is closed, or
    all but one."""
    return FakeBoard(
        date(2026, 11, 10),
        iterations(8),
        [
            card(9, state="CLOSED", closed="2026-11-05", status="Done"),
            card(
                26,
                state="OPEN" if one_open else "CLOSED",
                closed=None if one_open else "2026-11-10",
                labels=("claude:bateks",),
                comments=2,
                status="In progress" if one_open else "Done",
            ),
            card(35, iteration="it-2", status="Backlog"),  # the summit push
            card(36, iteration="it-2", labels=("postponed",), status="Backlog"),
        ],
    )


def test_when_every_card_of_the_iteration_is_closed_the_next_one_starts_that_day() -> None:
    fake = iteration_1_done_early()

    said = board_on(fake).keep(date(2026, 11, 10))

    dates = {it["id"]: (it["startDate"], it["duration"]) for it in fake.iterations}
    assert dates["it-1"] == ("2026-10-31", 10)  # its last day: 9 November
    assert dates["it-2"] == ("2026-11-10", DAYS)
    assert dates["it-8"] == ("2027-02-02", DAYS)  # the rest moved up four days
    assert fake.iteration(26) == "it-1"  # closed today, the card that ended it stays in it
    assert fake.status(35) == "Ready" and fake.status(36) == "Backlog"
    assert said == [
        "Iteration 1 done early: Iteration 2 starts 2026-11-10",
        "Iteration 1 · Goal 1 · 100% (was Iteration 1 · Goal 1)",
        "Iteration 2 · Goal 2 · 0% (was Iteration 2 · Goal 2)",
        "#35: Backlog → Ready",
        "The README, rewritten",
    ]


def test_one_open_card_keeps_the_iteration_to_its_dates() -> None:
    fake = iteration_1_done_early(one_open=True)

    said = board_on(fake).keep(date(2026, 11, 10))

    assert [it["startDate"] for it in fake.iterations] == [it["startDate"] for it in iterations(8)]
    assert fake.titles()[0] == "Iteration 1 · Goal 1 · 50%"
    assert not [line for line in said if "done early" in line]


def test_an_iteration_with_no_cards_ends_by_its_date() -> None:
    # The iterations added ahead are empty: they don't run through one after another.
    fake = FakeBoard(date(2026, 11, 10), iterations(8), [card(35, iteration="it-2")])

    said = board_on(fake).keep(date(2026, 11, 10))

    assert [it["startDate"] for it in fake.iterations] == [it["startDate"] for it in iterations(8)]
    assert not [line for line in said if "done early" in line]


def test_postponed_cards_moved_out_let_an_iteration_whose_work_is_done_end_early() -> None:
    # The bug #421 fixed: cards nobody works on rolled from one iteration into the next, so
    # none was ever all closed. Postponed ones now go back to the backlog when theirs ends.
    fake = FakeBoard(
        date(2026, 11, 20),
        iterations(8),
        [
            card(31, labels=("postponed",), status="Backlog"),  # left in iteration 1
            card(212, state="CLOSED", closed="2026-11-15", iteration="it-2", status="Done"),
        ],
    )

    said = board_on(fake).keep(date(2026, 11, 20))

    assert said[0] == "Iteration 2 done early: Iteration 3 starts 2026-11-20"
    assert fake.iteration(31) is None


def test_a_dry_run_says_the_iteration_would_end_early_and_changes_nothing() -> None:
    fake = iteration_1_done_early()

    said = board_on(fake).keep(date(2026, 11, 10), dry_run=True)

    assert said[0] == "Iteration 1 done early: Iteration 2 starts 2026-11-10"
    assert fake.sent == []


# --- the board replanned for today's game (#421) --------------------------------------------


GODOT = plan(
    "Knowledge base, the core and the 2D Icefall",
    "Pemba, rescue, tents, devices and weather",
    "The Icefall in 3D, in first person",
    "Godot: 60 fps and the core in C#",
    "Godot: the Icefall climb to Camp 1",
    "Godot: menus, devices, coach and rescue",
    "Godot: co-op, the Windows build, three.js retired",
    "The route above Camp 1 to the South Col",
    "The summit push",
    "The expedition: trek, Base Camp, season, crowds",
    planned={398: 4, 399: 4, 400: 5, 35: 9},
    backlog=(61,),
    about="**Everest: Simulator-Trainer.**",
)


def replanned(*, keeps_ids: bool = True) -> FakeBoard:
    """13 December 2026, as the board was: the 2D plan's eight iterations, the 3D and Godot
    issues in none, the 2D plan's postponed cards piled into iteration 4."""
    return FakeBoard(
        TODAY,
        iterations(8),
        [
            card(26, state="CLOSED", closed="2026-11-05", iteration="it-1", status="Done"),
            card(86, state="CLOSED", closed="2026-11-06", iteration="it-6", status="Done"),
            card(212, state="CLOSED", closed="2026-11-15", iteration=None, status="Done"),
            card(311, state="CLOSED", closed="2026-11-28", iteration=None, status="Done"),
            card(
                393,
                state="CLOSED",
                closed="2026-12-13",
                iteration=None,
                status="Done",
                title="[~$100] Stage 0 of moving to Godot",
            ),
            card(35, labels=("postponed",), iteration="it-4"),  # rolled over, for later
            card(61, labels=("postponed",), iteration="it-5"),  # phones: none for now
            card(398, comments=1, iteration=None, title="[~$100] Godot: 60 fps on the laptop"),
            card(399, comments=1, iteration=None, title="[~$400] Godot stage 1: the core"),
            card(400, comments=1, iteration=None, title="[~$800] Godot stage 2: the Icefall"),
            card(408, comments=1, parent=399, iteration=None, title="[~$50] Stage 1: ground"),
            card(500, iteration=None),  # opened today, planned nowhere
        ],
        page=5,
        keeps_ids=keeps_ids,
    )


def test_the_board_follows_the_plan_for_today_s_game() -> None:
    fake = replanned()

    said = board_on(fake, GODOT).keep(TODAY)

    assert fake.titles() == [
        "Iteration 1 · Knowledge base, the core and the 2D Icefall · 100%",
        "Iteration 2 · Pemba, rescue, tents, devices and weather · 100%",
        "Iteration 3 · The Icefall in 3D, in first person · 100%",
        "Iteration 4 · Godot: 60 fps and the core in C# · 20%",
        "Iteration 5 · Godot: the Icefall climb to Camp 1 · 0%",
        "Iteration 6 · Godot: menus, devices, coach and rescue",
        "Iteration 7 · Godot: co-op, the Windows build, three.js retired",
        "Iteration 8 · The route above Camp 1 to the South Col",
        "Iteration 9 · The summit push · 0%",
        "Iteration 10 · The expedition: trek, Base Camp, season, crowds",
    ]
    assert [fake.iteration(n) for n in (26, 86, 212, 311, 393)] == [
        *("it-1", "it-1", "it-2", "it-3", "it-4"),
    ]
    assert fake.iteration(35) == "it-new-9" and fake.iteration(61) is None  # 9 is new
    assert [fake.iteration(n) for n in (398, 399, 408, 500)] == ["it-4"] * 4
    assert fake.iteration(400) == "it-5"
    assert fake.status(398) == "In progress" and fake.status(500) == "Ready"
    assert fake.status(400) == "Backlog"  # its iteration hasn't begun
    assert fake.estimate(398) == 100 and fake.estimate(408) == 50 and fake.estimate(500) is None
    assert fake.estimate(399) == 350  # its part #408 is counted on its own card
    assert fake.readme.startswith("**Everest: Simulator-Trainer.**\n\n**Now: Iteration 4, Godot")
    assert (
        fake.short
        == "Iteration 4 of 10: Godot: 60 fps and the core in C# · 20% done · until 25 Dec"
    )
    assert "Iterations added: Iteration 9, Iteration 10" in said
    assert "#35: Iteration 4 → Iteration 9" in said and "#61: Iteration 5 → backlog" in said
    assert "#86: Iteration 6 → Iteration 1" in said and "#212: into Iteration 2" in said
    assert "#408: estimate $50" in said


def test_the_board_replanned_stays_so_on_the_next_run() -> None:
    fake = replanned()
    board_on(fake, GODOT).keep(TODAY)
    fake.sent.clear()

    assert board_on(fake, GODOT).keep(TODAY) == []
    assert fake.sent == []


def test_iterations_github_made_anew_get_their_cards_back() -> None:
    fake = replanned(keeps_ids=False)

    said = board_on(fake, GODOT).keep(TODAY)

    assert "GitHub made the iterations anew: their cards are set again" in said
    assert fake.iteration_titled(26) == fake.titles()[0]
    assert fake.iteration_titled(35) == "Iteration 9 · The summit push · 0%"
    assert fake.iteration_titled(408) == "Iteration 4 · Godot: 60 fps and the core in C# · 20%"
    assert fake.iteration(61) is None


def test_a_board_without_an_estimate_field_gets_no_estimates() -> None:
    fake = replanned()
    fake.estimates = False

    said = board_on(fake, GODOT).keep(TODAY)

    assert not fake.mutations("SetValue") or all(
        sent["field"] != "f-estimate" for sent in fake.mutations("SetValue")
    )
    assert not [line for line in said if "estimate" in line]


def test_a_mutation_waits_its_turn_and_a_question_doesn_t() -> None:
    paused: list[str] = []
    fake = iteration_1_ended()
    github = GitHub("albalaeff/Everest-Game", "a-token", httpx.MockTransport(fake))
    graph = Graph(github, pause=lambda: paused.append("pause"))

    Board(graph, "albalaeff", 2, NO_PLAN, "albalaeff/Everest-Game").keep(date(2026, 11, 14))

    assert len(paused) == len(fake.sent) > 0


def test_a_status_missing_from_the_board_is_named() -> None:
    fake = iteration_1_ended()
    fake.STATUSES = ("Todo", "In progress", "Done")  # a board set up otherwise

    with pytest.raises(SystemExit, match="Backlog, Ready, In review"):
        board_on(fake).keep(date(2026, 11, 14))


def test_an_error_from_github_stops_it_with_github_s_words() -> None:
    def server(request: httpx.Request) -> httpx.Response:
        return httpx.Response(200, json={"errors": [{"message": "Something went wrong"}]})

    github = GitHub("albalaeff/Everest-Game", "a-token", httpx.MockTransport(server))

    with pytest.raises(SystemExit, match="Something went wrong"):
        Board(Graph(github), "albalaeff", 2, NO_PLAN, "x/y").keep(date(2026, 11, 14))


@pytest.mark.parametrize(
    "name", ["FIELDS", "CARDS", "SET_ITERATIONS", "SET_VALUE", "CLEAR_VALUE", "DESCRIBE"]
)
def test_each_question_to_github_closes_what_it_opens(name: str) -> None:
    # The fake board reads none of them: a brace short only shows on GitHub (#421's first run).
    query = getattr(Board, name)
    depth = {"{": 0, "(": 0}
    for char in query:
        if char in "{(":
            depth[char] += 1
        elif char in "})":
            depth["{" if char == "}" else "("] -= 1
            assert min(depth.values()) >= 0, f"{name} closes more than it opened"
    assert depth == {"{": 0, "(": 0}, f"{name} leaves {depth} open"


def test_milestone_routes_new_and_reassigned_work_without_rewriting_history() -> None:
    cards = [
        card(600, milestone=3, iteration=None),
        card(401, milestone=3, iteration="it-6"),
        card(601, milestone=4, parent=401),
        card(602, milestone=10, parent=402),
        card(402, milestone=10),
        card(603, milestone=4, iteration="it-11"),
        card(224, milestone=7),
        card(604, milestone=9, state="CLOSED", closed="2026-11-02"),
        card(605, milestone=99, iteration=None),
    ]
    assert placed(cards, Plan.read(), 15) == [9, 9, 8, 7, 7, 11, None, 1, 4]


def test_postponed_work_does_not_roll_through_a_multisprint_milestone() -> None:
    goals = Plan.of({"iteration": [{"milestones": [3]} for _ in range(5)]})
    cards = [card(601, milestone=3, labels=("postponed",), iteration=it) for it in ("it-3", None)]
    for node in cards:
        assert placed([node], goals) == [None]
    assert placed([card(602, milestone=3, iteration="it-3")], goals) == [4]


def test_milestones_use_positive_github_numbers() -> None:
    with pytest.raises(SystemExit, match="Invalid milestone"):
        Plan.of({"iteration": [{"milestones": ["Godot"]}]})
