"""The traffic policeman's whistle: one long blast to stop a street, two short ones to call the
next.

A pea whistle sounds near 2.9 kHz. The pea rattles round its chamber some forty times a second and
covers the slot each time, which makes the trill, and the breath hisses through all of it. Nothing
here is a recording.

Run from godot/: python tools/people/whistle.py sounds/city (needs numpy, and ffmpeg on the path).
"""

import os
import subprocess
import sys
import wave

import numpy as np

RATE = 44100


def noise(rng, n, low, high):
    """Hiss between two frequencies, about one loud."""
    spectrum = np.fft.rfft(rng.standard_normal(n))
    f = np.fft.rfftfreq(n, 1 / RATE)
    spectrum *= 1 / (1 + (low / np.maximum(f, 1)) ** 6) / (1 + (f / high) ** 6)
    out = np.fft.irfft(spectrum, n)
    return out / out.std()


def blast(rng, seconds, hard):
    n = int(RATE * (seconds + 0.12))
    t = np.arange(n) / RATE
    # The breath: it comes up in a few hundredths of a second, sags a little and is cut off with the
    # tongue.
    breath = (
        np.clip(t / 0.028, 0, 1) ** 1.4
        * np.clip((seconds - t) / 0.045, 0, 1) ** 1.2
        * (1 - 0.13 * t / seconds)
    )
    breath *= 1 + 0.05 * noise(rng, n, 1, 9)
    # The pea: never quite even, and it needs a moment to get going.
    speed = (39 + 6 * hard) * np.clip(0.55 + t / 0.12, 0, 1) * (1 + 0.07 * noise(rng, n, 1, 14))
    turn = np.cumsum(speed) / RATE
    away = 0.5 + 0.5 * np.cos(2 * np.pi * turn)
    open_ = 1 - 0.78 * away**2.6 * np.clip(t / 0.05, 0, 1)
    pitch = (
        2890
        * (1 + 0.012 * hard)
        * (0.86 + 0.14 * np.clip(breath, 0, 1) ** 0.5)
        * (1 - 0.021 * away)
        * (1 + 0.0025 * noise(rng, n, 2, 40))
    )
    phase = 2 * np.pi * np.cumsum(pitch) / RATE
    tone = np.sin(phase) + 0.075 * np.sin(2 * phase + 0.6) + 0.040 * np.sin(3 * phase + 1.9)
    hiss = 0.20 * noise(rng, n, 2300, 4100) + 0.055 * noise(rng, n, 4500, 9500)
    return breath * open_ * (tone + hiss) + breath * 0.05 * noise(rng, n, 1800, 7000)


def street(rng, dry, tail):
    """The fronts round a junction send it back: a few slaps, then what is left between them."""
    n = len(dry) + int(RATE * tail)
    out = np.zeros(n)
    out[: len(dry)] = dry
    for after, loud in (
        (0.031, 0.17),
        (0.047, 0.13),
        (0.068, 0.12),
        (0.094, 0.08),
        (0.131, 0.06),
        (0.183, 0.035),
    ):
        k = int(RATE * after)
        # Walls take the top off.
        soft = np.convolve(dry, np.hanning(7) / np.hanning(7).sum(), "same")
        out[k : k + len(dry)] += loud * soft
    t = np.arange(int(RATE * tail)) / RATE
    room = noise(rng, len(t), 600, 4200) * np.exp(-t / 0.11) * np.clip(t / 0.03, 0, 1)
    size = 1 << int(np.ceil(np.log2(n + len(t))))
    late = np.fft.irfft(np.fft.rfft(dry, size) * np.fft.rfft(room, size), size)[:n]
    return out + 0.075 * late / max(np.abs(late).max(), 1e-9) * np.abs(dry).max()


def save(folder, name, sound):
    # Nothing under the whistle itself.
    f = np.fft.rfftfreq(len(sound), 1 / RATE)
    sound = np.fft.irfft(np.fft.rfft(sound) / (1 + (700 / np.maximum(f, 1)) ** 6), len(sound))
    sound = sound / np.abs(sound).max() * 0.82
    path = os.path.join(folder, name + ".wav")
    with wave.open(path, "wb") as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(RATE)
        out.writeframes((sound * 32767).astype("<i2").tobytes())
    subprocess.run(
        [
            "ffmpeg",
            "-y",
            "-loglevel",
            "error",
            "-i",
            path,
            "-c:a",
            "libvorbis",
            "-q:a",
            "5",
            "-bitexact",
            os.path.join(folder, name + ".ogg"),
        ],
        check=True,
    )
    os.remove(path)


if __name__ == "__main__":
    for nth in (1, 2):
        rng = np.random.default_rng(40 + nth)
        save(sys.argv[1], f"whistleStop{nth}", street(rng, blast(rng, 0.62 + 0.14 * nth, 1), 0.5))
        gap = np.zeros(int(RATE * 0.02))
        save(
            sys.argv[1],
            f"whistleGo{nth}",
            street(
                rng,
                np.concatenate([blast(rng, 0.15, 0.5), gap, blast(rng, 0.20 + 0.03 * nth, 0.7)]),
                0.4,
            ),
        )
