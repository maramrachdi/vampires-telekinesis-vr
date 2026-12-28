"""Synthesises every sound and UI icon of the game (numpy only, no third-party samples).
usage: python Tools/generate_audio_and_icons.py"""
import os, struct, wave, zlib
import numpy as np
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); OUT = os.path.join(ROOT, 'Assets', '_Vampire', 'Audio'); TEX = os.path.join(ROOT, 'Assets', '_Vampire', 'Textures')
SR = 32000; rng = np.random.default_rng(3)
T = lambda s: np.arange(int(s * SR)) / SR
def noise(s, lo, hi, slope=0.0, loop=False):
    """Band-limited noise shaped in the frequency domain (periodic, therefore seamless when looped)."""
    n = int(s * SR); f = np.fft.rfftfreq(n, 1 / SR); a = np.where((f >= lo) & (f <= hi), 1.0, 0.0) * np.maximum(f, 1) ** slope
    k = max(int(len(f) * .002), 3); a = np.convolve(a, np.ones(k) / k, 'same'); x = np.fft.irfft(a * np.exp(1j * rng.uniform(0, 2*np.pi, len(f))), n); return x / np.abs(x).max()
def slow(s, cycles):                                # periodic modulation, 0..1
    t = T(s) / s; m = sum(np.sin(2*np.pi*(c*t + rng.random())) / (i + 1) for i, c in enumerate(cycles)); m -= m.min(); return m / m.max()
def sweep(freq): return np.sin(2 * np.pi * np.cumsum(freq) / SR)
def env(t, a, d): return np.minimum(t / a, 1) * np.exp(-np.maximum(t - a, 0) / d)
def reverb(x, sec=1.6, mix=.35, damp=3500):
    n = int(sec * SR); ir = rng.normal(size=n) * np.exp(-np.arange(n) / SR * 6.9 / sec); F = np.fft.rfft(ir); f = np.fft.rfftfreq(n, 1 / SR); ir = np.fft.irfft(F / (1 + (f / damp) ** 2), n)
    m = len(x) + n; w = np.fft.irfft(np.fft.rfft(x, m) * np.fft.rfft(ir, m), m); w /= np.abs(w).max() + 1e-9; y = np.zeros(m); y[:len(x)] = x * (1 - mix); return y + w * mix * np.abs(x).max()
def save(name, x, peak=.85, fade=True):
    x = np.asarray(x, float); x = x - x.mean()
    if fade: k = min(len(x) // 4, int(.03 * SR)); x[-k:] *= np.linspace(1, 0, k); x[:32] *= np.linspace(0, 1, 32)
    x = np.tanh(x / np.abs(x).max() * 1.1); x = x / np.abs(x).max() * peak
    with wave.open(os.path.join(OUT, name + '.wav'), 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype('<i2').tobytes())
    print(f'{name:18s} {len(x)/SR:5.1f}s rms {np.sqrt((x**2).mean()):.3f}')

L = 24; t = T(L)
drone = sum(np.sin(2*np.pi*round(f*L)/L*t + p) * a for f, a, p in ((41.2, 1, 0), (61.7, .55, 1), (82.4, .3, 2), (87.3, .22, 3), (123.5, .12, 1))) * (.55 + .45 * slow(L, (1, 2, 3)))
cr = np.zeros_like(t)
for f in (3900, 4350):                              # crickets, sparse and distant
    f = round(f * L) / L; cr += np.sin(2*np.pi*f*t) * (np.sin(2*np.pi*17*t) > .2) * (slow(L, (5, 7, 11)) > .62)
save('ForestAmbience', drone * .5 + noise(L, 60, 500, -.8) * .45 * (.5 + .5 * slow(L, (2, 3, 5))) + cr * .02, .6, False)
L = 20; g = slow(L, (2, 3, 5, 9)); save('Wind', noise(L, 90, 700, -.5) * (.25 + .75 * g) + noise(L, 380, 620, 0) * g ** 3 * .5, .6, False)
def hoot(d, f0): t = T(d); f = f0 * (1 + .05 * np.sin(np.pi * t / d)); return (sweep(f) + .18 * sweep(2 * f)) * np.sin(np.pi * t / d) ** .7
gap = lambda s: np.zeros(int(s * SR)); save('Owl', reverb(np.concatenate([hoot(.22, 372), gap(.18), hoot(.16, 372), gap(.08), hoot(.75, 358)]), 2.2, .45), .6)
t = T(3.6); f = 290 + 330 * np.clip(t / .7, 0, 1) ** .7 - 200 * np.clip((t - 2.3) / 1.3, 0, 1) ** 1.5 + 9 * np.sin(2*np.pi*5.2*t) * np.clip(t - .8, 0, 1); h = sum(sweep(f * k) * a for k, a in ((1, 1), (2, .42), (3, .2), (4, .08))) * np.sin(np.pi * np.clip(t / 3.6, 0, 1)) ** .6
save('Wolf', reverb(h + noise(3.6, 500, 2500) * .04, 2.8, .55, 2200), .6)
def caw(): t = T(.32); f = 620 - 190 * t / .32; s = 2 * ((np.cumsum(f) / SR) % 1) - 1; return (s * (.6 + .4 * np.sign(np.sin(2*np.pi*88*t))) + noise(.32, 900, 3800) * .7) * env(t, .02, .14)
save('Raven', reverb(np.concatenate([caw(), gap(.16), caw(), gap(.22), caw()]), 1.6, .35), .6)
L = 4; t = T(L); q = lambda f: round(f * L) / L; save('TelekinesisLoop', sum(np.sin(2*np.pi*q(f)*t) * a * (1 + .35 * np.sin(2*np.pi*q(m)*t)) for f, a, m in ((55, 1, 6), (110.5, .6, 7.25), (165.5, .35, 5), (331, .16, 9), (497, .07, 11))) + noise(L, 300, 1800, -.5) * .22 * (.6 + .4 * np.sin(2*np.pi*3*t)), .7, False)
t = T(1.1); save('StoneAttract', reverb(noise(1.1, 200, 5000, -.4) * np.sin(np.pi * t / 1.1) ** 2 * .6 + sweep(70 + 260 * (t / 1.1) ** 2) * np.sin(np.pi * t / 1.1) * .7, 1.0, .3))
def clack(d, base, dec): t = T(d); return sum(np.sin(2*np.pi*base*r*t + rng.uniform(0, 6)) * a * np.exp(-t / (dec / r)) for r, a in ((1, 1), (1.83, .7), (2.71, .5), (4.3, .35), (6.1, .2))) + noise(d, 800, 9000) * np.exp(-t / .006) * .9
save('StoneCollision', reverb(clack(.4, 310, .05), .7, .2))
x = np.zeros(int(2.2 * SR)); t = T(2.2); x += np.sin(2*np.pi*(48*t + 14*np.exp(-t*18))) * np.exp(-t / .28) * 1.3 + noise(2.2, 150, 9000, -.35) * np.exp(-t / .11) * 1.4
for i in range(46): s = int((rng.exponential(.28) + .02) * SR); c = clack(.18, rng.uniform(300, 1500), .025) * rng.uniform(.08, .4) * np.exp(-s / SR / .7); e = min(s + len(c), len(x)); (s < len(x)) and x.__setitem__(slice(s, e), x[s:e] + c[:max(e - s, 0)])
save('StoneBreak', reverb(x, 1.6, .28), .95)
def bell(f, d): t = T(d); return sum(np.sin(2*np.pi*f*r*t) * a * np.exp(-t * r / (d * .32)) for r, a in ((1, 1), (2.0, .5), (2.76, .35), (5.4, .15)))
def place(items, d): x = np.zeros(int(d * SR)); [x.__setitem__(slice(int(s*SR), int(s*SR) + len(y)), x[int(s*SR):int(s*SR) + len(y)] + y * g) for s, y, g in items]; return x
save('KeyDiscovered', reverb(place([(i * .11, bell(f, 1.8), .8) for i, f in enumerate((440, 523.25, 659.25, 880, 1046.5, 1318.5))] + [(0, noise(2.0, 4000, 11000) * np.sin(np.pi * T(2.0) / 2) ** 2, .12)], 3.0), 2.6, .45))
save('KeyInserted', reverb(place([(.0, noise(.35, 1800, 7000) * np.linspace(.3, 1, int(.35*SR)), .22), (.42, clack(.3, 900, .05), .8), (.95, clack(.25, 620, .04), .5), (1.12, clack(.25, 700, .04), .5), (1.35, clack(.6, 210, .12), 1.3)], 2.1), 1.4, .3))
d = 5.6; t = T(d); f = 62 + 38 * slow(d, (1, 2, 5, 9)); s = 2 * ((np.cumsum(f) / SR) % 1) - 1; F = np.fft.rfft(s * (.35 + .65 * slow(d, (4, 7, 13, 29)) ** 2)); fr = np.fft.rfftfreq(len(s), 1 / SR); res = sum(a / (1 + ((fr - c) / b) ** 2) for c, b, a in ((420, 50, 1), (910, 80, .8), (1650, 120, .5), (90, 60, .8)))
cre = np.fft.irfft(F * res, len(s)); cre /= np.abs(cre).max(); save('DoorOpen', reverb(cre * np.sin(np.pi * t / d) ** .5 * .75 + noise(d, 28, 160, -.3) * np.sin(np.pi * t / d) * .8 + place([(0, clack(.8, 75, .2), 1.4), (5.0, clack(.6, 60, .2), 1.0)], d + .2)[:len(t)], 2.6, .35), .95)
t = T(.06); save('DialogueBlip', sweep(170 + 40 * t / .06) * np.sin(np.pi * t / .06), .4)
def pad(f, d): t = T(d); return sum(np.sin(2*np.pi*f*k*(1 + dt)*t) / k ** 1.6 for k in range(1, 7) for dt in (-.002, .0021)) * np.minimum(t / .5, 1) * np.minimum((d - t) / 1.2, 1)
save('Victory', reverb(place([(0, sum(pad(f, 2.4) for f in (110, 164.8, 220, 261.6)), .25), (1.8, sum(pad(f, 2.4) for f in (87.3, 174.6, 220, 261.6)), .25), (3.6, sum(pad(f, 4.2) for f in (110, 220, 277.2, 329.6, 440)), .28), (3.6, bell(880, 3), .4), (3.75, bell(1108.7, 3), .3), (3.9, bell(1318.5, 3), .3)], 8.0), 3.2, .4))

# ---------------- icons
def png(name, a):
    h, w = a.shape[:2]; a = (np.clip(a, 0, 1) * 255).astype(np.uint8); raw = b''.join(b'\0' + a[y].tobytes() for y in range(h)); c = lambda k, d: struct.pack('>I', len(d)) + k + d + struct.pack('>I', zlib.crc32(k + d))
    open(os.path.join(TEX, name + '.png'), 'wb').write(b'\x89PNG\r\n\x1a\n' + c(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6, 0, 0, 0)) + c(b'IDAT', zlib.compress(raw, 9)) + c(b'IEND', b''))
N = 256; y, x = np.mgrid[0:N, 0:N]; X, Y = (x + .5) / N * 2 - 1, 1 - (y + .5) / N * 2; aa = lambda d: np.clip(.5 - d * N / 3, 0, 1)
def rbox(cx, cy, hx, hy, r, ang=0): c, s = np.cos(ang), np.sin(ang); u, v = (X-cx)*c + (Y-cy)*s, -(X-cx)*s + (Y-cy)*c; qx, qy = np.abs(u) - hx + r, np.abs(v) - hy + r; return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r
def comp(layers):
    out = np.zeros((N, N, 4))
    for d, col, al in layers: m = aa(d) * al; a = m + out[..., 3] * (1 - m); out[..., :3] = (np.array(col) * m[..., None] + out[..., :3] * (out[..., 3] * (1 - m))[..., None]) / np.maximum(a, 1e-6)[..., None]; out[..., 3] = a
    return out
disc = np.hypot(X, Y); grip = rbox(.12, -.22, .17, .46, .15, .30); head = rbox(-.06, .30, .36, .20, .18, .12); trig = rbox(-.40, .02, .10, .25, .09, -.45); arrow = np.minimum(np.maximum(np.abs(Y) - (.72 - X) * .75, -X), rbox(-.4, 0, .42, .2, .05))
png('Icon_Trigger', comp([(disc - .97, (.02, .015, .02), .8), (np.abs(disc - .92) - .03, (.85, .12, .12), 1), (np.minimum(grip, head), (.82, .82, .86), 1), (trig, (1, .16, .14), 1)]))
png('Icon_Arrow', comp([(arrow - .05, (.05, 0, 0), .8), (arrow, (1, .24, .18), 1)]))
png('Glow', np.dstack([np.ones((N, N, 3)), np.clip(1 - disc, 0, 1) ** 2.2])); b = rbox(0, 0, .97, .97, .22); png('Panel', comp([(b, (.7, .08, .1), .95), (b + .035, (.025, .02, .03), .93)]))
