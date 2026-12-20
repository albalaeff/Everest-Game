"""Linux, after Godot .NET import and build. Run with python3 godot/tools/test_startup.py."""

import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[1]
FLAG = "EVEREST_STARTUP_TRACE"
PIPELINES = "EVEREST_STARTUP_PIPELINES"


@unittest.skipUnless(sys.platform == "linux", "uses disposable XDG profiles")
class Startup(unittest.TestCase):
    def launch(self, home, flag, *arguments, phase=None, pipelines=False):
        env = dict(os.environ, XDG_DATA_HOME=str(home))
        env.pop(FLAG, None)
        env.pop(PIPELINES, None)
        if flag is not None:
            env[FLAG] = flag
        if pipelines:
            env[PIPELINES] = "1"
        if phase:
            env["EVEREST_SAVE_CONTINUE_TEST"] = f"en:{phase}"
        log = home / f"{flag}-{phase}.log"
        subprocess.run(
            ["godot", "--headless", "--log-file", str(log), *arguments],
            env=env,
            cwd=PROJECT,
            check=True,
            timeout=180,
        )
        lines = log.read_text().splitlines()
        self.assertTrue(any("the Icefall laid out" in line for line in lines))
        rows = [
            dict(word.split("=") for word in s.split()[1:])
            for s in lines
            if s.startswith("EverestStartup ")
        ]
        if flag != "1":
            self.assertFalse(rows)
            return
        self.assertLessEqual(len(rows), 48)
        self.assertEqual(rows[0]["phase"], "main.enter")
        self.assertEqual(rows[0]["native_present"], "unavailable")
        self.assertEqual(rows[0]["driver_submit"], "unavailable")
        self.assertEqual(rows[0]["process_start"], "unavailable")
        self.assertGreater(int(rows[0]["counter_hz"]), 0)
        windows = {}
        last = counter = 0
        for row in rows:
            now = int(row["engine_us"])
            self.assertGreaterEqual(now, last)
            self.assertGreaterEqual(int(row["counter"]), counter)
            phases = windows.setdefault((row["window"], row["scope"]), {})
            self.assertEqual(int(row["gap_us"]), now - last if phases else 0)
            self.assertNotIn(row["phase"], phases)
            phases[row["phase"]] = row
            last, counter = now, int(row["counter"])
        for phases in windows.values():
            self.assertEqual(phases["draw.unavailable"]["reason"], "headless")
            # Even explicit dummy draw signals must never produce pipeline measurements.
            self.assertFalse(any(p.startswith("pipeline.") for p in phases))
            # A stall can exceed the climb-through time limit on the very first frame.
            processes = [p for p in phases if p.startswith("process.")]
            expected = ["process.1", "process.2", "process.3"]
            if "mode.climb_through" in phases:
                expected = expected[: len(processes)]
            self.assertEqual(processes, expected)
            self.assertLess(
                list(phases).index("climb.setup.begin"), list(phases).index("climb.setup.end")
            )
        return windows

    def test_climb_through(self):
        with tempfile.TemporaryDirectory() as temp:
            home = Path(temp)
            args = [
                "--",
                "--climb-through",
                "--quality=medium",
                "--seed=1179280607",
                "--along=318.3",
                "--pictures=0",
                "--minutes=0.1",
                f"--out={home}",
            ]
            for flag in (None, "0"):
                self.launch(home, flag, "--quit-after", "6", *args)
            self.launch(home, None, "--quit-after", "6", *args, pipelines=True)
            windows = self.launch(home, "1", *args)
            self.assertEqual(list(windows), [("0", "launch")])
            phases = windows["0", "launch"]
            order = [
                "main.enter",
                "main.ready.begin",
                "mode.climb_through",
                "level.begin",
                "level.end",
                "climb.setup.begin",
                "climb.setup.end",
                "placement.end",
                "through.clock",
                "main.ready.end",
                "main.deferred",
                "process.1",
                "through.first_process",
                "through.first_counted",
            ]
            self.assertEqual([p for p in phases if p in order], order)
            origin = int(phases["through.clock"]["origin_us"])
            first = int(phases["through.first_process"]["sample_us"])
            counted = int(phases["through.first_counted"]["sample_us"])
            self.assertLessEqual(origin, first)
            self.assertLessEqual(first, counted)
            self.assertGreaterEqual(counted - origin, 5_000_000)
            interval = float(phases["through.first_counted"]["interval_ms"])
            report = json.loads((home / "climb.json").read_text())
            self.assertLessEqual(interval, report["whole"]["worst"] + 0.01)
            self.assertEqual(report["from"], 318.3)
            self.assertFalse(any(p.startswith("frame_") for p in phases))
            self.assertFalse(list(home.rglob("solo.json")))

    def test_menu(self):
        with tempfile.TemporaryDirectory() as temp:
            home = Path(temp)
            (home / "save-continue.fixture").touch()
            args = ["--fixed-fps", "60", "--script"]
            windows = self.launch(
                home, "1", *args, "tools/check-startup.gd", phase="start", pipelines=True
            )
            self.assertEqual(list(windows), [("0", "launch"), ("1", "new_game"), ("2", "return")])
            resumed = self.launch(home, "1", *args, "tools/check-startup.gd", phase="continue")
            self.assertEqual(list(resumed), [("0", "launch"), ("1", "continue")])
            self.assertEqual(
                [p for p in windows["0", "launch"] if p.startswith("frame_")],
                ["frame_pre_draw.1", "frame_post_draw.1", "frame_pre_draw.2", "frame_post_draw.2"],
            )


if __name__ == "__main__":
    unittest.main()
