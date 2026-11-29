"""scripts/agents.py: what the session manager and its agents share (#387)."""

import os
import subprocess
import sys
from datetime import datetime
from pathlib import Path

import pytest

from scripts.agents import (
    LABEL_FAMILIES,
    ROOT,
    AgentPower,
    Child,
    CompactShare,
    GpuLock,
    ManagerConfig,
    ManagerLock,
    Priority,
    WatchLock,
    WikiLock,
    main_checkout,
)
from tests.fakes import Worktrees

pytestmark = pytest.mark.unit
SESSION = WatchLock.SESSION

DEFAULT = AgentPower("opus", "xhigh")
PCT = "CLAUDE_AUTOCOMPACT_PCT_OVERRIDE"


# --- the settings ----------------------------------------------------------------------------


def test_without_the_file_the_defaults_hold(tmp_path: Path) -> None:
    config = ManagerConfig.load(tmp_path)

    assert config == ManagerConfig()
    assert config.power == DEFAULT
    assert config.max_parallel == 3
    assert config.compaction == CompactShare(25)  # #441: a quarter of the window
    assert config.worktrees(tmp_path / "repo") == (tmp_path / "worktrees").resolve()
    assert config.watch_every_seconds == 120  # #445: a session's watcher looks as often


def test_the_file_overrides_what_it_names(tmp_path: Path) -> None:
    (tmp_path / "agent-manager.toml").write_text(
        'default_model = "sonnet"\nmax_parallel = 4\nwatch_every_seconds = 300\n',
        encoding="utf-8",
    )

    config = ManagerConfig.load(tmp_path)

    assert config.power == AgentPower("sonnet", "xhigh")
    assert config.max_parallel == 4
    assert config.watch_every_seconds == 300
    assert config.watcher_backoff_seconds == ManagerConfig().watcher_backoff_seconds


def test_a_wiki_run_may_give_its_agent_another_power() -> None:
    # #295: `agent_manager.py wiki --model opus --effort high`, for this run only.
    config = ManagerConfig()

    assert config.with_power("opus", "high").power == AgentPower("opus", "high")
    assert config.with_power(effort="max").power == AgentPower("opus", "max")
    assert config.with_power() == config
    with pytest.raises(ValueError, match="model 'gpt'"):
        config.with_power("gpt")


def test_the_repository_s_file_says_the_defaults() -> None:
    # agent-manager.toml is where a developer looks for them: it says what the code does.
    assert ManagerConfig.load() == ManagerConfig()


@pytest.mark.parametrize(
    "text",
    [
        'default_model = "gpt"\n',  # not Claude Code's
        'default_effort = "extreme"\n',
        "max_parallel = 0\n",
        'max_parallel = "two"\n',
        "watcher_backoff_seconds = 0\n",
        "watch_every_seconds = 2\n",  # seconds, not minutes: GitHub's limits want a minute
        "compact_at_percent = 0\n",  # Claude Code reads a share from 1 to 100
        "compact_at_percent = 101\n",
        'compact_at_percent = "a quarter"\n',
        "paralel = 2\n",  # a typo is said, not ignored
        "max_parallel = \n",  # not TOML
    ],
)
def test_a_wrong_setting_stops_the_start_and_says_which(tmp_path: Path, text: str) -> None:
    (tmp_path / "agent-manager.toml").write_text(text, encoding="utf-8")

    with pytest.raises(SystemExit, match="agent-manager.toml"):
        ManagerConfig.load(tmp_path)


# --- an agent's power ------------------------------------------------------------------------


def test_no_label_takes_the_defaults() -> None:
    assert DEFAULT.from_labels(["bug", "claude:bateks"]) == DEFAULT


def test_the_labels_set_model_and_effort_each_on_their_own() -> None:
    assert DEFAULT.from_labels(["model:haiku", "effort:high"]) == AgentPower("haiku", "high")
    assert DEFAULT.from_labels(["model:sonnet"]) == AgentPower("sonnet", "xhigh")
    assert DEFAULT.from_labels(["effort:max"]) == AgentPower("opus", "max")
    assert DEFAULT.from_labels(["model:fable"]) == AgentPower("fable", "xhigh")


def test_of_two_labels_in_a_family_the_stronger_wins() -> None:
    labels = ["model:haiku", "model:opus", "model:sonnet", "effort:max", "effort:high"]

    assert DEFAULT.from_labels(labels) == AgentPower("opus", "max")
    assert DEFAULT.from_labels(["model:opus", "model:fable"]) == AgentPower("fable", "xhigh")


def test_the_labels_are_claude_code_s_own_words() -> None:
    # #4: fable is the strongest model; low and medium are no efforts an agent runs with.
    assert AgentPower.labels() == [
        "model:haiku",
        "model:sonnet",
        "model:opus",
        "model:fable",
        "effort:high",
        "effort:xhigh",
        "effort:max",
    ]


def test_low_and_medium_are_no_efforts_any_more() -> None:
    with pytest.raises(ValueError, match="low"):
        AgentPower("opus", "low")
    with pytest.raises(ValueError, match="medium"):
        AgentPower("opus", "medium")


def test_without_an_unavailable_model_the_next_one_down_runs() -> None:
    # #4: Fable is on some accounts' plans only; an agent on an account that lacks it runs on
    # the strongest model left, with the effort its issue asked for.
    assert AgentPower("fable", "max").without({"fable"}) == AgentPower("opus", "max")
    assert AgentPower("fable", "high").without({"fable", "opus"}) == AgentPower("sonnet", "high")
    assert AgentPower("opus", "high").without({"fable"}) == AgentPower("opus", "high")
    assert AgentPower("fable", "max").without(set()) == AgentPower("fable", "max")
    assert AgentPower("haiku", "high").without({"haiku"}) == AgentPower("haiku", "high")


def test_a_priority_label_says_how_soon_an_issue_s_agent_starts() -> None:
    # #485: none is medium; of two, the higher wins, as the stronger power does.
    assert Priority.of(["bug", "model:opus"]) == Priority("medium")
    assert Priority.of(["priority:low"]) == Priority("low")
    assert Priority.of(["priority:low", "priority:high"]) == Priority("high")
    assert Priority("high").rank > Priority().rank > Priority("low").rank
    assert Priority.FAMILY.labels() == ["priority:low", "priority:medium", "priority:high"]
    with pytest.raises(ValueError, match="urgent"):
        Priority("urgent")


def test_the_label_families_are_the_manager_s_on_github() -> None:
    # What `scripts/agent_manager.py labels` makes, and what makes a task new to the watcher.
    assert [family.name for family in LABEL_FAMILIES] == ["model", "effort", "priority", "compact"]
    assert AgentPower.MODEL.label("opus") == "model:opus"
    assert Priority.FAMILY.description("high") == (
        "The agent manager starts this issue's agents at high priority; none is medium (#485)"
    )
    for family in LABEL_FAMILIES:  # GitHub's limit for a label's description
        assert all(len(family.description(value)) <= 100 for value in family.values)


def test_an_agent_knows_its_power_from_the_environment_the_manager_gave_it() -> None:
    power = AgentPower("sonnet", "high")

    assert AgentPower.of_agent(power.env()) == power
    assert str(power) == "sonnet/high"
    assert AgentPower.of_agent({}) is None  # a session in VS Code
    assert AgentPower.of_agent({**power.env(), "CLAUDE_AGENT_MODEL": "gpt"}) is None


# --- where Claude Code compacts --------------------------------------------------------------


def test_the_share_the_manager_sets_is_the_one_claude_code_reads() -> None:
    # #441: the manager puts it in an agent's environment, and the Stop hook (#349) reads
    # it from there as Claude Code does: the two agree on where a conversation is compacted.
    share = ManagerConfig().compaction

    assert share.env() == {PCT: "25"}
    assert CompactShare.from_env(share.env()) == share
    assert share.of(967_000) == 241_750  # of the window of the models with a 1M context
    assert str(share) == "25%"


def test_a_share_compacts_earlier() -> None:
    # #399: with 20 Claude Code compacts at a fifth of the window.
    assert CompactShare.from_env({PCT: "20"}).of(967_000) == 193_400
    assert CompactShare.from_env({PCT: "50.5"}).of(500_000) == 252_500
    assert CompactShare(50.5).env() == {PCT: "50.5"}


@pytest.mark.parametrize("value", ["", "0", "150", "-5", "soon"])
def test_a_share_claude_code_ignores_is_all_of_the_window(value: str) -> None:
    # It reads it as JavaScript's parseFloat, and only from above 0 to 100.
    assert CompactShare.from_env({PCT: value}) == CompactShare() == CompactShare.from_env({})
    assert CompactShare().of(967_000) == 967_000


def test_a_compact_label_gives_an_issue_s_agents_more_of_the_window() -> None:
    # #152: #26's agent read 300K tokens before it wrote a line, past a quarter of the window,
    # and compacted again and again. Its issue's label gives its agents more, and never less
    # than agent-manager.toml's share.
    share = CompactShare(25)

    assert share.from_labels(["bug", "model:opus"]) == share
    assert share.from_labels(["compact:50"]) == CompactShare(50)
    assert share.from_labels(["compact:50", "compact:100"]) == CompactShare(100)
    assert CompactShare(60).from_labels(["compact:50"]) == CompactShare(60)
    assert CompactShare.FAMILY.labels() == ["compact:50", "compact:100"]


def test_after_compacting_again_and_again_the_next_label_up_gives_more() -> None:
    assert CompactShare(25).more() == "compact:50"
    assert CompactShare(50).more() == "compact:100"
    assert CompactShare(60).more() == "compact:100"
    assert CompactShare(100).more() is None  # all of the window: none gives more


# --- the lock --------------------------------------------------------------------------------


def test_nobody_holds_the_lock_before_a_manager_takes_it(tmp_path: Path) -> None:
    assert ManagerLock(tmp_path / "manager.lock").holder() is None


def test_a_running_manager_holds_it_and_says_where_and_since_when(tmp_path: Path) -> None:
    path = tmp_path / ".agent-runs" / "manager.lock"
    manager = ManagerLock(path)

    assert manager.acquire(datetime(2026, 10, 12, 18, 2))
    try:
        assert ManagerLock(path).holder() == f"pid {os.getpid()}, in {ROOT}, since 2026-10-12 18:02"
        assert not ManagerLock(path).acquire(datetime(2026, 10, 12, 18, 3))  # a second one
    finally:
        manager.release()

    assert ManagerLock(path).holder() is None


def test_a_lock_left_by_a_manager_that_died_holds_nothing(tmp_path: Path) -> None:
    # The operating system lets go of a dead process's lock; the file alone means nothing.
    path = tmp_path / "manager.lock"
    path.write_text("pid 4242, since 2026-10-12 18:02", encoding="utf-8")

    assert ManagerLock(path).holder() is None


def test_a_session_s_watcher_holds_a_lock_of_its_own_naming_its_session(tmp_path: Path) -> None:
    # #597: a second session's watcher ends; `handoffs` in the first knows the watcher is its own.
    path = tmp_path / "watch.lock"
    mine = WatchLock(path, {SESSION: "9fec4b62"})

    assert mine.acquire(datetime(2026, 10, 18, 20, 34))
    try:
        held = WatchLock(path, {}).holder()
        assert held == f"pid {os.getpid()}, session 9fec4b62, in {ROOT}, since 2026-10-18 20:34"
        assert WatchLock(path, {SESSION: "9fec4b62"}).another() is None
        assert WatchLock(path, {SESSION: "0ther"}).another() == held
        assert WatchLock(path, {}).another() == held  # outside a session, none is one's own
    finally:
        mine.release()

    assert WatchLock(path, {}).another() is None


def test_a_wiki_run_holds_a_lock_of_its_own(tmp_path: Path) -> None:
    # #295: a second one in the checkout would start a second agent in the wiki's worktree.
    path = tmp_path / ".agent-runs" / "wiki.lock"
    first = WikiLock(path)

    assert first.acquire(datetime(2026, 11, 22, 6, 17))
    try:
        assert not WikiLock(path).acquire(datetime(2026, 11, 22, 6, 18))
        assert ManagerLock(tmp_path / ".agent-runs" / "manager.lock").holder() is None
    finally:
        first.release()

    assert WikiLock(path).holder() is None


def test_an_agent_s_browser_holds_the_graphics_card_s_lock(tmp_path: Path) -> None:
    # #323: two Chromes drawing on the one card spoil each other's frame times.
    path = tmp_path / ".agent-runs" / "gpu.lock"
    first = GpuLock(path)

    assert first.acquire(datetime(2026, 11, 28, 23, 5))
    try:
        assert not GpuLock(path).acquire(datetime(2026, 11, 28, 23, 6))
        assert GpuLock(path).holder() == f"pid {os.getpid()}, in {ROOT}, since 2026-11-28 23:05"
        assert ManagerLock(tmp_path / ".agent-runs" / "manager.lock").holder() is None
    finally:
        first.release()

    assert GpuLock(path).holder() is None


def test_a_child_is_stopped_with_what_it_started() -> None:
    process = subprocess.Popen(
        [sys.executable, "-c", "import time; time.sleep(60)"], **Child.options()
    )

    Child.stop(process)

    assert process.poll() is not None


# --- the locks in every worktree (#307) ------------------------------------------------------


def test_the_main_checkout_is_found_from_any_of_its_worktrees(worktrees: Worktrees) -> None:
    # A Claude app session's worktree and an agent's both belong to the main checkout.
    main = worktrees.checkout.resolve()

    for checkout in (worktrees.checkout, worktrees.app, worktrees.agent):
        assert main_checkout(root=checkout).resolve() == main


def test_the_locks_are_in_the_main_checkout_s_agent_runs() -> None:
    # This repository's, from whichever of its worktrees the tests run in: on CI, its clone.
    runs = main_checkout() / ".agent-runs"

    assert WatchLock(env={}).path == runs / "watch.lock"
    assert ManagerLock().path == runs / "manager.lock"
    assert WikiLock().path == runs / "wiki.lock"
    assert GpuLock().path == runs / "gpu.lock"


def test_a_watcher_in_one_worktree_ends_a_second_one_in_any_other(worktrees: Worktrees) -> None:
    # Two sessions as one login, each in a worktree of its own as the Claude app gives them,
    # would both start the same new issue (seen on 22 Nov 2026, 03:03 to 03:10).
    first = WatchLock(env={SESSION: "9fec4b62"}, checkout=worktrees.app)

    assert first.acquire(datetime(2026, 11, 22, 3, 3))
    try:
        for checkout in (worktrees.checkout, worktrees.agent):
            second = WatchLock(env={SESSION: "0ther"}, checkout=checkout)
            assert not second.acquire(datetime(2026, 11, 22, 3, 4))
            assert second.another() == (
                f"pid {os.getpid()}, session 9fec4b62, in {worktrees.app}, since 2026-11-22 03:03"
            )
    finally:
        first.release()

    assert WatchLock(env={}, checkout=worktrees.agent).holder() is None
    assert not (worktrees.app / ".agent-runs").exists()  # nothing in the worktree's own


def test_a_manager_or_a_wiki_run_in_one_worktree_holds_its_lock_in_every_other(
    worktrees: Worktrees,
) -> None:
    # The manager in the main checkout ends a session's watcher in a worktree; the wiki's
    # agent's worktree is the machine's, from whichever checkout the wiki run starts.
    manager = ManagerLock(checkout=worktrees.checkout)
    wiki = WikiLock(checkout=worktrees.agent)

    assert manager.acquire(datetime(2026, 11, 22, 3, 5)) and wiki.acquire(datetime(2026, 11, 22, 6))
    try:
        assert ManagerLock(checkout=worktrees.app).holder() == (
            f"pid {os.getpid()}, in {worktrees.checkout}, since 2026-11-22 03:05"
        )
        assert not ManagerLock(checkout=worktrees.agent).acquire(datetime(2026, 11, 22, 3, 6))
        assert not WikiLock(checkout=worktrees.checkout).acquire(datetime(2026, 11, 22, 6, 1))
    finally:
        manager.release()
        wiki.release()

    assert ManagerLock(checkout=worktrees.app).holder() is None
