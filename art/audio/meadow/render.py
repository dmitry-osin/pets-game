"""Render original meadow sounds for Pets. Run with NumPy, SciPy and SoundFile."""
from pathlib import Path

import numpy as np
from scipy import signal
import soundfile as sf

GAME = Path(__file__).resolve().parents[3] / "game"
RATE = 48000
rng = np.random.default_rng(251218)
TAU = np.pi * 2


def time(seconds):
    return np.arange(round(seconds * RATE)) / RATE


def sine(freq, t):
    return np.sin(TAU * freq * t)


def sweep(freq):
    return np.sin(TAU * np.cumsum(freq) / RATE)


def noise(t, low, high):
    sos = signal.butter(2, [low, high], btype="bandpass", fs=RATE, output="sos")
    x = signal.sosfilt(sos, rng.normal(size=t.size))
    return x / np.std(x)


def note(t, freq, decay, attack=.002):
    return sine(freq, t) * (1 - np.exp(-t/attack)) * np.exp(-t/decay)


def add(track, start, x):
    i = round(start * RATE)
    n = min(len(track)-i, len(x))
    track[i:i+n] += x[:n]


def write(name, x, peak, loop=False):
    if loop:
        # Overlap the end with the beginning at equal power. Endpoints are consecutive samples.
        n = min(RATE, len(x)//4)
        a = np.linspace(0, np.pi/2, n)
        x[:n] = x[-n:]*np.cos(a) + x[:n]*np.sin(a)
        x = x[:-n]
    else:
        t = time(len(x)/RATE)
        x *= np.minimum(1, t/.002) * np.minimum(1, t[::-1]/.032)**2
    assert np.isfinite(x).all() and np.max(np.abs(x)) > 0
    x *= 10**(peak/20) / np.max(np.abs(x))
    path = GAME / (name + ".wav")
    path.parent.mkdir(parents=True, exist_ok=True)
    sf.write(path, x, RATE, subtype="PCM_16")


def patter(length, count, band, decay, spread):
    # A cluster of damped, irregular fibres or tiny cracks.
    x = time(length) * 0
    for _ in range(count):
        duration = decay * rng.uniform(.6, 1.35)
        t = time(5*duration)
        grain = noise(t, *band)*np.exp(-t/duration)*(1-np.exp(-t/.001))
        add(x, rng.uniform(.003, spread), rng.uniform(.25, 1)*grain)
    return x


def droplets(length, count, low, high):
    x = time(length)*0
    t = time(.12)
    for start in np.sort(rng.uniform(0, length-.08, count)):
        hz = rng.uniform(low, high)
        bubble = sweep(hz*(1+.17*(1-np.exp(-70*t))))
        add(x, start, bubble*note_envelope(t, .011)*rng.uniform(.3, 1))
    return x


def note_envelope(t, decay):
    return (1-np.exp(-t/.004))*np.exp(-t/decay)


def textures():
    t = time(.22)
    step = noise(t, 230, 890)*note_envelope(t, .026)
    step += .18*noise(t, 1100, 3900)*note_envelope(t, .041)
    write("audio/effects/paw", step + note(t, 172, .047), -23)
    t = time(.36)
    flick = sweep(670 + 420*np.sin(t*21))*note_envelope(t, .058)
    write("audio/effects/antenna", flick + .32*note(t, 1460, .057), -22)
    fall = noise(t, 100, 440)*note_envelope(t, .07)
    fall += .28*patter(.36, 24, (600, 3600), .026, .13)
    write("audio/effects/land", fall + note(t, 106, .083), -13)
    leaf = patter(.53, 74, (450, 3200), .025, .32)
    leaf += .3*patter(.53, 60, (2000, 6200), .021, .24)
    write("meadow/rustle", leaf, -11)
    write("audio/effects/brush", patter(.31, 32, (450, 2900), .022, .18), -21)
    petals = droplets(.43, 4, 810, 1500) + .17*patter(.43, 14, (600, 3400), .018, .19)
    write("audio/effects/dew", petals, -17)


def food():
    t = time(.32)
    crack = patter(.32, 16, (1060, 6200), .005, .045)
    add(crack, .053, patter(.22, 21, (830, 5100), .005, .034))
    add(crack, .12, .48*patter(.16, 24, (510, 4300), .008, .11))
    crack += .32*patter(.32, 23, (180, 1220), .021, .14)
    write("audio/effects/crunch", crack + .52*note(t, 221, .036), -11)
    chew = patter(.21, 22, (240, 1710), .012, .08) + droplets(.21, 4, 265, 530)
    write("audio/effects/chew", chew, -18)
    t = time(.39)
    throat = sweep(156+123*np.exp(-((t-.147)/.016)**2))
    swallow = (.64*throat+.18*noise(t, 130, 830))*np.exp(-((t-.152)/.034)**2)
    add(swallow, .056, droplets(.13, 5, 360, 810))
    add(swallow, .194, .56*droplets(.16, 5, 300, 540))
    write("audio/effects/sip", swallow, -15)
    t = time(.55)
    slosh = noise(t, 280, 1420) * np.sin(np.pi*t/.55)**2
    write("audio/effects/slosh", .35*slosh+droplets(.55, 42, 460, 1620), -19)
    t = time(2)
    stream = .34*noise(t, 340, 2160) + droplets(2, 310, 465, 2120)
    write("audio/effects/fill", stream * np.sin(np.pi*t/2)**.55, -17)


def magic():
    for cue, pitches in [("spark", [1180, 1770]), ("refill", [660, 990, 1320, 1980])]:
        x = time(.52+len(pitches)*.083)*0
        t = time(.52)
        for i, freq in enumerate(pitches):
            glint = note(t, freq, .115, .012) + .22*note(t, 2.01*freq, .056)
            add(x, i*.083, glint / (1 + i*.27))
        write("audio/effects/"+cue, x, -21)


def ball():
    t = time(.34)
    for cue, base in [("bounce", 139), ("impact", 196)]:
        rubber = sweep(base + 173*np.exp(-t/.023))*note_envelope(t, .056)
        rubber += .26*note(t, base*2.39, .041)
        rubber += .38*noise(t, 250, 1400)*note_envelope(t, .012)
        write("audio/effects/"+cue, rubber, -12)
    t = time(3)
    roll = noise(t, 86, 346) + .2*noise(t, 600, 1710)
    write("audio/effects/roll", roll*(.77+.22*sine(6.7, t)), -17, True)


def birds():
    for name, calls in [("meadow/chirp", [(0, 1750, 2640), (.19, 2360, 1610), (.33, 1870, 2290)]),
                        ("audio/ambient/song", [(0, 1580, 2370), (.27, 2070, 1720),
                                                (.45, 1930, 2670), (.65, 2430, 1830)])]:
        x = time(calls[-1][0]+.31)*0
        for start, a, b in calls:
            d = rng.uniform(.12, .21)
            t = time(d)
            hz = a+(b-a)*t/d+114*sine(7, t)+29*sine(39, t)
            trill = sweep(hz) + .105*sweep(2*hz) + .032*noise(t, 900, 5200)
            add(x, start, trill*np.sin(np.pi*t/d)**1.55)
        write(name, x, -10 if name.startswith("meadow") else -24)
    t = time(.48)
    wing = noise(t, 270, 2000) * (.54+.46*sine(16, t))
    write("audio/ambient/flutter", wing*np.sin(np.pi*t/.48)**2, -13)
    write("audio/ambient/wings", patter(.33, 25, (930, 3600), .012, .21), -18)


def air():
    t = time(14)
    wind = noise(t, 95, 416) + .38*noise(t, 320, 1050)
    breeze = .64 + .14*sine(.28, t)+.17*sine(.115, t)+.07*sine(.51, t)
    write("audio/ambient/wind", breeze*wind, -25, True)
    t = time(11)
    leaves = .58*noise(t, 410, 1890) + .25*noise(t, 1430, 4400)
    flutter = patter(11, 630, (730, 3640), .047, 10.96)
    write("audio/ambient/leaves", (leaves + .41*flutter)*(.63+.25*sine(.32, t)+.12*sine(.69, t)), -25, True)
    t = time(10)
    calls = time(10)*0
    for start in [.36, .76, 2.82, 3.17, 5.41, 7.6, 8.18]:
        u = time(.32)
        cricket = sine(rng.uniform(2840, 3010), u) * (.53+.47*sine(33, u))
        add(calls, start, cricket*np.sin(np.pi*u/.32)**2)
    write("audio/ambient/insects", calls + .014*noise(t, 1800, 3600), -34, True)
    t = time(4)
    freq = 187+14*sine(1.7,t)+9*sine(3.83,t)+3*sine(22,t)
    hum = sweep(freq)+.4*sweep(freq*2)+.18*sweep(freq*3)+.08*noise(t, 300, 1600)
    write("audio/ambient/bee", hum*(.72+.21*sine(1.8,t)), -24, True)


if __name__ == "__main__":
    textures()
    food()
    magic()
    ball()
    birds()
    air()
