"""Render the original sound effects to the Unity Resources folder."""

import math
import wave
from pathlib import Path

import numpy as np


ROOT = Path(__file__).resolve().parents[1] / "Assets/TheVent/Resources/Vent"
RATE = 22050
RANDOM = np.random.default_rng(110127)


def write_clip(folder, name, samples, rate=RATE):
    folder.mkdir(parents=True, exist_ok=True)
    data = np.asarray(np.clip(samples, -1, 1) * 32767, dtype="<i2")
    with wave.open(str(folder / f"{name}.wav"), "wb") as file:
        file.setparams((1, 2, rate, len(data), "NONE", "not compressed"))
        file.writeframes(data.tobytes())


def smooth(samples, window):
    return np.convolve(samples, np.ones(window) / window, mode="same")


def time(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def tone(frequency, t):
    return np.sin(math.tau * frequency * t)


def noise(t, width):
    return smooth(RANDOM.standard_normal(len(t)), width)


def duct_encounters():
    dest = ROOT / "DuctLoops"
    t = time(4)
    random = np.random.default_rng(110127)
    # Circular convolution keeps the beds continuous at their loop points.
    for key, window, amplitude, interval in (("runoff", 8, .36, 1.5),
                                               ("purge", 26, .57, .5),
                                               ("watcher_scrape", 14, .64, .5)):
        raw = random.standard_normal(len(t))
        pad = window // 2
        filtered = smooth(np.pad(raw, (pad, pad), mode="wrap"), window)[pad:pad+len(t)]
        motion = (.52 + .37 * tone(interval, t)) if key != "watcher_scrape" else np.maximum(0, tone(interval, t) - .16) ** 2
        texture = filtered * motion
        if key == "purge":
            texture += (.048 * tone(55, t) + .024 * tone(110, t)) * motion
        if key == "watcher_scrape":
            texture += .043 * tone(170, t) * motion
        write_clip(dest, key, texture * amplitude)


def fixture_failure():
    rng = np.random.default_rng(3817)
    t = time(.16)
    buzz = tone(118, t) * .19 + np.sin(math.tau * (339 * t + 4_300 * t * t)) * .14
    buzz += (smooth(rng.standard_normal(len(t)), 4) * .42) * (.4 + .6 * tone(96, t) ** 2)
    write_clip(ROOT / "Foley", "fixture-surge", buzz * (t / .16) ** 1.7 * np.minimum(1, (.16 - t) * 100))
    t = time(.54)
    raw = rng.standard_normal(len(t))
    crack = (raw - smooth(raw, 9)) * .64 * np.exp(-t * 95)
    thud = tone(93, t) * .36 * np.exp(-t * 37)
    pieces = sum(tone(frequency, t) * .12 * np.exp(-np.maximum(0, t - at) * 76) * (t >= at)
                 for at, frequency in ((.031, 2049), (.060, 2653), (.083, 1531), (.123, 3127), (.197, 2441)))
    write_clip(ROOT / "Foley", "fixture-pop", np.tanh(crack + thud + pieces) * np.minimum(1, t * 2200))


def foley():
    duct_encounters()
    fixture_failure()
    dest = ROOT / "Foley"
    t = time(12)
    hum = tone(36, t) * .08 + tone(71.5, t) * .029 + tone(119.25, t) * .012
    air = noise(t, 32) * (.13 + tone(.25, t) * .035)
    feather = np.minimum(1, np.minimum(t, 12-t) * 5)
    write_clip(dest, "room", hum + air * feather)
    t = time(8)
    blower = (tone(55, t) + tone(110, t) * .52 + tone(440, t) * .12) * .11
    write_clip(dest, "fan", blower + noise(t, 12) * .26 * np.minimum(1, np.minimum(t, 8-t)*8))
    for i in range(5):
        t = time(.55 + i*.05)
        pat = noise(t, 5 + i*3) * np.exp(-t*(18-i))
        ring = (tone(116+i*25, t) + tone(348+i*18, t)*.43) * np.exp(-t*14)
        drag = noise(t, 16) * np.sin(np.pi*t/t[-1])**2
        write_clip(dest, f"crawl{i}", pat*.22 + ring*.10 + drag*.23)
    t = time(1.2)
    breath = noise(t, 13) * np.sin(np.pi*t/t[-1])**3
    write_clip(dest, "breath", breath*.32 + tone(61, t)*np.sin(np.pi*t/t[-1])**4*.016)
    for i in range(4):
        t = time(2.1 + i*.35)
        rumble = noise(t, 124) + tone(49+i*5, t)*.08
        scrape = noise(t, 6+i*9) * np.sin(np.pi*t/t[-1])**8
        write_clip(dest, f"metal{i}", (rumble*.9 + scrape*.56) * np.sin(np.pi*t/t[-1])**2)
    t = time(2.8)
    write_clip(dest, "outside", (noise(t, 220)*1.02 + tone(41, t)*.12) * np.sin(np.pi*t/t[-1])**3)
    t = time(3.15)
    approach = sum(np.exp(-np.abs(t-hit)*(18-hit*2)) for hit in (.2,.8,1.3,1.73,2.08,2.39,2.63))
    write_clip(dest, "approach", (noise(t, 14)*.55 + tone(61, t)*.12)*approach)
    t = time(1.5)
    attack = np.minimum(1, t*160)*np.exp(-t*4.2)
    screech = sum(np.sin(math.tau*(frequency*t + 137*t*t)) for frequency in (121, 196, 429, 623))
    write_clip(dest, "sting", np.tanh((screech*.14 + noise(t, 3)*.74) * attack))
    t = time(.95)
    write_clip(dest, "impact", (noise(t, 8)*.59 + tone(62, t)*.37) * np.minimum(1, t*120)*np.exp(-t*9))
    t = time(.4)
    write_clip(dest, "switch", (noise(t, 4)*.47 + tone(143, t)*.12)*np.exp(-t*25))


if __name__ == "__main__":
    foley()
