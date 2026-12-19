"""Run with python godot/tools/test_climb_launcher.py. Windows exercises the batch file."""

import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

launcher = Path(__file__).resolve().parents[1] / "run-climb-through.bat"
source = launcher.read_text()
command = next(line for line in source.splitlines() if line.startswith(r".\Everest.exe "))


def fixture(mode, args):
    folder = Path(args[-1].split("=", 1)[1])
    log = Path(args[args.index("--log-file") + 1])
    log.write_text(mode)
    if mode != "missing":
        (folder / "low-climb.json").write_text('{"reached":false}')
    if mode not in ("missing", "partial"):
        (folder / "low-climb.txt").write_text("" if mode == "empty" else "fixture")
    return 7 if mode == "failed" else 0


class Launcher(unittest.TestCase):
    def test_arguments(self):
        args = command.replace("%run%", "run-123").split()[1:]
        self.assertEqual(
            args,
            [
                "--log-file",
                "results-climb/run-123/engine.log",
                "--rendering-method",
                "mobile",
                "--",
                "--climb-through",
                "--quality=low",
                "--label=low",
                "--out=results-climb/run-123",
            ],
        )

    @unittest.skipUnless(os.name == "nt", "requires Windows cmd.exe")
    def test_runs(self):
        with tempfile.TemporaryDirectory(prefix="climb test ") as temp:
            root = Path(temp)
            # Replace only the game process and Explorer in a temporary launcher copy.
            stub = f'"{sys.executable}" "{Path(__file__).resolve()}" %fixture_mode%'
            batch = source.replace(r".\Everest.exe", stub).replace(
                'start "" "%out%"', "rem skip Explorer"
            )
            (root / launcher.name).write_text(batch)
            results = root / "results-climb"
            results.mkdir()
            for suffix in ("json", "txt"):
                (results / f"low-climb.{suffix}").write_text("stale")
            # Force every child to choose the same base name, even on slow machines.
            runs = {}
            for mode, code in [
                ("new", 0),
                ("missing", 1),
                ("partial", 1),
                ("empty", 1),
                ("failed", 7),
            ]:
                with self.subTest(mode=mode):
                    proc = subprocess.run(
                        ["cmd.exe", "/d", "/c", launcher.name],
                        cwd=root,
                        env=dict(os.environ, fixture_mode=mode, RANDOM="123"),
                        timeout=15,
                    )
                    self.assertEqual(proc.returncode, code)
                    (run,) = set(results.glob("run-*")) - runs.keys()
                    suffix = f"-{len(runs)}" if runs else ""
                    self.assertEqual(run.name, "run-123-123" + suffix)
                    runs[run] = mode
                    status = (run / "status.txt").read_text()
                    self.assertIn("Interrupted" if code else "Final results written", status)
                    for path, expected in runs.items():
                        self.assertEqual((path / "engine.log").read_text(), expected)
            self.assertEqual((results / "low-climb.json").read_text(), "stale")


if __name__ == "__main__":
    if len(sys.argv) > 2 and "--log-file" in sys.argv:
        sys.exit(fixture(sys.argv[1], sys.argv[2:]))
    unittest.main()
