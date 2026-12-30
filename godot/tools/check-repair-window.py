"""Run the hosted window probe and verify the X11 pointer is free after the process."""
import ctypes as c
import re
import subprocess

ANSI_CSI = re.compile(r"\x1b\[[0-?]*[ -/]*[@-~]")
HOST_SEVERITY = re.compile(r"^(?:ERROR|WARNING)\s*:\s*", re.IGNORECASE)
GAME_ERROR = re.compile(
    r"(?:^|[\s:])(?:(?:SCRIPT|SHADER)\s+)?(?:FATAL(?:\s+ERROR)?|ERROR)\s*:",
    re.IGNORECASE,
)
V_SYNC_DIAGNOSTIC = (
    "Could not set V-Sync mode, as changing V-Sync mode "
    "is not supported by the graphics driver."
)

x11 = c.CDLL("libX11.so.6")
x11.XOpenDisplay.argtypes = [c.c_char_p]
x11.XOpenDisplay.restype = c.c_void_p
x11.XDefaultRootWindow.argtypes = [c.c_void_p]
x11.XDefaultRootWindow.restype = c.c_ulong
x11.XGrabPointer.argtypes = [
    c.c_void_p, c.c_ulong, c.c_int, c.c_uint, c.c_int,
    c.c_int, c.c_ulong, c.c_ulong, c.c_ulong,
]
x11.XUngrabPointer.argtypes = [c.c_void_p, c.c_ulong]
x11.XSync.argtypes = [c.c_void_p, c.c_int]
x11.XCloseDisplay.argtypes = [c.c_void_p]


def pointer_is_free():
    display = x11.XOpenDisplay(None)
    if not display:
        return False
    root = x11.XDefaultRootWindow(display)
    # Async modes, current time, no confinement. Release this probe's own grab.
    grabbed = x11.XGrabPointer(display, root, 0, 0, 1, 1, 0, 0, 0) == 0
    if grabbed:
        x11.XUngrabPointer(display, 0)
        x11.XSync(display, 0)
    x11.XCloseDisplay(display)
    return grabbed


if not pointer_is_free():
    raise SystemExit("X11 pointer already grabbed before the game")

game_error = False
with subprocess.Popen(
    [
        "godot", "--path", ".", "--display-driver", "x11",
        "--rendering-method", "gl_compatibility", "--resolution", "640x360", "--audio-driver", "Dummy",
        "--max-fps", "30", "--script", "tools/check-repair-window.gd",
    ],
    stdout=subprocess.PIPE,
    stderr=subprocess.STDOUT,
    text=True,
    encoding="utf-8",
    errors="replace",
) as child:
    assert child.stdout is not None
    for line in child.stdout:
        event = ANSI_CSI.sub("", line).rstrip("\n")
        canonical = " ".join("".join(
            char for char in event if char.isprintable() or char.isspace()
        ).split())
        if HOST_SEVERITY.sub("", canonical, count=1) == V_SYNC_DIAGNOSTIC:
            print("REPAIR HOST INFO " + V_SYNC_DIAGNOSTIC, flush=True)
            continue
        if GAME_ERROR.search(canonical) or V_SYNC_DIAGNOSTIC in canonical:
            game_error = True
        print(event, flush=True)
    child_exit = child.wait()

if child_exit != 0:
    raise SystemExit(f"Repair cue window exited {child_exit}")
if not pointer_is_free():
    raise SystemExit("X11 pointer still grabbed after the game exited")
if game_error:
    raise SystemExit("Repair cue window emitted an unexpected game diagnostic")
print("REPAIR EXIT 0 X11 POINTER RELEASED", flush=True)
