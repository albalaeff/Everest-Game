"""Chrome DevTools for the agent manager's agents (#323): the browser an agent looks at the game
in and measures the 3D picture's frame times with, one agent at a time on the graphics card.

    uv run --quiet python scripts/devtools_mcp.py    an MCP server on stdin and stdout, as
                                                     .claude/agent-mcp.json starts it for an
                                                     agent (scripts/agent_manager.py)

It runs chrome-devtools-mcp as its child (`DevTools`, `Server`): the version and flags of the
user-scope entry on the test laptop, a headless Chrome on the graphics card, let onto this
machine's pages alone. It passes the MCP messages between that and Claude Code as they came
(`Relay`). A frame's time means something only while no other Chrome draws on the card, and an
agent's page draws whether it measures or not; so before it passes on a tool call it holds the
card's lock (`GpuLock`, in the main checkout's .agent-runs/, the same from every worktree),
waiting while another agent's browser holds it, and once no call has come for a while it
closes the server, which closes its Chrome, and lets go. The next call starts them again.

`scripts/frame-times.js` is the measure an agent runs in the page (README → The game in 3D).
"""

import json
import subprocess
import sys
import threading
import time
from collections.abc import Callable, Sequence
from dataclasses import dataclass
from datetime import datetime
from pathlib import Path
from typing import IO, Any, ClassVar, Protocol

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))  # run as Claude Code's MCP server, it still finds scripts

from scripts.agents import Child, GpuLock  # noqa: E402

Heard = Callable[[bytes], None]


@dataclass(frozen=True, slots=True)
class DevTools:
    """chrome-devtools-mcp as an agent's browser: the user-scope entry's on the test laptop
    (README → Agents). Headless: a headed Chrome there drew a frame a second once a window
    covered it. 1920×1080, WebGL on the graphics card, through D3D11 on Windows, where it put
    the 3D Icefall on the Intel UHD at 59-60 frames a second; elsewhere ANGLE picks its own.
    Its Chrome opens this machine's pages alone, the game's dev server and its room server:
    an agent's web is the sites .claude/settings.json names."""

    platform: str = sys.platform

    PACKAGE: ClassVar[str] = "chrome-devtools-mcp@1.14.0"
    FLAGS: ClassVar[tuple[str, ...]] = (
        "--isolated",
        "--headless",
        "--viewport",
        "1920x1080",
        "--chromeArg=--use-angle=d3d11",
        "--chromeArg=--enable-gpu",
        "--chromeArg=--ignore-gpu-blocklist",
        "--no-usage-statistics",
        "--no-performance-crux",
    )
    D3D11: ClassVar[str] = "--chromeArg=--use-angle=d3d11"  # Windows's alone
    # The pages, and the dev server's socket for reloading them as their code changes.
    PAGES: ClassVar[tuple[str, ...]] = tuple(
        f"{scheme}://{host}:*/*" for scheme in ("http", "ws") for host in ("localhost", "127.0.0.1")
    )

    def command(self) -> list[str]:
        windows = self.platform == "win32"
        npx = ["cmd", "/c", "npx"] if windows else ["npx"]  # npx is a .cmd on Windows
        flags = [flag for flag in self.FLAGS if windows or flag != self.D3D11]
        pages = [f"--allowedUrlPattern={page}" for page in self.PAGES]
        return [*npx, "-y", self.PACKAGE, *flags, *pages]


class Browser(Protocol):
    """What the relay needs of the server it runs: a line sent, and its end."""

    def send(self, data: bytes) -> None: ...

    def stop(self) -> None: ...


class Server:
    """chrome-devtools-mcp running, the relay's child: it's sent lines, and a thread of its own
    hands on each line it says (`heard`), then that it ended (`ended`)."""

    STOP: ClassVar[float] = 10  # seconds to close its Chrome and end once its input closes

    def __init__(
        self, command: Sequence[str], cwd: Path, heard: Heard, ended: Callable[[Server], None]
    ) -> None:
        self._process = subprocess.Popen(
            list(command),
            cwd=cwd,
            stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,  # its log goes to stderr, Claude Code's for the server
            **Child.options(),
        )
        threading.Thread(target=self._listen, args=(heard, ended), daemon=True).start()

    def send(self, data: bytes) -> None:
        stdin = self._process.stdin
        if stdin is None:
            return
        try:
            stdin.write(data)
            stdin.flush()
        except OSError, ValueError:  # it ended: its thread says so
            pass

    def stop(self) -> None:
        """Its input closed, as Claude Code ends a server: it closes its Chrome, and ends."""
        try:
            if self._process.stdin is not None:
                self._process.stdin.close()
            self._process.wait(timeout=self.STOP)
        except OSError, subprocess.TimeoutExpired:
            Child.stop(self._process)

    def _listen(self, heard: Heard, ended: Callable[[Server], None]) -> None:
        if self._process.stdout is not None:
            for data in self._process.stdout:
                heard(data)
        ended(self)


class Relay:
    """Between Claude Code and the server: every message passes as it came, a tool call once
    this browser holds the graphics card (`GpuLock`), which it lets go `IDLE` after the last
    call was answered, closing the server and its Chrome; the next call starts the server
    again, told what Claude Code told the first."""

    IDLE: ClassVar[float] = 5 * 60  # seconds without a call before its Chrome closes
    # Seconds a tool call waits for the card; Claude Code gives a stdio server's call 30
    # minutes without a word before it gives up on it.
    WAIT: ClassVar[float] = 10 * 60
    LOOK: ClassVar[float] = 2  # seconds between looks at the lock, and at the time since a call
    AGAIN: ClassVar[str] = "devtools-mcp-again"  # the initialize's id, for a server started again
    READY: ClassVar[float] = 60  # seconds a server started again has to answer it
    ENDED: ClassVar[str] = (
        "The browser's server ended, and its Chrome with it. The next call starts them again,"
        " with one blank page: `list_pages`, then `navigate_page` to the game."
    )

    def __init__(
        self,
        start: Callable[[Heard, Callable[[Any], None]], Browser],
        lock: GpuLock,
        write: Heard,
        clock: Callable[[], float] = time.monotonic,
        sleep: Callable[[float], None] = time.sleep,
        now: Callable[[], datetime] = datetime.now,
    ) -> None:
        self._start = start
        self._lock = lock
        self._out = write
        self._clock = clock
        self._sleep = sleep
        self._now = now
        # The thread that reads Claude Code, the server's that reads it, and the one that
        # looks at the time all come through here; a server answering at once (a stand-in's)
        # comes back in on the same thread.
        self._state = threading.RLock()
        self._writing = threading.Lock()
        self._server: Browser | None = None
        self._held = False
        self._calls: set[Any] = set()  # the ids of the calls sent, not answered yet
        self._last = clock()
        self._hello: dict[str, Any] | None = None  # Claude Code's initialize
        self._ready: bytes | None = None  # and its notification that it's initialized
        self._again = threading.Event()

    def run(self, stdin: IO[bytes]) -> None:
        """Until Claude Code closes its end."""
        done = threading.Event()

        def watch() -> None:
            while not done.wait(self.LOOK):
                self.tick()

        threading.Thread(target=watch, daemon=True).start()
        try:
            for data in stdin:
                self.from_client(data)
        finally:
            done.set()
            self.close()

    def from_client(self, data: bytes) -> None:
        message = self._message(data)
        method = message.get("method")
        if method == "tools/call":
            self._call(message, data)
            return
        with self._state:
            server = self._running()
            if method == "initialize":
                self._hello = message
            elif method == "notifications/initialized":
                self._ready = data
            elif method == "notifications/cancelled":
                params = message.get("params")
                self._calls.discard(params.get("requestId") if isinstance(params, dict) else None)
            server.send(data)

    def from_server(self, data: bytes) -> None:
        message = self._message(data)
        if "id" in message and "method" not in message:  # an answer
            if message["id"] == self.AGAIN:  # to the initialize it sent a server again
                self._again.set()
                return
            with self._state:
                if message["id"] in self._calls:
                    self._calls.discard(message["id"])
                    self._last = self._clock()
        self._write(data)

    def ended(self, server: Browser) -> None:
        """The server ended by itself: Claude Code hears that its calls failed."""
        with self._state:
            if server is not self._server:  # one it stopped
                return
            self._server = None
            calls, self._calls = self._calls, set()
            self._let_go()
        for number in calls:
            self._write(self._failed(number, self.ENDED))

    def tick(self) -> None:
        """Once no call has come for `IDLE`: the server closes, its Chrome too, and lets go."""
        with self._state:
            if not self._held or self._calls or self._clock() - self._last < self.IDLE:
                return
            self._close()

    def close(self) -> None:
        """Claude Code has gone."""
        with self._state:
            self._close()

    def _call(self, message: dict[str, Any], data: bytes) -> None:
        began = self._clock()
        while True:
            with self._state:
                if self._held or self._lock.acquire(self._now()):
                    self._held = True
                    self._calls.add(message.get("id"))
                    self._last = self._clock()
                    self._running().send(data)
                    return
            if self._clock() - began >= self.WAIT:
                break
            self._sleep(self.LOOK)
        holder = self._lock.holder()
        whose = f" ({holder})" if holder else ""
        minutes = round(self.WAIT / 60)
        self._write(
            self._failed(
                message.get("id"),
                f"No browser for {minutes} minutes: another agent's has the graphics card"
                f"{whose}, and two Chromes drawing at once spoil each other's frame times. "
                "Go on with other work, and try the browser again later.",
            )
        )

    def _running(self) -> Browser:
        """The server, started first if it isn't running; one started again is told what
        Claude Code told the first, and its answer is kept from Claude Code."""
        if self._server is None:
            self._server = self._start(self.from_server, self.ended)
            if self._hello is not None:
                self._again.clear()
                self._server.send(self._line({**self._hello, "id": self.AGAIN}))
                self._again.wait(self.READY)
                if self._ready is not None:
                    self._server.send(self._ready)
        return self._server

    def _close(self) -> None:
        server, self._server = self._server, None
        if server is not None:
            server.stop()
        self._let_go()

    def _let_go(self) -> None:
        if self._held:
            self._lock.release()
            self._held = False

    def _write(self, data: bytes) -> None:
        with self._writing:
            self._out(data if data.endswith(b"\n") else data + b"\n")

    def _failed(self, number: Any, text: str) -> bytes:
        """A call's answer that it failed, which the agent reads as the tool's."""
        result = {"content": [{"type": "text", "text": text}], "isError": True}
        return self._line({"jsonrpc": "2.0", "id": number, "result": result})

    @staticmethod
    def _message(data: bytes) -> dict[str, Any]:
        try:
            message = json.loads(data)
        except ValueError:
            return {}
        return message if isinstance(message, dict) else {}

    @staticmethod
    def _line(message: dict[str, Any]) -> bytes:
        return json.dumps(message, ensure_ascii=False, separators=(",", ":")).encode() + b"\n"


def main() -> None:
    """The server for the agent in this folder, its worktree (Claude Code's working folder)."""
    checkout = Path.cwd()
    devtools = DevTools()
    out = sys.stdout.buffer

    def write(data: bytes) -> None:
        out.write(data)
        out.flush()

    def start(heard: Heard, ended: Callable[[Any], None]) -> Browser:
        return Server(devtools.command(), checkout, heard, ended)

    Relay(start, GpuLock(checkout=checkout), write).run(sys.stdin.buffer)


if __name__ == "__main__":
    main()
