"""scripts/devtools_mcp.py: Chrome DevTools for the agents, one at a time on the graphics card
(#323)."""

import json
import os
import sys
import threading
from collections.abc import Callable
from dataclasses import dataclass, field
from datetime import datetime
from pathlib import Path
from typing import Any

import pytest

from scripts.agents import ROOT, GpuLock
from scripts.devtools_mcp import DevTools, Relay, Server

pytestmark = pytest.mark.unit

NOW = datetime(2026, 11, 28, 23, 5)
Heard = Callable[[bytes], None]


def line(message: dict[str, Any]) -> bytes:
    return json.dumps(message).encode() + b"\n"


def call(number: int, tool: str = "take_screenshot") -> dict[str, Any]:
    return {"jsonrpc": "2.0", "id": number, "method": "tools/call", "params": {"name": tool}}


HELLO = {"jsonrpc": "2.0", "id": 0, "method": "initialize", "params": {"protocolVersion": "x"}}
READY = {"jsonrpc": "2.0", "method": "notifications/initialized"}


class FakeServer:
    """A stand-in for chrome-devtools-mcp: what it was sent, in order; it answers an
    initialize at once, as the real one does, and the test makes it say anything else."""

    def __init__(self, heard: Heard, ended: Callable[[Any], None]) -> None:
        self.heard = heard
        self.ended = ended
        self.sent: list[dict[str, Any]] = []
        self.stopped = False

    def send(self, data: bytes) -> None:
        message = json.loads(data)
        self.sent.append(message)
        if message.get("method") == "initialize":
            self.say({"jsonrpc": "2.0", "id": message["id"], "result": {"capabilities": {}}})

    def say(self, message: dict[str, Any]) -> None:
        self.heard(line(message))

    def answer(self, number: int) -> None:
        self.say({"jsonrpc": "2.0", "id": number, "result": {"content": []}})

    def stop(self) -> None:
        self.stopped = True


@dataclass
class Clock:
    """The relay's clock, which its sleeps move on; `during` runs at each sleep."""

    seconds: float = 0.0
    during: Callable[[], None] = lambda: None

    def __call__(self) -> float:
        return self.seconds

    def sleep(self, seconds: float) -> None:
        self.seconds += seconds
        self.during()


@dataclass
class Talk:
    """A relay between a stand-in Claude Code, who hears `said`, and stand-in servers, one for
    each time it started one, with the graphics card's lock in `tmp_path`."""

    tmp_path: Path
    clock: Clock = field(default_factory=Clock)
    servers: list[FakeServer] = field(default_factory=list)
    said: list[dict[str, Any]] = field(default_factory=list)

    def __post_init__(self) -> None:
        self.relay = Relay(
            self._start,
            GpuLock(self.lock_path),
            lambda data: self.said.append(json.loads(data)),
            clock=self.clock,
            sleep=self.clock.sleep,
            now=lambda: NOW,
        )

    @property
    def lock_path(self) -> Path:
        return self.tmp_path / ".agent-runs" / "gpu.lock"

    @property
    def server(self) -> FakeServer:
        return self.servers[-1]

    def started(self) -> Talk:
        """Claude Code has started the server, as it does every MCP server's."""
        self.relay.from_client(line(HELLO))
        self.relay.from_client(line(READY))
        return self

    def holder(self) -> str | None:
        return GpuLock(self.lock_path).holder()

    def _start(self, heard: Heard, ended: Callable[[Any], None]) -> FakeServer:
        self.servers.append(FakeServer(heard, ended))
        return self.server


def test_claude_code_and_the_server_talk_as_if_alone(tmp_path: Path) -> None:
    # Starting it and asking for its tools opens no Chrome: chrome-devtools-mcp starts one at
    # the first tool call, so nothing holds the graphics card yet.
    talk = Talk(tmp_path).started()
    talk.relay.from_client(line({"jsonrpc": "2.0", "id": 1, "method": "tools/list"}))

    assert [message.get("method") for message in talk.server.sent] == [
        "initialize",
        "notifications/initialized",
        "tools/list",
    ]
    assert talk.said == [{"jsonrpc": "2.0", "id": 0, "result": {"capabilities": {}}}]
    assert talk.holder() is None


def test_a_tool_call_takes_the_graphics_card_first(tmp_path: Path) -> None:
    talk = Talk(tmp_path).started()

    talk.relay.from_client(line(call(1, "new_page")))

    assert talk.server.sent[-1] == call(1, "new_page")
    assert talk.holder() == f"pid {os.getpid()}, in {ROOT}, since 2026-11-28 23:05"
    talk.server.answer(1)
    assert talk.said[-1]["id"] == 1  # Claude Code hears its answer


def test_a_call_waits_while_another_agent_s_browser_has_the_card(tmp_path: Path) -> None:
    # Its Chrome drawing too would spoil the other agent's frame times.
    talk = Talk(tmp_path).started()
    other = GpuLock(talk.lock_path, "pid 4242")
    assert other.acquire(datetime(2026, 11, 28, 23, 1))
    looks = []
    talk.clock.during = lambda: looks.append(1) if len(looks) < 2 else other.release()

    talk.relay.from_client(line(call(1)))

    assert talk.server.sent[-1] == call(1)
    assert talk.clock.seconds == 3 * Relay.LOOK
    assert talk.holder() is not None and talk.holder() != other.who


def test_a_call_that_waited_too_long_is_answered_with_whose_card_it_is(tmp_path: Path) -> None:
    talk = Talk(tmp_path).started()
    other = GpuLock(talk.lock_path, "pid 4242", checkout=Path("/srv/worktrees/313"))
    assert other.acquire(datetime(2026, 11, 28, 23, 1))
    try:
        talk.relay.from_client(line(call(1)))
    finally:
        other.release()

    answer = talk.said[-1]
    assert answer["id"] == 1 and answer["result"]["isError"]
    text = answer["result"]["content"][0]["text"]
    assert "pid 4242, in " in text and "since 2026-11-28 23:01" in text
    assert "10 minutes" in text
    assert talk.clock.seconds >= Relay.WAIT
    assert call(1) not in talk.server.sent  # its Chrome never started


def test_the_card_is_let_go_once_no_call_has_come_for_a_while(tmp_path: Path) -> None:
    talk = Talk(tmp_path).started()
    talk.relay.from_client(line(call(1)))
    talk.server.answer(1)

    talk.clock.seconds += Relay.IDLE - 1
    talk.relay.tick()
    assert not talk.server.stopped and talk.holder() is not None

    talk.clock.seconds += 1
    talk.relay.tick()
    assert talk.server.stopped  # which closes its Chrome
    assert talk.holder() is None


def test_a_call_still_running_keeps_the_card(tmp_path: Path) -> None:
    # A measure, a trace or a wait_for may run long: its Chrome is still drawing.
    talk = Talk(tmp_path).started()
    talk.relay.from_client(line(call(1, "evaluate_script")))

    talk.clock.seconds += 3 * Relay.IDLE
    talk.relay.tick()

    assert not talk.server.stopped and talk.holder() is not None


def test_a_cancelled_call_counts_as_answered(tmp_path: Path) -> None:
    talk = Talk(tmp_path).started()
    talk.relay.from_client(line(call(1, "wait_for")))
    cancel = {"jsonrpc": "2.0", "method": "notifications/cancelled", "params": {"requestId": 1}}
    talk.relay.from_client(line(cancel))

    talk.clock.seconds += Relay.IDLE
    talk.relay.tick()

    assert talk.server.sent[-1] == cancel
    assert talk.server.stopped and talk.holder() is None


def test_the_next_call_starts_the_browser_again_as_claude_code_started_it(tmp_path: Path) -> None:
    talk = Talk(tmp_path).started()
    talk.relay.from_client(line(call(1)))
    talk.server.answer(1)
    talk.clock.seconds += Relay.IDLE
    talk.relay.tick()
    heard = len(talk.said)

    talk.relay.from_client(line(call(2, "list_pages")))

    assert len(talk.servers) == 2
    again, ready, sent = talk.server.sent
    assert again == {**HELLO, "id": Relay.AGAIN}
    assert ready == READY
    assert sent == call(2, "list_pages")
    assert len(talk.said) == heard  # its answer to the initialize is the relay's own
    assert talk.holder() is not None


def test_a_server_that_ends_answers_its_calls_and_lets_the_card_go(tmp_path: Path) -> None:
    talk = Talk(tmp_path).started()
    talk.relay.from_client(line(call(1)))

    talk.server.ended(talk.server)

    answer = talk.said[-1]
    assert answer["id"] == 1 and answer["result"]["isError"]
    assert talk.holder() is None
    talk.relay.from_client(line(call(2)))
    assert len(talk.servers) == 2 and talk.server.sent[-1] == call(2)


def test_the_server_s_own_requests_and_their_answers_pass_through(tmp_path: Path) -> None:
    # It asks Claude Code for the folders it may write in (MCP's roots).
    talk = Talk(tmp_path).started()
    ask = {"jsonrpc": "2.0", "id": 0, "method": "roots/list"}
    talk.server.say(ask)
    roots = {"jsonrpc": "2.0", "id": 0, "result": {"roots": [{"uri": "file:///srv/worktrees/313"}]}}
    talk.relay.from_client(line(roots))

    assert talk.said[-1] == ask
    assert talk.server.sent[-1] == roots


def test_claude_code_gone_closes_the_browser_and_lets_the_card_go(tmp_path: Path) -> None:
    talk = Talk(tmp_path).started()
    talk.relay.from_client(line(call(1)))
    talk.server.answer(1)

    talk.relay.close()

    assert talk.server.stopped and talk.holder() is None


# --- the server itself -------------------------------------------------------------------------


def test_the_server_is_the_test_laptop_s_user_scope_entry() -> None:
    # Headless: a headed Chrome on AlexPC drew a frame a second once a window covered it; WebGL
    # on the Intel UHD through D3D11, at 59-60 frames a second on the 3D Icefall.
    command = DevTools("win32").command()

    assert command[: command.index("--allowedUrlPattern=http://localhost:*/*")] == [
        "cmd",
        "/c",
        "npx",
        "-y",
        "chrome-devtools-mcp@1.14.0",
        "--isolated",
        "--headless",
        "--viewport",
        "1920x1080",
        "--chromeArg=--use-angle=d3d11",
        "--chromeArg=--enable-gpu",
        "--chromeArg=--ignore-gpu-blocklist",
        "--no-usage-statistics",
        "--no-performance-crux",
    ]


def test_away_from_windows_npx_runs_itself_and_angle_picks_its_own_backend() -> None:
    command = DevTools("linux").command()

    assert command[:3] == ["npx", "-y", "chrome-devtools-mcp@1.14.0"]
    assert "--chromeArg=--use-angle=d3d11" not in command
    assert "--chromeArg=--enable-gpu" in command


def test_its_chrome_opens_this_machine_s_pages_alone() -> None:
    # The web an agent reads is the sites .claude/settings.json names; the game's dev server,
    # with its socket for reloading a page as its code changes, and its room server are on
    # this machine.
    pages = [arg for arg in DevTools("win32").command() if arg.startswith("--allowedUrlPattern")]

    assert pages == [
        "--allowedUrlPattern=http://localhost:*/*",
        "--allowedUrlPattern=http://127.0.0.1:*/*",
        "--allowedUrlPattern=ws://localhost:*/*",
        "--allowedUrlPattern=ws://127.0.0.1:*/*",
    ]


def test_the_server_runs_as_a_child_and_ends_when_its_input_closes(tmp_path: Path) -> None:
    # A stand-in that says back each line, as chrome-devtools-mcp ends at the end of its input.
    echo = "import sys\nfor line in sys.stdin.buffer:\n    sys.stdout.buffer.write(line)\n"
    heard: list[bytes] = []
    got = threading.Event()
    done = threading.Event()

    def hear(data: bytes) -> None:
        heard.append(data)
        got.set()

    server = Server([sys.executable, "-u", "-c", echo], tmp_path, hear, lambda server: done.set())
    server.send(line({"jsonrpc": "2.0", "id": 1, "method": "ping", "params": {"é": "ü"}}))

    assert got.wait(30)
    assert json.loads(heard[0]) == {
        "jsonrpc": "2.0",
        "id": 1,
        "method": "ping",
        "params": {"é": "ü"},
    }
    server.stop()
    assert done.wait(30)
