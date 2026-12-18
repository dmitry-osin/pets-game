"""Rebuild Leaf's 23 game cues from the selected voice D and local Base takes."""
from pathlib import Path

import numpy as np
from scipy import signal
import soundfile as sf

RATE = 24000
OUTPUT_RATE = 48000
ROOT = Path(__file__).resolve().parent
OUT = ROOT.parents[2] / "game/audio/voice"


def take(name, start, end, fade_out=.041):
    # Source positions in hundredths of a second. Keep the audition pitch and speed.
    x, sr = sf.read(ROOT / (name + ".wav"))
    assert sr == RATE and 0 <= start < end <= len(x) // 240
    x = x[240*start:240*end]
    highpass = signal.butter(2, 95, fs=RATE, btype="highpass", output="sos")
    x = signal.sosfilt(highpass, x)
    t = np.arange(len(x)) / RATE
    fade = np.minimum(1, np.minimum(t/.014, t[::-1]/fade_out))
    return x * np.sin(.5*np.pi*fade)**2


def sniff(first, second):
    # Two distinct breaths, with their onsets aligned to the nose animation.
    lowpass = signal.butter(2, 3600, fs=RATE, output="sos")

    def breath(x):
        x = signal.sosfilt(lowpass, x) * np.hanning(len(x))
        return x / np.std(x)

    a, b = breath(first), breath(second)
    return np.r_[a, np.zeros(round(.28*RATE)-len(a)), .85*b]


def purr(x, pulse):
    t = np.arange(len(x)) / RATE
    phase = 2*np.pi*pulse*t + .35*np.sin(21*t)
    return x*(.89+.11*np.sin(phase))


def loudest_window(x):
    # BS.1770 K weighting at 48 kHz, loudest 400 ms including short cues.
    y = signal.lfilter([1.53512485958697, -2.69169618940638, 1.19839281085285],
                       [1, -1.69065929318241, .73248077421585], x)
    y = signal.lfilter([1, -2, 1], [1, -1.99004745483398, .99007225036621], y)
    window = round(.4 * OUTPUT_RATE)
    energy = np.cumsum(np.pad(y*y, window))
    return 10*np.log10(np.max(energy[window:] - energy[:-window])/window) - .691


def save(name, x, target):
    x = signal.resample_poly(x, OUTPUT_RATE, RATE, window=("kaiser", 10))
    assert np.isfinite(x).all() and np.max(abs(x)) > 0, name
    # One constant gain per clip. Keep room for sounds on the other buses.
    gain = min(10**((target-loudest_window(x))/20), .28/np.max(abs(x)))
    x *= gain
    sf.write(OUT / (name+".wav"), x, OUTPUT_RATE, subtype="PCM_16")
    print(name, "%.2fs  peak %.1f  momentary %.1f" % (
        len(x)/OUTPUT_RATE, 20*np.log10(abs(x).max()), loudest_window(x)))


def render():
    OUT.mkdir(exist_ok=True, parents=True)
    save("hello_1", take("D8", 0, 122), -24)
    save("hello_2", take("L8", 60, 193), -24)
    save("question_1", take("D8", 161, 217), -26)
    save("question_2", take("L1", 165, 235), -26)
    save("surprise_1", take("D8", 268, 341), -25)
    save("surprise_2", take("L9", 45, 103), -25)
    save("sniff_1", sniff(take("D8", 718, 738), take("L2", 123, 143)), -35)
    save("sniff_2", sniff(take("L5", 29, 49), take("L1", 21, 41)), -35)
    save("snuffle_1", purr(take("L4", 28, 57), 30), -28)
    save("snuffle_2", purr(take("L4", 210, 254), 23), -28)
    save("sneeze_1", take("D8", 456, 524, .128), -25)
    save("sneeze_2", take("L5", 218, 286, .120), -25)
    save("purr_1", purr(take("L6", 63, 173), 25), -27)
    save("purr_2", purr(take("L6", 204, 311), 27), -27)
    save("laugh_1", take("D8", 352, 420), -24)
    save("laugh_2", take("L2", 28, 117), -24)
    save("laugh_3", take("L8", 409, 483), -24)
    save("invite_1", take("L9", 209, 303), -24)
    save("invite_2", np.r_[take("L9", 120, 179), take("L3", 180, 261)], -24)
    save("apple_1", take("D8", 581, 663), -25)
    save("apple_2", take("L8", 512, 618), -25)
    save("exhale_1", take("D8", 745, 901), -27)
    save("exhale_2", take("L5", 444, 552), -27)


if __name__ == "__main__":
    render()
