"""Run the hosted window probe and verify the X11 pointer is free after the process."""
import ctypes as c
import os
import re
import subprocess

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

renderer = ["--rendering-method", "gl_compatibility"]
if os.environ.get("VK_ICD_FILENAMES"):
    renderer = ["--rendering-method", "mobile", "--rendering-driver", "vulkan"]
print(f"CATCH RENDERER {renderer} real_time max_fps=30 seed=3840161319", flush=True)

child = subprocess.Popen(
    [
        "godot", "--path", ".", "--display-driver", "x11",
        *renderer, "--resolution", "640x360", "--audio-driver", "Dummy",
        "--max-fps", "30", "--script", "tools/check-own-catch-window.gd",
        "--", "--windowed", "--quality=low", "--scale=0.5", "--shadows=0", "--msaa=0", "--flat-ground", "--manual",
    ],
    stdout=subprocess.PIPE,
    stderr=subprocess.STDOUT,
    text=True,
    errors="replace",
)
assert child.stdout is not None
decoration = re.compile(r"\x1b\[[0-?]*[ -/]*[@-~]")
vsync_notice = (
    "Could not set V-Sync mode, as changing V-Sync mode is not "
    "supported by the graphics driver."
)
severity = re.compile(r"(?:^|[^\w])(?:(?:SCRIPT|SHADER)\s+)?ERROR\s*:", re.I)
unexpected = False
for line in child.stdout:
    plain = decoration.sub("", line).rstrip("\r\n")
    plain = "".join(character for character in plain if character.isprintable() or character.isspace())
    before, matched, after = " ".join(plain.split()).partition(vsync_notice)
    # Accept only the known complete sentence, with an optional severity label.
    if matched and re.fullmatch(r"[\W_]*(?:(?:ERROR|WARNING)[\W_]*)?", before, re.I) and re.fullmatch(r"[\W_]*", after):
        plain = "CATCH HOST NOTE: " + vsync_notice
    elif severity.search(plain):
        unexpected = True
    print(plain, flush=True)
if child.wait() != 0:
    raise SystemExit(f"Catch window exited {child.returncode}")
if unexpected:
    raise SystemExit("Catch replay emitted an unexpected Godot error")
if not pointer_is_free():
    raise SystemExit("X11 pointer still grabbed after the game exited")
print("CATCH EXIT 0 X11 POINTER RELEASED", flush=True)
