"""What is heard across the square at Boudhanath: steps on the stone some way off, cotton in the
wind, and people talking by the shops.

squareSteps: twenty people walk by, each with their own shoes, weight and pace. They are laid
together from the game's own footsteps (stone, brick, concrete), with the short echo between the
wall and the houses. clothWind: the climb's tent in the wind, without the thump of its stretched
nylon. Both come from CC0 recordings. squareTalk: one generated take, of which this only makes a
loop. sounds/city/CREDITS.md names them all. Every loop closes on itself: all that is done to it
here goes round its end.

Run from godot/: python tools/boudha/sounds.py sounds [the take of the talk]
(needs numpy, and ffmpeg on the path).
"""

import os
import subprocess
import sys
import wave

import numpy as np

RATE = 44100


def read(path, start=0.0, seconds=None):
    cut = ["-ss", str(start)] + (["-t", str(seconds)] if seconds else [])
    plain = ["-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"]
    ask = ["ffmpeg", "-v", "error", "-i", path, *cut, *plain]
    raw = subprocess.run(ask, check=True, capture_output=True).stdout
    return np.frombuffer(raw, "<f4").astype(float)


def band(sound, low, high, steep=2):
    """Keeps what lies between two frequencies, round the loop's end."""
    f = np.maximum(np.fft.rfftfreq(len(sound), 1 / RATE), 1e-3)
    gain = 1 / np.sqrt((1 + (low / f) ** (2 * steep)) * (1 + (f / high) ** (2 * steep)))
    return np.fft.irfft(np.fft.rfft(sound) * gain, len(sound))


def even(sound, seconds, much):
    """Brings loud and quiet moments nearer to each other."""
    n = len(sound)
    lag = np.minimum(np.arange(n), n - np.arange(n)) / RATE
    near = np.exp(-0.5 * (lag / seconds) ** 2)
    level = np.fft.irfft(np.fft.rfft(sound**2) * np.fft.rfft(near / near.sum()), n)
    return sound * (np.maximum(level, 1e-12) / np.mean(sound**2)) ** (-much / 2)


def tuned(take, pitch):
    n = int(len(take) / pitch)
    return np.interp(np.arange(n) * pitch, np.arange(len(take)), take)


def steps(folder, seconds=26.0):
    rng = np.random.default_rng(712)
    n = int(RATE * seconds)
    shoes = {
        kind: [read(os.path.join(folder, f"{kind}{i}.ogg")) for i in range(1, 7)]
        for kind in ("stone", "brick", "concrete")
    }
    out = np.zeros(n)
    # Somebody is always passing.
    turns = rng.permutation(20)
    for who in range(20):
        kind = ("stone", "brick", "stone", "concrete")[who % 4]
        # Heavier people walk slower and their steps sound lower.
        weight = rng.uniform(-1, 1)
        count = round(seconds * (1.78 - 0.16 * weight + rng.uniform(-0.05, 0.05)))
        near, wide = (turns[who] + rng.uniform()) * seconds / 20, rng.uniform(5, 10)
        left, right = rng.choice(6, 2, replace=False)
        begin = rng.uniform()
        one = np.zeros(n)
        for i in range(count):
            at = (i + begin + rng.normal(0, 0.035)) * seconds / count
            off = abs((at - near + seconds / 2) % seconds - seconds / 2)
            if off > wide:
                continue
            passing = np.cos(0.5 * np.pi * off / wide) ** 1.5
            # Mostly the same two feet, and now and then a step that sounds otherwise.
            foot = (left if i % 2 else right) if rng.random() < 0.6 else rng.integers(6)
            take = tuned(shoes[kind][foot], 1 - 0.09 * weight + rng.uniform(-0.03, 0.03))
            loud = passing * 10 ** (rng.normal(0, 1.6) / 20)
            np.add.at(one, (int(at * RATE) + np.arange(len(take))) % n, take * loud)
            if who % 3 == 1:
                # Slippers: the heel drags before the sole comes down.
                m = int(RATE * rng.uniform(0.09, 0.15))
                drag = rng.standard_normal(m) * np.sin(np.linspace(0, np.pi, m)) ** 2
                back = int((at - m / RATE * 0.9) * RATE)
                np.add.at(one, (back + np.arange(m)) % n, drag * loud * 0.035)
        far = rng.uniform(0, 1)
        out += band(one, 110, 4200 * 0.42**far, 1) * 10 ** (-9 * far / 20)
    # Stone sends it back from both sides, and a little hangs in the air.
    room = np.zeros(n)
    room[0] = 1
    for i, loud in enumerate((0.30, 0.22, 0.15, 0.10, 0.06), 1):
        room[int(RATE * (0.047 * i + 0.004 * (i % 2)))] += loud
    t = np.arange(int(RATE * 0.9)) / RATE
    hang = np.exp(-t / 0.16) * np.clip(t / 0.04, 0, 1)
    room[: len(t)] += 0.011 * rng.standard_normal(len(t)) * hang
    out = np.fft.irfft(np.fft.rfft(out) * np.fft.rfft(room), n)
    return even(out, 1.2, 0.5)


def cloth(path):
    # The loop as the camp plays it (Takes.cs).
    return even(band(read(path, 7.85, 14.0), 260, 3600), 0.35, 0.45)


def talk(path, seam=0.9):
    take = read(path)
    n = int(RATE * seam)
    turn = np.linspace(0, np.pi / 2, n)
    loop = take[: len(take) - n].copy()
    loop[:n] = loop[:n] * np.sin(turn) + take[len(take) - n :] * np.cos(turn)
    return even(band(loop, 150, 3200), 2.5, 0.4)


def save(folder, name, sound, loud):
    sound = sound * 10 ** (loud / 20) / np.sqrt(np.mean(sound**2))
    # What stands out furthest is rounded, not cut.
    high = np.maximum(np.abs(sound), 0.5)
    sound = np.where(high > 0.5, np.sign(sound) * (1 - 0.25 / high), sound)
    path = os.path.join(folder, name + ".wav")
    with wave.open(path, "wb") as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(RATE)
        out.writeframes((sound * 32767).astype("<i2").tobytes())
    to = os.path.join(folder, name + ".ogg")
    encode = ["-c:a", "libvorbis", "-q:a", "3", "-bitexact", to]
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", path, *encode], check=True)
    os.remove(path)


if __name__ == "__main__":
    city = os.path.join(sys.argv[1], "city")
    save(city, "squareSteps", steps(city), -24)
    save(city, "clothWind", cloth(os.path.join(sys.argv[1], "camp.mp3")), -24)
    if len(sys.argv) > 2:
        save(city, "squareTalk", talk(sys.argv[2]), -24)
