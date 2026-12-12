"""Makes every sound for the bedroom, the Spirit and the memory effect.

I built all of it from scratch with sine waves, filtered noise and envelopes,
so there's no outside licence to worry about. To rebuild the sounds:

    python3 generate_audio.py <output folder>

The folder ends in "~" so Unity ignores this script. Needs numpy.
"""
import sys
import wave
from pathlib import Path

import numpy as np

SR = 44100
RNG = np.random.default_rng(3770)


def t_axis(seconds):
    return np.arange(int(seconds * SR)) / SR


def midi(n):
    return 440.0 * 2 ** ((n - 69) / 12)


def env_ad(n, attack, decay_rate):
    """Fast attack, exponential decay envelope of n samples."""
    t = np.arange(n) / SR
    a = np.clip(t / max(attack, 1e-4), 0, 1)
    return a * np.exp(-t * decay_rate)


def lowpass(x, cutoff):
    """One-pole low-pass, good enough for softening noise."""
    a = np.exp(-2 * np.pi * cutoff / SR)
    y = np.empty_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc = (1 - a) * v + a * acc
        y[i] = acc
    return y


def highpass(x, cutoff):
    return x - lowpass(x, cutoff)


def place(buf, sig, start_s):
    i = max(0, int(start_s * SR))
    end = min(len(buf), i + len(sig))
    buf[i:end] += sig[: end - i]


def fade(x, fin=0.01, fout=0.05):
    n_in, n_out = int(fin * SR), int(fout * SR)
    if n_in:
        x[:n_in] *= np.linspace(0, 1, n_in)
    if n_out:
        x[-n_out:] *= np.linspace(1, 0, n_out)
    return x


def normalize(x, peak_db=-1.0):
    peak = np.max(np.abs(x)) or 1.0
    return x / peak * 10 ** (peak_db / 20)


def save(path, x, peak_db=-1.0):
    x = normalize(x, peak_db)
    data = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    print(f"{path.name:28s} {len(x) / SR:5.2f} s")



def music_box_note(freq, dur=1.6, vel=1.0):
    """Comb-tine pluck: bright inharmonic partials with fast-decaying highs."""
    t = t_axis(dur)
    partials = [(1.0, 1.0, 3.2), (2.0, 0.35, 6.0), (3.0, 0.12, 9.0),
                (5.4, 0.10, 14.0), (8.9, 0.05, 22.0)]
    s = sum(a * np.sin(2 * np.pi * freq * r * t + RNG.uniform(0, 6.28)) * np.exp(-t * d)
            for r, a, d in partials)
    click = RNG.normal(0, 1, len(t)) * np.exp(-t * 400) * 0.05
    return fade((s + click) * vel * np.clip(t / 0.002, 0, 1), 0, 0.02)


def bell(freq, dur=2.5, vel=1.0, bright=1.0):
    t = t_axis(dur)
    partials = [(1.0, 1.0, 1.6), (2.0, 0.5 * bright, 2.4), (2.76, 0.3 * bright, 3.5),
                (5.4, 0.15 * bright, 6.0), (0.5, 0.25, 1.2)]
    s = sum(a * np.sin(2 * np.pi * freq * r * t) * np.exp(-t * d) for r, a, d in partials)
    return fade(s * vel * np.clip(t / 0.004, 0, 1), 0, 0.05)


def soft_piano(freq, dur=3.0, vel=1.0):
    t = t_axis(dur)
    s = sum(a * np.sin(2 * np.pi * freq * k * t) * np.exp(-t * (1.1 + 0.9 * k))
            for k, a in [(1, 1.0), (2, 0.45), (3, 0.18), (4, 0.08)])
    return fade(s * vel * np.clip(t / 0.008, 0, 1), 0, 0.3)


def pad(freqs, dur):
    """Slow, warm chord with a little chorus detune."""
    t = t_axis(dur)
    s = np.zeros_like(t)
    for f in freqs:
        for det in (-0.12, 0.0, 0.11):
            ff = f * 2 ** (det / 12)
            s += np.sin(2 * np.pi * ff * t + RNG.uniform(0, 6.28))
            s += 0.25 * np.sin(2 * np.pi * 2 * ff * t)
    swell = np.sin(np.pi * np.clip(t / dur, 0, 1)) ** 0.8
    return s * swell / (len(freqs) * 3)



def music_box_melody():
    # Original lullaby in F major, 3/4, "Moon, Star, Sun", built on a rising three-note idea.
    beat = 0.42
    notes = [  # (midi, beats)
        (72, 1), (77, 1), (81, 1), (79, 2), (77, 1),
        (76, 1), (77, 1), (79, 1), (72, 3),
        (72, 1), (77, 1), (81, 1), (84, 2), (81, 1),
        (79, 1), (77, 1), (76, 1), (77, 3),
        (81, 1), (79, 1), (77, 1), (79, 1.5), (76, 0.5), (72, 1),
        (74, 1), (76, 1), (77, 1), (77, 3),
    ]
    bass = {0: 53, 3: 53, 6: 48, 9: 53, 12: 53, 15: 58, 18: 48, 21: 53, 24: 58, 27: 53}
    total = sum(b for _, b in notes) * beat + 2.5
    out = np.zeros(int(total * SR))
    pos = 0.0
    beat_index = 0.0
    for n, b in notes:
        rubato = RNG.uniform(-0.012, 0.012)
        place(out, music_box_note(midi(n), 1.8, RNG.uniform(0.85, 1.0)), pos + rubato)
        if int(beat_index) in bass and abs(beat_index - int(beat_index)) < 1e-6:
            place(out, music_box_note(midi(bass[int(beat_index)]), 2.0, 0.55), pos)
        pos += b * beat
        beat_index += b
    # Gentle wind-down: the last chord, slightly slower.
    for n in (65, 69, 72, 77):
        place(out, music_box_note(midi(n), 2.4, 0.6), pos + 0.04 * (n - 65) / 4)
    return fade(out, 0.0, 0.8)


def background_music():
    # Slow I-vi-IV-V-I-iii-IV-V progression in F, 4 s per chord, seamless loop.
    chords = [[53, 57, 60, 65], [50, 57, 62, 65], [46, 53, 58, 62], [48, 55, 60, 64],
              [53, 57, 60, 65], [45, 52, 57, 60], [46, 53, 58, 62], [48, 55, 60, 67]]
    cd = 4.0
    length = cd * len(chords)
    out = np.zeros(int((length + 4) * SR))
    for i, ch in enumerate(chords):
        place(out, pad([midi(n) for n in ch], cd + 2.0) * 0.55, i * cd - 1.0 if i else 0)
        # Sparse, soft piano melody notes over the chord.
        top = [n + 12 for n in ch[1:]]
        picks = RNG.choice(top, size=2, replace=False)
        place(out, soft_piano(midi(picks[0]), 3.0, 0.35), i * cd + 0.5)
        place(out, soft_piano(midi(picks[1]), 3.0, 0.28), i * cd + 2.4)
    # Fold the tail back onto the start so the loop has no seam.
    n = int(length * SR)
    tail = out[n:]
    out = out[:n].copy()
    out[: len(tail)] += tail
    return lowpass(out, 3500)


def room_ambience():
    # Quiet interior room tone: brown noise, a faint low hum, very soft distant creaks.
    dur = 24.0
    n = int(dur * SR)
    brown = np.cumsum(RNG.normal(0, 1, n))
    brown = highpass(brown - np.mean(brown), 40)
    brown = lowpass(brown, 900)
    brown /= np.max(np.abs(brown))
    t = t_axis(dur)
    hum = 0.04 * np.sin(2 * np.pi * 60 * t) + 0.02 * np.sin(2 * np.pi * 120 * t)
    out = brown * 0.5 + hum
    for start in (6.3, 17.8):
        place(out, creak(0.5, base=260) * 0.12, start)
    # Seamless loop: crossfade the last second into the first.
    xf = SR
    out[:xf] = out[:xf] * np.linspace(0, 1, xf) + out[-xf:] * np.linspace(1, 0, xf)
    return out[:-xf]


def whoosh(rise=True, dur=0.9):
    t = t_axis(dur)
    noise = RNG.normal(0, 1, len(t))
    # Sweep a resonant band by mixing low-passes with moving cutoffs (piecewise).
    seg = 64
    out = np.zeros_like(noise)
    for i in range(seg):
        a, b = i * len(t) // seg, (i + 1) * len(t) // seg
        frac = i / seg if rise else 1 - i / seg
        out[a:b] = lowpass(noise[a:b], 300 + 3500 * frac)[: b - a]
    shape = np.sin(np.pi * np.clip(t / dur, 0, 1)) ** 1.5
    f0, f1 = (500, 1400) if rise else (1300, 450)
    freq = np.linspace(f0, f1, len(t))
    shimmer = sum(0.25 / k * np.sin(2 * np.pi * np.cumsum(freq * k) / SR) for k in (1, 1.5, 2))
    return (out * 0.6 + shimmer * 0.5) * shape


def spirit_possess():
    s = whoosh(True, 0.8)
    s = np.concatenate([s, np.zeros(int(0.8 * SR))])
    place(s, bell(midi(88), 1.2, 0.35), 0.55)
    return fade(s, 0.01, 0.2)


def spirit_release():
    s = whoosh(False, 0.7)
    s = np.concatenate([s, np.zeros(int(0.6 * SR))])
    place(s, bell(midi(81), 1.0, 0.25), 0.0)
    return fade(s, 0.01, 0.2)


def interact_click():
    t = t_axis(0.25)
    knock = np.sin(2 * np.pi * 820 * t) * np.exp(-t * 70) + 0.6 * np.sin(2 * np.pi * 1530 * t) * np.exp(-t * 110)
    tick = highpass(RNG.normal(0, 1, len(t)), 2000) * np.exp(-t * 300) * 0.4
    return fade(knock + tick, 0, 0.03)


def symbol_select():
    return bell(midi(84), 0.9, 1.0, bright=0.6)


def puzzle_incorrect():
    out = np.zeros(int(1.1 * SR))
    t = t_axis(0.25)
    thud = np.sin(2 * np.pi * 110 * t) * np.exp(-t * 18)
    place(out, thud, 0)
    # Two detuned, falling music box notes, so the tune "stumbles".
    place(out, music_box_note(midi(70), 0.9, 0.8) + music_box_note(midi(70) * 1.035, 0.9, 0.5), 0.05)
    place(out, music_box_note(midi(64), 1.0, 0.8) + music_box_note(midi(64) * 0.97, 1.0, 0.5), 0.3)
    return fade(out, 0, 0.1)


def puzzle_success():
    out = np.zeros(int(2.4 * SR))
    for i, n in enumerate((77, 81, 84, 89)):
        place(out, bell(midi(n), 1.8, 0.8), i * 0.11)
    return fade(out, 0, 0.3)


def memory_recovered():
    dur = 3.6
    out = np.zeros(int(dur * SR))
    t = t_axis(dur)
    # Shimmering swell: many quiet high partials with random sparkle timing.
    for _ in range(36):
        f = midi(RNG.choice([84, 88, 89, 91, 93, 96, 100, 101]))
        place(out, bell(f, 1.4, RNG.uniform(0.08, 0.2)), RNG.uniform(0.0, 2.2))
    chord = pad([midi(n) for n in (65, 69, 72, 77)], dur) * 0.9
    out += chord
    place(out, bell(midi(77), 3.0, 0.6), 0.25)
    return fade(out * np.clip(t / 0.15, 0, 1), 0.01, 0.6)


def creak(dur=0.9, base=180):
    t = t_axis(dur)
    # Stick-slip friction: a pulse train whose rate wanders.
    rate = base * (1 + 0.25 * np.sin(2 * np.pi * 1.3 * t) + 0.1 * RNG.normal(0, 1, len(t)).cumsum() / SR)
    phase = np.cumsum(rate) / SR
    pulses = (np.mod(phase, 1.0) < 0.08).astype(float)
    body = lowpass(pulses - pulses.mean(), 1800)
    body = highpass(body, 150)
    shape = np.sin(np.pi * np.clip(t / dur, 0, 1)) ** 0.7
    return body * shape


def door_open():
    out = np.zeros(int(1.8 * SR))
    place(out, interact_click() * 0.8, 0.0)  # latch
    place(out, creak(1.3, 150), 0.12)
    return fade(out, 0, 0.2)


def diary_page():
    dur = 0.55
    t = t_axis(dur)
    noise = RNG.normal(0, 1, len(t))
    flutter = 0.6 + 0.4 * np.sin(2 * np.pi * 23 * t)
    s = highpass(lowpass(noise, 5000), 700) * flutter
    shape = np.clip(t / 0.05, 0, 1) * np.exp(-np.clip(t - 0.15, 0, None) * 9)
    return fade(s * shape, 0, 0.05)


def toy_roll():
    dur = 1.0
    t = t_axis(dur)
    rumble = lowpass(RNG.normal(0, 1, len(t)), 400)
    clacks = np.zeros_like(t)
    for k in np.arange(0.05, 0.9, 0.11):
        place(clacks, interact_click()[: int(0.08 * SR)] * 0.35, k)
    shape = np.sin(np.pi * np.clip(t / dur, 0, 1))
    return fade(rumble * shape * 3 + clacks, 0.01, 0.1)


def painting_tilt():
    out = creak(0.6, 320) * 0.8
    out = np.concatenate([out, np.zeros(int(0.3 * SR))])
    place(out, interact_click() * 0.5, 0.55)
    return fade(out, 0, 0.05)


def symbol_reveal():
    out = np.zeros(int(2.0 * SR))
    for i, n in enumerate((84, 91, 96)):
        place(out, bell(midi(n), 1.6, 0.5, bright=0.4), i * 0.07)
    place(out, whoosh(True, 0.6) * 0.3, 0)
    return fade(out, 0, 0.2)


def kettle_steam_loop():
    # Breathy hiss with a faint, wavering whistle; crossfaded to loop.
    dur = 6.0
    n = int(dur * SR)
    t = t_axis(dur)
    hiss = highpass(lowpass(RNG.normal(0, 1, n), 7000), 1500)
    hiss *= 0.8 + 0.2 * np.sin(2 * np.pi * 0.7 * t) * np.sin(2 * np.pi * 3.1 * t)
    wobble = 1 + 0.004 * np.sin(2 * np.pi * 5.5 * t)
    whistle = 0.08 * np.sin(2 * np.pi * np.cumsum(1850 * wobble) / SR)
    out = hiss / np.max(np.abs(hiss)) + whistle
    xf = SR // 2
    out[:xf] = out[:xf] * np.linspace(0, 1, xf) + out[-xf:] * np.linspace(1, 0, xf)
    return out[:-xf]


def main():
    out = Path(sys.argv[1] if len(sys.argv) > 1 else ".")
    out.mkdir(parents=True, exist_ok=True)
    save(out / "musicbox_melody.wav", music_box_melody())
    save(out / "bgm_nostalgic_loop.wav", background_music(), -3)
    save(out / "ambience_room_loop.wav", room_ambience(), -6)
    save(out / "spirit_possess.wav", spirit_possess())
    save(out / "spirit_release.wav", spirit_release())
    save(out / "interact_click.wav", interact_click())
    save(out / "symbol_select.wav", symbol_select())
    save(out / "symbol_reveal.wav", symbol_reveal())
    save(out / "puzzle_incorrect.wav", puzzle_incorrect())
    save(out / "puzzle_success.wav", puzzle_success())
    save(out / "memory_recovered.wav", memory_recovered())
    save(out / "door_open.wav", door_open())
    save(out / "diary_page.wav", diary_page())
    save(out / "toy_roll.wav", toy_roll())
    save(out / "painting_tilt.wav", painting_tilt())
    save(out / "kettle_steam_loop.wav", kettle_steam_loop(), -4)


if __name__ == "__main__":
    main()
