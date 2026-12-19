"""Keeps the project board current (#118, #421): the iterations named and filled from the plan
in docs/iterations.toml, each with the share of its issues done; an iteration that ends sends
its open issues into the next and its postponed ones back to the backlog; one whose issues are
all closed ends early and the next one starts (#120); two iterations always lie ahead; each
card's status follows its issue; and the project's README lists every iteration's progress.

    uv run python scripts/board.py 2             once, saying what it changed
    uv run python scripts/board.py 2 --dry-run   what it would change, changing nothing

The number is the project's, among the projects of the repository's owner. GitHub switches
the Current iteration and Next iteration views by date (`iteration:@current`, `@next`), but it
moves no card, adds no iteration and counts nothing: this does. `.github/workflows/board.yml`
runs it on pushes to `main`, issue changes including labels and milestones, and on an
hourly schedule that GitHub runs only two or three times a day, with the secret PROJECT_TOKEN,
a classic token with the `project` scope: a fine-grained token can't reach a project a user
owns. On a person's machine it acts with the token `scripts/github.py` finds;
`gh auth login --scopes project` gives one that can.
"""

import argparse
import re
import subprocess
import sys
import time
import tomllib
from collections.abc import Callable, Iterable, Iterator, Mapping, Sequence
from dataclasses import dataclass, field, replace
from datetime import date, datetime, timedelta
from pathlib import Path
from typing import Any, ClassVar

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from scripts.github import GitHub, repo_slug, token, utf8_output  # noqa: E402


class Graph:
    """GitHub's GraphQL API, through `scripts/github.py`'s client. An answer with errors
    stops the run with GitHub's words: the next run tries again. `pause` comes before each
    mutation, so a run that moves hundreds of cards stays within GitHub's secondary rate
    limits; whatever it didn't get to, the next run does."""

    def __init__(self, github: GitHub, pause: Callable[[], None] = lambda: None) -> None:
        self._github = github
        self._pause = pause

    def ask(self, query: str, **variables: Any) -> Any:
        if query.lstrip().startswith("mutation"):
            self._pause()
        answer = self._github.call("POST", "/graphql", {"query": query, "variables": variables})
        if errors := answer.get("errors"):
            said = "; ".join(str(error.get("message", error)) for error in errors)
            raise SystemExit(f"GitHub's GraphQL API: {said}")
        return answer["data"]


@dataclass(frozen=True, slots=True)
class Iteration:
    """One of the board's iterations; `id` is None until GitHub has made it."""

    id: str | None
    title: str
    start: date
    days: int

    # "Iteration 4 · The summit push · 25%": its number, goal and share done (#421).
    NAMED: ClassVar[re.Pattern[str]] = re.compile(
        r"Iteration \d+(?: · (?!\d+%$)(?P<goal>.+?))?(?: · \d+%)?"
    )
    MONTHS: ClassVar[tuple[str, ...]] = (
        *("Jan", "Feb", "Mar", "Apr", "May", "Jun"),
        *("Jul", "Aug", "Sep", "Oct", "Nov", "Dec"),
    )

    @classmethod
    def from_graph(cls, node: Mapping[str, Any]) -> Iteration:
        return cls(
            node.get("id"), node["title"], date.fromisoformat(node["startDate"]), node["duration"]
        )

    @property
    def end(self) -> date:
        """The day after its last."""
        return self.start + timedelta(days=self.days)

    def holds(self, day: date) -> bool:
        return self.start <= day < self.end

    def ended(self, day: date) -> bool:
        return self.end <= day

    def goal(self) -> str | None:
        """What its title says it's for: the goal of "Iteration 4 · The summit push · 25%";
        a title of a person's own, not "Iteration <n> …", is all goal."""
        found = self.NAMED.fullmatch(self.title)
        if found is None:
            return self.title or None
        return found.group("goal")

    def dates(self) -> str:
        """Its first and last days: "12 – 25 Dec 2026", "31 Oct – 13 Nov 2026"."""
        first, last = self.start, self.end - timedelta(days=1)
        if first.year != last.year:
            return f"{self.day(first)} {first.year} – {self.day(last)} {last.year}"
        if first.month != last.month:
            return f"{self.day(first)} – {self.day(last)} {last.year}"
        return f"{first.day} – {self.day(last)} {last.year}"

    def sent(self) -> dict[str, Any]:
        """As GitHub takes it back: with its id, which keeps it and so its cards (GitHub's
        `ProjectV2Iteration.id`), or without for a new one."""
        known = {"id": self.id} if self.id else {}
        return known | {"title": self.title, "startDate": str(self.start), "duration": self.days}

    @classmethod
    def day(cls, of: date) -> str:
        """ "12 Dec", in English whatever the machine's language."""
        return f"{of.day} {cls.MONTHS[of.month - 1]}"


@dataclass(frozen=True, slots=True)
class IterationPlan:
    """The Iteration field's iterations, ended and coming, by start: the n-th is Iteration n."""

    field_id: str
    iterations: tuple[Iteration, ...]
    days: int

    AHEAD: ClassVar[int] = 2  # so Next iteration always has one, and the one after waits

    @classmethod
    def from_graph(cls, field: Mapping[str, Any]) -> IterationPlan:
        config = field["configuration"]
        nodes = [*config["completedIterations"], *config["iterations"]]
        its = sorted((Iteration.from_graph(node) for node in nodes), key=lambda it: it.start)
        return cls(field["id"], tuple(its), config["duration"])

    def current(self, day: date) -> Iteration | None:
        return next((it for it in self.iterations if it.holds(day)), None)

    def ahead(self, day: date) -> tuple[Iteration, ...]:
        return tuple(it for it in self.iterations if it.start > day)

    def at(self, day: date) -> Iteration | None:
        """The iteration holding `day`, or else the last one begun before it."""
        begun = [it for it in self.iterations if it.start <= day]
        return next((it for it in begun if it.holds(day)), begun[-1] if begun else None)

    def number(self, iteration: Iteration) -> int:
        return self.iterations.index(iteration) + 1

    def numbered(self, number: int | None) -> Iteration | None:
        if number is None or not 1 <= number <= len(self.iterations):
            return None
        return self.iterations[number - 1]

    def holding(self, iteration_id: str | None) -> Iteration | None:
        """The iteration a card's value names, if it's one of these."""
        if iteration_id is None:
            return None
        return next((it for it in self.iterations if it.id == iteration_id), None)

    def kept_to(self, count: int, day: date) -> IterationPlan:
        """This plan, with iterations added after the last until there are `count` of them,
        the plan's, and `AHEAD` lie ahead of `day`."""
        plan = self
        while len(plan.iterations) < count:
            plan = replace(plan, iterations=(*plan.iterations, plan._following(day)))
        return plan.kept_ahead(day)

    def kept_ahead(self, day: date) -> IterationPlan:
        """This plan, or one with iterations added after the last, two weeks each, until
        `AHEAD` lie ahead of `day`: past the last one, they run on to it first."""
        plan = self
        while len(plan.ahead(day)) < self.AHEAD:
            plan = replace(plan, iterations=(*plan.iterations, plan._following(day)))
        return plan

    def closed_early(self, day: date) -> IterationPlan:
        """This plan with the current iteration's last day made yesterday, and each one after
        it starting where the one before ends, as long as it was. An iteration lasts at least
        a day, so on its first day the plan stays as it is."""
        current = self.current(day)
        if current is None or current.start >= day:
            return self
        its = list(self.iterations)
        at = its.index(current)
        its[at] = replace(current, days=(day - current.start).days)
        for k in range(at + 1, len(its)):
            its[k] = replace(its[k], start=its[k - 1].end)
        return replace(self, iterations=tuple(its))

    def named(self, titles: Sequence[str]) -> IterationPlan:
        """This plan with each iteration titled as `titles` says, in order."""
        its = (replace(it, title=title) for it, title in zip(self.iterations, titles, strict=True))
        return replace(self, iterations=tuple(its))

    def sent(self) -> dict[str, Any]:
        """The configuration GitHub takes. It replaces the iterations it's sent, so the ended
        ones go too, with their ids: one left out would take its cards' history with it."""
        return {
            "startDate": str(self.iterations[0].start),
            "duration": self.days,
            "iterations": [it.sent() for it in self.iterations],
        }

    def placeholders(self) -> IterationPlan:
        """For a dry run: the iterations not made yet, given ids of their own."""
        its = tuple(it if it.id else replace(it, id=f"(new) {it.title}") for it in self.iterations)
        return replace(self, iterations=its)

    def _following(self, day: date) -> Iteration:
        if not self.iterations:
            return Iteration(None, "Iteration 1", day, self.days)
        last = self.iterations[-1]
        return Iteration(None, f"Iteration {len(self.iterations) + 1}", last.end, self.days)


@dataclass(frozen=True, slots=True)
class Plan:
    """docs/iterations.toml (#421): each iteration's goal, in order, the issues planned for
    each, the backlog's, and what the project is, for the top of its README."""

    goals: tuple[str, ...]
    planned: Mapping[int, int]  # an issue's number: the iteration it's planned for, from 1
    backlog: frozenset[int]
    about: str = ""
    phases: Mapping[int, tuple[int, ...]] = field(default_factory=dict)

    FILE: ClassVar[Path] = Path(__file__).resolve().parents[1] / "docs" / "iterations.toml"

    @classmethod
    def read(cls, path: Path = FILE) -> Plan:
        with path.open("rb") as file:
            return cls.of(tomllib.load(file))

    @classmethod
    def of(cls, data: Mapping[str, Any]) -> Plan:
        """An issue planned twice, or both in an iteration and in the backlog, stops the run:
        which was meant can't be told."""
        goals: list[str] = []
        planned: dict[int, int] = {}
        phases: dict[int, tuple[int, ...]] = {}
        for n, iteration in enumerate(data.get("iteration", []), start=1):
            for milestone in iteration.get("milestones", []):
                if type(milestone) is not int or milestone < 1:
                    raise SystemExit(f"Invalid milestone in iteration {n}: {milestone}")
                phases[milestone] = (*phases.get(milestone, ()), n)
            goals.append(str(iteration.get("goal", "")))
            for issue in iteration.get("issues", []):
                if issue in planned:
                    raise SystemExit(
                        f"#{issue} is planned for iterations {planned[issue]} and {n}."
                    )
                planned[issue] = n
        backlog = frozenset(data.get("backlog", {}).get("issues", []))
        if both := sorted(backlog & planned.keys()):
            named = ", ".join(f"#{issue}" for issue in both)
            raise SystemExit(f"Planned for an iteration and in the backlog: {named}.")
        return cls(tuple(goals), planned, backlog, str(data.get("about", "")).strip(), phases)

    def goal(self, number: int) -> str | None:
        if not 1 <= number <= len(self.goals):
            return None
        return self.goals[number - 1] or None

    def iteration_of(self, issue: int) -> int | None:
        return self.planned.get(issue)

    def holds_back(self, issue: int) -> bool:
        return issue in self.backlog


@dataclass(frozen=True, slots=True)
class Card:
    """A card of an issue, with what its iteration and status follow."""

    item: str
    number: int
    title: str
    open: bool
    closed: date | None  # the day it was closed, in UTC
    completed: bool  # closed as done, not as not planned or as a duplicate
    handed: bool  # a `claude:<login>` label: someone's Claude has it
    held: bool  # `postponed`, and not a question for the author: nobody may start it yet
    commented: bool
    in_review: bool  # an open PR closes it
    parent: int | None  # the issue it's a sub-issue of
    status: str | None
    iteration: str | None
    estimate: float | None  # the board's Estimate

    milestone: int | None = None

    HANDED: ClassVar[str] = "claude:"
    HELD: ClassVar[str] = "postponed"
    QUESTION: ClassVar[str] = "question"  # answered by the author, postponed or not
    NOT_DONE: ClassVar[frozenset[str]] = frozenset({"NOT_PLANNED", "DUPLICATE"})
    ESTIMATED: ClassVar[re.Pattern[str]] = re.compile(r"\[~\$([\d,]+(?:\.\d+)?)\]")

    @classmethod
    def from_graph(cls, node: Mapping[str, Any]) -> Card | None:
        """None for an item that isn't an issue: a draft, a PR."""
        issue = node.get("content") or {}
        if "number" not in issue:
            return None
        labels = [label["name"] for label in issue["labels"]["nodes"]]
        closed = issue.get("closedAt")
        return cls(
            node["id"],
            issue["number"],
            issue.get("title", ""),
            issue["state"] == "OPEN",
            datetime.fromisoformat(closed).date() if closed else None,
            issue.get("stateReason") not in cls.NOT_DONE,
            any(name.startswith(cls.HANDED) for name in labels),
            cls.HELD in labels and cls.QUESTION not in labels,
            issue["comments"]["totalCount"] > 0,
            issue["closedByPullRequestsReferences"]["totalCount"] > 0,
            (issue.get("parent") or {}).get("number"),
            (node.get("status") or {}).get("name"),
            (node.get("iteration") or {}).get("iterationId"),
            (node.get("estimate") or {}).get("number"),
            (issue.get("milestone") or {}).get("number"),
        )

    def estimated(self) -> float | None:
        """The estimate its title starts with, "[~$40] …", in dollars (CLAUDE.md)."""
        found = self.ESTIMATED.search(self.title)
        return float(found.group(1).replace(",", "")) if found else None


@dataclass(frozen=True, slots=True)
class Estimates:
    """What each card counts for on the board (#421): its title's estimate, less its
    sub-issues' own, so a stage and its parts count each dollar once, in an iteration's sum as
    in a view's. A part closed as not planned or as a duplicate was nobody's work: it takes
    nothing off; one estimated at more than its parent leaves the parent none of its own."""

    own: Mapping[int, float]  # an issue's number: its dollars, beyond its sub-issues'

    @classmethod
    def of(cls, cards: Iterable[Card]) -> Estimates:
        cards = list(cards)
        parts: dict[int, float] = {}
        for card in cards:
            value = card.estimated()
            if card.parent is not None and value is not None and (card.open or card.completed):
                parts[card.parent] = parts.get(card.parent, 0.0) + value
        own = {
            card.number: max(0.0, value - parts.get(card.number, 0.0))
            for card in cards
            if (value := card.estimated()) is not None
        }
        return cls(own)

    def of_card(self, card: Card) -> float | None:
        return self.own.get(card.number)


class Placement:
    """Where each card belongs on `day` (#421): an iteration, or None, the backlog.

    - Closed, it stays in its iteration if it closed in that one's days, or on the day after,
      when the iteration ended early for it; otherwise it goes to the iteration it closed in.
      Closed as not planned or as a duplicate, it was no iteration's work.
    - Open, the milestone limits the eligible sprints. An explicit backlog entry wins.
      Within that phase it follows the plan while its sprint is live, or goes to the backlog
      if the plan says so, and with its parent issue if the plan names it nowhere. Otherwise it
      stays in an iteration that hasn't ended; from none, or from one that has, it goes into
      the current one, as work going on, and a postponed one into the backlog, since nobody may
      start it: so the cards nobody works on don't pile up in each iteration in turn, holding
      every one of them open to its last day."""

    def __init__(self, plan: Plan, its: IterationPlan, day: date, cards: Iterable[Card]) -> None:
        self._plan = plan
        self._its = its
        self._day = day
        self._cards = {card.number: card for card in cards}
        self._placed: dict[int, Iteration | None] = {}

    def of(self, card: Card) -> Iteration | None:
        if card.number not in self._placed:
            self._placed[card.number] = None  # a parent that leads back here finds none
            self._placed[card.number] = self._place(card)
        return self._placed[card.number]

    def _place(self, card: Card) -> Iteration | None:
        now = self._its.holding(card.iteration)
        if not card.open:
            return self._done(card, now)
        if self._plan.holds_back(card.number):
            return None
        planned = self._plan.iteration_of(card.number)
        phase = self._plan.phases.get(card.milestone or 0, ())
        if phase and planned not in phase:
            planned = None
        if (it := self._its.numbered(planned)) is not None and not it.ended(self._day):
            return it
        if planned is None and (parent := self._with_parent(card)) is not None:
            if not phase or self._its.number(parent) in phase:
                return parent
        if now is not None and not now.ended(self._day):
            if not phase or self._its.number(now) in phase:
                return now
        # A postponed card must stay out after its sprint ends, even on a second
        # run when its old iteration value has already been cleared.
        if card.held and phase:
            first = self._its.numbered(planned or phase[0])
            if first is not None and first.ended(self._day):
                return None
        for number in phase:
            if (it := self._its.numbered(number)) is not None and not it.ended(self._day):
                return it
        return None if card.held else self._its.current(self._day)

    def _done(self, card: Card, now: Iteration | None) -> Iteration | None:
        if not card.completed:
            return None
        if card.closed is None or (now is not None and now.start <= card.closed <= now.end):
            return now
        return self._its.at(card.closed)

    def _with_parent(self, card: Card) -> Iteration | None:
        parent = self._cards.get(card.parent) if card.parent is not None else None
        placed = self.of(parent) if parent is not None else None
        return placed if placed is not None and not placed.ended(self._day) else None


@dataclass(frozen=True, slots=True)
class Progress:
    """An iteration as its title and the project's README show it (#421): its number, goal
    and dates, its issues done of all, and what they were estimated at."""

    number: int
    iteration: Iteration
    goal: str | None
    done: int
    total: int
    estimate: float  # in dollars, of its issues' own estimates (Estimates)

    @classmethod
    def of(
        cls,
        plan: Plan,
        its: IterationPlan,
        cards: Sequence[Card],
        placement: Placement,
        estimates: Estimates,
    ) -> tuple[Progress, ...]:
        rows = []
        for n, it in enumerate(its.iterations, start=1):
            held = [card for card in cards if placement.of(card) == it]
            done = sum(not card.open for card in held)
            estimate = sum(estimates.of_card(card) or 0 for card in held)
            rows.append(cls(n, it, plan.goal(n) or it.goal(), done, len(held), estimate))
        return tuple(rows)

    @property
    def percent(self) -> int:
        """Rounded down, so only an iteration whose issues are all done shows 100."""
        return self.done * 100 // self.total if self.total else 0

    def title(self) -> str:
        """ "Iteration 4 · Godot: 60 fps and the core in C# · 17%"; the share once it has
        issues."""
        goal = [self.goal] if self.goal else []
        share = [f"{self.percent}%"] if self.total else []
        return " · ".join([f"Iteration {self.number}", *goal, *share])


@dataclass(frozen=True, slots=True)
class Readme:
    """The project's README and short description (#421): what the project is, the iteration
    under way, and every iteration with its dates, goal and progress."""

    about: str
    rows: tuple[Progress, ...]
    current: int | None  # the number of the iteration under way
    repo: str  # "owner/name", for the links

    BAR: ClassVar[int] = 10
    HOW: ClassVar[str] = (
        "**How it runs.** Each iteration is a two-week sprint with a goal and the issues "
        "planned for it in [docs/iterations.toml]({blob}/docs/iterations.toml). It ends on its "
        "last day, or as soon as every issue in it is closed: the next one starts that day, and "
        "the ones after move up. When it ends, its open issues move into the next one and its "
        "postponed ones go back to the backlog. Explicit backlog entries stay there. "
        "Within a milestone, a planned sprint takes priority, followed by the parent's sprint, "
        "a matching existing assignment and the earliest remaining sprint. Unscheduled work "
        "without a matching sprint goes into the current iteration unless postponed. "
        "[scripts/board.py]({blob}/scripts/board.py) updates this board on issue changes, "
        "merges and scheduled runs."
    )

    def text(self) -> str:
        lines = [self.about, ""] if self.about else []
        if (now := self._now()) is not None:
            lines += [
                f"**Now: Iteration {now.number}, {now.goal or 'no goal yet'}**, "
                f"{now.iteration.dates()}: {now.done} of {now.total} done ({now.percent}%).",
                "",
            ]
        lines += [
            "| Iteration | Dates | Goal | Done | Progress | Estimate |",
            "| --- | --- | --- | --- | --- | --- |",
            *(self._row(row) for row in self.rows),
            "",
            self.HOW.format(blob=f"https://github.com/{self.repo}/blob/main"),
        ]
        return "\n".join(lines)

    def short(self) -> str:
        """ "Iteration 4 of 15: Godot: 60 fps and the core in C# · 17% done · until 25 Dec"."""
        now = self._now()
        if now is None:
            return f"{len(self.rows)} iterations, planned in docs/iterations.toml"
        last = now.iteration.end - timedelta(days=1)
        goal = f": {now.goal}" if now.goal else ""
        return (
            f"Iteration {now.number} of {len(self.rows)}{goal} · {now.percent}% done · "
            f"until {Iteration.day(last)}"
        )

    def _now(self) -> Progress | None:
        return next((row for row in self.rows if row.number == self.current), None)

    def _row(self, row: Progress) -> str:
        filled = row.percent * self.BAR // 100
        cells = [
            str(row.number),
            row.iteration.dates(),
            row.goal or "",
            f"{row.done} of {row.total}" if row.total else "–",
            f"{'█' * filled}{'░' * (self.BAR - filled)} {row.percent}%" if row.total else "–",
            f"${row.estimate:,.0f}" if row.estimate else "–",
        ]
        if row.number == self.current:
            cells = [f"**{cell}**" if cell not in ("", "–") else cell for cell in cells]
            cells[2] = f"{cells[2]}, under way"
        return f"| {' | '.join(cells)} |"


class StatusRule:
    """A card's status, from its issue. It only moves a card forward, so one a person moved
    ahead stays; it moves one back only out of Done when the issue is reopened, and out of In
    review when the PR closed unmerged."""

    ORDER: ClassVar[tuple[str, ...]] = ("Backlog", "Ready", "In progress", "In review", "Done")

    def __init__(self, current: str | None) -> None:
        self._current = current  # the iteration under way's id

    def wanted(self, card: Card, iteration: str | None) -> str:
        if not card.open:
            return "Done"
        if card.in_review:
            return "In review"
        if card.handed and card.commented:
            return "In progress"
        if card.handed:
            return "Ready"
        if not card.held and self._current is not None and iteration == self._current:
            # In the iteration under way, talked about on the issue: a project thread on it.
            return "In progress" if card.commented else "Ready"
        return "Backlog"

    def next(self, card: Card, iteration: str | None) -> str | None:
        """The status to set, or None to leave the card as it is."""
        wanted = self.wanted(card, iteration)
        if card.status == wanted:
            return None
        if card.status not in self.ORDER:
            return wanted
        if card.open and card.status == "Done":
            return wanted
        if card.open and card.status == "In review" and not card.in_review:
            return wanted
        return wanted if self.ORDER.index(wanted) > self.ORDER.index(card.status) else None


@dataclass(frozen=True, slots=True)
class Project:
    """The board as GitHub has it: its Status, Iteration and Estimate fields, its README and
    its short description."""

    id: str
    status: str
    options: Mapping[str, str]  # a status's name: its option's id
    plan: IterationPlan
    estimate: str | None  # the Estimate field's id; a board without one gets no estimates
    readme: str
    short: str

    STATUS: ClassVar[str] = "Status"
    ITERATION: ClassVar[str] = "Iteration"
    ESTIMATE: ClassVar[str] = "Estimate"

    @classmethod
    def from_graph(cls, project: Mapping[str, Any]) -> Project:
        fields = {field.get("name"): field for field in project["fields"]["nodes"]}
        for name in (cls.STATUS, cls.ITERATION):
            if name not in fields:
                raise SystemExit(f"The board has no field named {name}.")
        options = {option["name"]: option["id"] for option in fields[cls.STATUS]["options"]}
        if missing := [name for name in StatusRule.ORDER if name not in options]:
            raise SystemExit(f"The board's Status has no {', '.join(missing)}: name them so.")
        plan = IterationPlan.from_graph(fields[cls.ITERATION])
        estimate = (fields.get(cls.ESTIMATE) or {}).get("id")
        return cls(
            project["id"],
            fields[cls.STATUS]["id"],
            options,
            plan,
            estimate,
            project.get("readme") or "",
            project.get("shortDescription") or "",
        )


class Board:
    """A user's or organisation's project board, kept current on a given day."""

    OWNER: ClassVar[str] = (
        "repositoryOwner(login: $owner) { ... on ProjectV2Owner { projectV2(number: $number) {"
    )
    ITERATION_FIELD: ClassVar[str] = """... on ProjectV2IterationField { id name configuration {
        duration iterations { id title startDate duration }
        completedIterations { id title startDate duration } } }"""
    FIELDS: ClassVar[str] = f"""query BoardFields($owner: String!, $number: Int!) {{ {OWNER} id
        readme shortDescription
        fields(first: 50) {{ nodes {{ ... on ProjectV2FieldCommon {{ id name }}
          ... on ProjectV2SingleSelectField {{ options {{ id name }} }}
          {ITERATION_FIELD} }} }} }} }} }} }}"""
    CARDS: ClassVar[str] = f"""query BoardCards($owner: String!, $number: Int!, $after: String) {{
        {OWNER} items(first: 100, after: $after) {{ pageInfo {{ hasNextPage endCursor }}
          nodes {{ id content {{ ... on Issue {{ number title state stateReason closedAt
            milestone {{ number }}
            labels(first: 50) {{ nodes {{ name }} }} comments {{ totalCount }}
            closedByPullRequestsReferences(first: 1) {{ totalCount }} parent {{ number }} }} }}
          status: fieldValueByName(name: "{Project.STATUS}") {{
            ... on ProjectV2ItemFieldSingleSelectValue {{ name }} }}
          iteration: fieldValueByName(name: "{Project.ITERATION}") {{
            ... on ProjectV2ItemFieldIterationValue {{ iterationId }} }}
          estimate: fieldValueByName(name: "{Project.ESTIMATE}") {{
            ... on ProjectV2ItemFieldNumberValue {{ number }} }} }} }} }} }} }} }}"""
    SET_ITERATIONS: ClassVar[str] = f"""mutation SetIterations($field: ID!,
        $config: ProjectV2IterationFieldConfigurationInput!) {{
        updateProjectV2Field(input: {{fieldId: $field, iterationConfiguration: $config}}) {{
          projectV2Field {{ {ITERATION_FIELD} }} }} }}"""
    SET_VALUE: ClassVar[str] = """mutation SetValue($project: ID!, $item: ID!, $field: ID!,
        $value: ProjectV2FieldValue!) {
        updateProjectV2ItemFieldValue(input: {projectId: $project, itemId: $item,
          fieldId: $field, value: $value}) { clientMutationId } }"""
    CLEAR_VALUE: ClassVar[str] = """mutation ClearValue($project: ID!, $item: ID!, $field: ID!) {
        clearProjectV2ItemFieldValue(input: {projectId: $project, itemId: $item,
          fieldId: $field}) { clientMutationId } }"""
    DESCRIBE: ClassVar[str] = """mutation Describe($project: ID!, $readme: String!,
        $short: String!) {
        updateProjectV2(input: {projectId: $project, readme: $readme,
          shortDescription: $short}) { clientMutationId } }"""

    def __init__(self, graph: Graph, owner: str, number: int, plan: Plan, repo: str) -> None:
        self._graph = graph
        self._owner = owner
        self._number = number
        self._plan = plan
        self._repo = repo  # "owner/name", for the README's links

    def keep(self, day: date, dry_run: bool = False) -> list[str]:
        """Keeps the board current on `day`, and says what it changed, a line each; a dry
        run says the same and changes nothing."""
        project = self._project_now()
        cards = list(self._cards())
        said: list[str] = []
        its = project.plan.kept_to(len(self._plan.goals), day)
        if added := its.iterations[len(project.plan.iterations) :]:
            said.append(f"Iterations added: {', '.join(it.title for it in added)}")
        its = self._done_early(its, cards, day, said)
        placement = Placement(self._plan, its, day, cards)
        estimates = Estimates.of(cards)
        rows = Progress.of(self._plan, its, cards, placement, estimates)
        named = its.named([row.title() for row in rows])
        said.extend(
            f"{new.title} (was {old.title})"
            for old, new in zip(its.iterations, named.iterations, strict=True)
            if new.title != old.title
        )
        where = {card.number: placement.of(card) for card in cards}
        at = {number: its.number(it) if it else None for number, it in where.items()}
        final = named
        if named != project.plan:
            if dry_run:
                final = named.placeholders()
            else:
                final = self._send(named, said)
                cards = list(self._cards())  # as GitHub keeps them now
        current = final.current(day)
        rule = StatusRule(current.id if current else None)
        for card in cards:
            if card.number in at:  # one new since the board was read waits for the next run
                self._place(project, final, card, at[card.number], rule, said, dry_run)
        now = its.current(day)
        readme = Readme(self._plan.about, rows, its.number(now) if now else None, self._repo)
        self._describe(project, readme, said, dry_run)
        self._estimate(project, cards, estimates, said, dry_run)
        return said

    def _done_early(
        self, its: IterationPlan, cards: Sequence[Card], day: date, said: list[str]
    ) -> IterationPlan:
        """The plan ended early when every card of the current iteration is closed. An
        iteration with no cards ends by its date, so the empty ones ahead don't run through."""
        current = its.current(day)
        if current is None:
            return its
        placement = Placement(self._plan, its, day, cards)
        held = [card for card in cards if placement.of(card) == current]
        if not held or any(card.open for card in held):
            return its
        early = its.closed_early(day)
        following = early.current(day)
        if early != its and following is not None:
            said.append(
                f"Iteration {its.number(current)} done early: "
                f"Iteration {early.number(following)} starts {day}"
            )
        return early

    def _place(
        self,
        project: Project,
        its: IterationPlan,
        card: Card,
        at: int | None,
        rule: StatusRule,
        said: list[str],
        dry_run: bool,
    ) -> None:
        """Moves the card into Iteration `at`, or the backlog for None, and its status on."""
        wanted = its.numbered(at)
        wanted_id = wanted.id if wanted else None
        if wanted_id != card.iteration:
            was = its.holding(card.iteration)
            source = f"#{card.number}: Iteration {its.number(was)} →" if was else f"#{card.number}:"
            if wanted is None:
                said.append(f"{source} backlog" if was else f"{source} into the backlog")
                if not dry_run:
                    self._clear(project, card, its.field_id)
            else:
                said.append(f"{source} Iteration {at}" if was else f"{source} into Iteration {at}")
                if not dry_run:
                    self._set(project, card, its.field_id, {"iterationId": wanted_id})
        if status := rule.next(card, wanted_id):
            said.append(f"#{card.number}: {card.status or 'no status'} → {status}")
            if not dry_run:
                option = {"singleSelectOptionId": project.options[status]}
                self._set(project, card, project.status, option)

    def _describe(self, project: Project, readme: Readme, said: list[str], dry_run: bool) -> None:
        text, short = readme.text(), readme.short()
        if (self._plain(text), short) == (self._plain(project.readme), project.short):
            return
        said.append(f"The README, rewritten:\n{text}" if dry_run else "The README, rewritten")
        if not dry_run:
            self._graph.ask(self.DESCRIBE, project=project.id, readme=text, short=short)

    def _estimate(
        self,
        project: Project,
        cards: Sequence[Card],
        estimates: Estimates,
        said: list[str],
        dry_run: bool,
    ) -> None:
        """Each card's Estimate, its own (Estimates): what the board sums, iteration by
        iteration. One whose title has none is left as it is."""
        if project.estimate is None:
            return
        for card in cards:
            if (value := estimates.of_card(card)) is not None and value != card.estimate:
                said.append(f"#{card.number}: estimate ${value:g}")
                if not dry_run:
                    self._set(project, card, project.estimate, {"number": value})

    def _project(self, query: str, **variables: Any) -> Mapping[str, Any]:
        owner = self._graph.ask(query, owner=self._owner, number=self._number, **variables)
        project: Mapping[str, Any] | None = (owner.get("repositoryOwner") or {}).get("projectV2")
        if project is None:
            raise SystemExit(
                f"{self._owner} has no project {self._number}, or the token can't see it."
            )
        return project

    def _project_now(self) -> Project:
        return Project.from_graph(self._project(self.FIELDS))

    def _cards(self) -> Iterator[Card]:
        after: str | None = None
        while True:
            items = self._project(self.CARDS, after=after)["items"]
            for node in items["nodes"]:
                if (card := Card.from_graph(node)) is not None:
                    yield card
            if not items["pageInfo"]["hasNextPage"]:
                return
            after = items["pageInfo"]["endCursor"]

    def _send(self, plan: IterationPlan, said: list[str]) -> IterationPlan:
        """Sends the iterations, and takes them back as GitHub made them. Should it have made
        any anew, its cards lost it: the cards are read again after, and set again."""
        answer = self._graph.ask(self.SET_ITERATIONS, field=plan.field_id, config=plan.sent())
        made = IterationPlan.from_graph(answer["updateProjectV2Field"]["projectV2Field"])
        kept = {it.id for it in made.iterations}
        if any(it.id and it.id not in kept for it in plan.iterations):
            said.append("GitHub made the iterations anew: their cards are set again")
        return made

    def _set(self, project: Project, card: Card, field: str, value: Mapping[str, Any]) -> None:
        self._graph.ask(
            self.SET_VALUE, project=project.id, item=card.item, field=field, value=value
        )

    def _clear(self, project: Project, card: Card, field: str) -> None:
        self._graph.ask(self.CLEAR_VALUE, project=project.id, item=card.item, field=field)

    @staticmethod
    def _plain(text: str) -> str:
        """As GitHub may give a text back: its line endings and the space round it aside."""
        return text.replace("\r\n", "\n").strip()


def main(argv: Sequence[str] | None = None) -> None:
    utf8_output()
    parser = argparse.ArgumentParser(prog="scripts/board.py", description=__doc__.split("\n")[0])
    parser.add_argument("number", type=int, help="the project's number, of the repository's owner")
    parser.add_argument(
        "--dry-run", action="store_true", help="say what would change, change nothing"
    )
    args = parser.parse_args(argv)
    remote = subprocess.run(
        ["git", "remote", "get-url", "origin"], capture_output=True, text=True, check=True
    ).stdout.strip()
    slug = repo_slug(remote)
    graph = Graph(GitHub(slug, token()), pause=lambda: time.sleep(1))
    board = Board(graph, slug.split("/")[0], args.number, Plan.read(), slug)
    said = board.keep(date.today(), args.dry_run)
    print("\n".join(said) if said else "Nothing to change.")
    if said and args.dry_run:
        print("A dry run: nothing changed.")


if __name__ == "__main__":
    main()
