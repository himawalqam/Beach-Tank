"""Generate original star landing assets, or verify their PCM headroom/body.

Run from repository root with `python .../audio-assets.py [--generate]`.
No external recordings, libraries, importer changes, or Unity calls are used.
"""
import math
from pathlib import Path
import random
import struct
import sys
import wave

ROOT = Path(__file__).resolve().parents[3]
RATE = 44100


def generate():
    for index, bell in enumerate((1046.5, 1318.5, 1568.0), 1):
        duration = .34 if index < 3 else .36
        rng = random.Random(3100 + index)
        samples = []
        filtered = 0.0
        for frame in range(round(duration * RATE)):
            t = frame / RATE
            # A fast falling low drum body supplies the weight at contact.
            phase = 2 * math.pi * (94 * t + 1.1 * (1 - math.exp(-t / .014)))
            body = .92 * math.sin(phase) * math.exp(-t / .080)
            body += .34 * math.sin(2 * math.pi * 62 * t) * math.exp(-t / .095)
            noise = rng.uniform(-1, 1)
            filtered += .18 * (noise - filtered)
            crack = (.42 * noise + .5 * filtered) * math.exp(-t / .012)
            # Short inharmonic upper partials read as a gold/metal seal.
            seal = sum(weight * math.sin(2 * math.pi * bell * ratio * t)
                       * math.exp(-t / decay)
                       for ratio, weight, decay in ((1, .25, .09),
                                                    (1.51, .13, .055),
                                                    (2.73, .09, .034)))
            attack = min(1, t / .0015)
            tail = min(1, (duration - t) / .018)
            samples.append(math.tanh((body + crack + seal) * 1.25) * attack * tail)
        scale = .86 / max(abs(value) for value in samples)
        pcm = [round(value * scale * 32767) for value in samples]
        pcm[0] = pcm[-1] = 0
        path = ROOT / f"Assets/Resources/BeachRatings/Star{index}.wav"
        with wave.open(str(path), "wb") as output:
            output.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
            output.writeframes(struct.pack(f"<{len(pcm)}h", *pcm))


def verify():
    failures = 0
    for index in range(1, 4):
        path = ROOT / f"Assets/Resources/BeachRatings/Star{index}.wav"
        with wave.open(str(path), "rb") as clip:
            assert clip.getsampwidth() == 2
            assert clip.getnchannels() == 1
            rate = clip.getframerate()
            pcm = struct.unpack(f"<{clip.getnframes()}h", clip.readframes(clip.getnframes()))
        samples = [value / 32768 for value in pcm]
        peak = max(abs(value) for value in samples)
        rms = math.sqrt(sum(value * value for value in samples) / len(samples))
        # One-pole low pass at 400Hz measures an actual low impact body.
        alpha = 1 - math.exp(-2 * math.pi * 400 / rate)
        low = 0
        low_energy = 0
        for value in samples:
            low += alpha * (value - low)
            low_energy += low * low
        bass = math.sqrt(low_energy / len(samples)) / rms
        checks = {
            "headroom and clear loudness": .75 <= peak <= .89,
            "sustained landing body": rms >= .17,
            "low thunk presence": bass >= .50,
            "finishes before next .38s landing": len(samples) / rate <= .37,
            "clean endpoints": pcm[0] == 0 and pcm[-1] == 0,
        }
        print(f"Star{index}: duration={len(samples)/rate:.3f}s "
              f"peak={20*math.log10(peak):.2f}dBFS "
              f"RMS={20*math.log10(rms):.2f}dBFS low400/RMS={bass:.3f}")
        for label, passed in checks.items():
            print(f"{'PASS' if passed else 'FAIL'} Star{index} {label}")
            failures += not passed
    return failures


if __name__ == "__main__":
    if "--generate" in sys.argv:
        generate()
    sys.exit(1 if verify() else 0)
