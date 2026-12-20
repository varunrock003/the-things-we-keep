"""Makes the symbol icons, particle sprites, window sky and the paintings for the bedroom.
Everything is drawn from scratch with numpy.

    python3 generate_textures.py <Textures folder>

The folder ends in "~" so Unity ignores this script. Needs numpy.
"""
import struct
import sys
import zlib
from pathlib import Path

import numpy as np

SS = 4  # supersampling for anti-aliased edges


def write_png(path, rgba):
    h, w, _ = rgba.shape
    data = (np.clip(rgba, 0, 1) * 255 + 0.5).astype(np.uint8)
    raw = b"".join(b"\x00" + data[y].tobytes() for y in range(h))

    def chunk(tag, body):
        return struct.pack(">I", len(body)) + tag + body + struct.pack(">I", zlib.crc32(tag + body) & 0xFFFFFFFF)

    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
    png += chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")
    Path(path).write_bytes(png)
    print(Path(path).name)


def grid(size):
    n = size * SS
    c = (np.arange(n) + 0.5) / n * 2 - 1  # -1..1
    x, y = np.meshgrid(c, -c)
    return x, y


def downsample(mask, size):
    return mask.reshape(size, SS, size, SS).mean(axis=(1, 3))


def icon(mask_fn, size=256, glow=0.0):
    """White icon on transparent background; optional soft outer glow."""
    x, y = grid(size)
    m = downsample(mask_fn(x, y).astype(float), size)
    alpha = m
    if glow > 0:
        # Cheap blur for a halo: repeated box blur of the mask.
        g = m.copy()
        for _ in range(int(glow)):
            g = (np.roll(g, 1, 0) + np.roll(g, -1, 0) + np.roll(g, 1, 1) + np.roll(g, -1, 1) + g) / 5
        alpha = np.maximum(m, g * 0.85)
    rgba = np.ones((size, size, 4))
    rgba[..., 3] = alpha
    return rgba


def moon(x, y):
    outer = x ** 2 + y ** 2 < 0.78 ** 2
    bite = (x - 0.32) ** 2 + (y - 0.18) ** 2 < 0.62 ** 2
    return outer & ~bite


def star(x, y, points=5, r_out=0.85, r_in=0.36):
    ang = np.arctan2(x, y)
    r = np.hypot(x, y)
    sector = 2 * np.pi / points
    a = np.mod(ang, sector) - sector / 2
    # Distance to the star edge as a function of angle (straight edges).
    tip = np.array([0, r_out])
    inner = np.array([np.sin(sector / 2) * r_in, np.cos(sector / 2) * r_in])
    # Edge line from tip to inner vertex in polar sector coords.
    px = r * np.sin(np.abs(a))
    py = r * np.cos(a)
    ex, ey = inner[0] - tip[0], inner[1] - tip[1]
    cross = (px - tip[0]) * ey - (py - tip[1]) * ex
    return cross >= 0


def sun(x, y):
    r = np.hypot(x, y)
    disc = r < 0.42
    ang = np.arctan2(y, x)
    rays = (np.abs(np.sin(ang * 6)) < 0.22 + 0.25 * (0.9 - r)) & (r > 0.52) & (r < 0.92)
    return disc | rays


def heart(x, y):
    xs, ys = x * 1.15, y * 1.15 + 0.15
    return (xs ** 2 + ys ** 2 - 0.55) ** 3 - xs ** 2 * ys ** 3 * 1.2 < 0


def cloud(x, y):
    blobs = [(-0.42, -0.12, 0.34), (0.0, 0.12, 0.45), (0.42, -0.08, 0.36), (0.0, -0.22, 0.32)]
    m = np.zeros_like(x, dtype=bool)
    for cx, cy, r in blobs:
        m |= (x - cx) ** 2 + (y - cy) ** 2 < r ** 2
    return m & (y > -0.48)


def ring_outline(x, y):
    r = np.hypot(x, y)
    return (r < 0.8) & (r > 0.68)


def soft_dot(size=128):
    x, y = grid(size)
    r = downsample(np.hypot(x, y), size)
    a = np.clip(1 - r, 0, 1) ** 2.2
    rgba = np.ones((size, size, 4))
    rgba[..., 3] = a
    return rgba


def sparkle(size=128):
    x, y = grid(size)
    x, y = downsample(x, size), downsample(y, size)
    r = np.hypot(x, y)
    cross = np.exp(-np.abs(x) * 26) * np.clip(1 - np.abs(y), 0, 1) ** 2 + \
        np.exp(-np.abs(y) * 26) * np.clip(1 - np.abs(x), 0, 1) ** 2
    core = np.clip(1 - r * 2.2, 0, 1) ** 2
    a = np.clip(cross * 0.9 + core, 0, 1)
    rgba = np.ones((size, size, 4))
    rgba[..., 3] = a
    return rgba


def soft_ring(size=256):
    x, y = grid(size)
    r = downsample(np.hypot(x, y), size)
    a = np.exp(-((r - 0.82) / 0.07) ** 2)
    rgba = np.ones((size, size, 4))
    rgba[..., 3] = a
    return rgba


def trail(w=128, h=32):
    v = (np.arange(h) + 0.5) / h * 2 - 1
    a = np.exp(-(v / 0.45) ** 2)
    rgba = np.ones((h, w, 4))
    rgba[..., 3] = a[:, None]
    return rgba


def evening_sky(w=256, h=256):
    # Dusk gradient: deep blue at the top to warm orange near the horizon, a few stars.
    t = np.linspace(0, 1, h)[:, None]
    top = np.array([0.10, 0.12, 0.30])
    mid = np.array([0.45, 0.30, 0.45])
    low = np.array([1.00, 0.62, 0.35])
    col = np.where((t < 0.6)[..., None], top + (mid - top) * (t / 0.6)[..., None],
                   mid + (low - mid) * ((t - 0.6) / 0.4)[..., None])
    col = np.repeat(col, w, axis=1)
    rng = np.random.default_rng(7)
    for _ in range(28):
        sx, sy = rng.integers(0, w), rng.integers(0, int(h * 0.45))
        col[sy, sx] = [1, 1, 0.95]
    rgba = np.ones((h, w, 4))
    rgba[..., :3] = col
    return rgba


def _strokes(h, w, rng, scale_y=3, scale_x=40, amp=0.08):
    """Low-frequency noise stretched horizontally: reads as brush strokes."""
    n = rng.standard_normal((h // scale_y + 2, w // scale_x + 2))
    n = np.kron(n, np.ones((scale_y, scale_x)))[:h, :w]
    k = np.ones(scale_x) / scale_x
    n = np.apply_along_axis(lambda r: np.convolve(r, k, mode="same"), 1, n)
    kv = np.ones(scale_y * 2 + 1) / (scale_y * 2 + 1)
    n = np.apply_along_axis(lambda c: np.convolve(c, kv, mode="same"), 0, n)
    return n * amp * 1.6


def _lerp(a, b, t):
    return np.asarray(a) * (1 - t[..., None]) + np.asarray(b) * t[..., None]


def painting_sea(w=512, h=512):
    """Grandmother's painting: an evening sea with a small sailboat, in loose oil-paint strokes."""
    rng = np.random.default_rng(11)
    y = np.linspace(0, 1, h)[:, None] * np.ones((1, w))
    x = np.ones((h, 1)) * np.linspace(0, 1, w)[None, :]
    horizon = 0.52
    sky_t = np.clip(y / horizon, 0, 1)
    col = _lerp([0.36, 0.52, 0.72], [0.98, 0.78, 0.56], sky_t ** 1.6)
    sea_t = np.clip((y - horizon) / (1 - horizon), 0, 1)
    sea = _lerp([0.22, 0.42, 0.55], [0.08, 0.2, 0.3], sea_t)
    col = np.where((y > horizon)[..., None], sea, col)
    # Sun low over the water and its broken reflection.
    d = np.hypot((x - 0.66) * 1.0, (y - 0.43) * 1.0)
    col = _lerp(col, [1.0, 0.92, 0.7], np.clip(1 - d / 0.07, 0, 1) ** 0.6)
    col = _lerp(col, [1.0, 0.85, 0.6], np.clip(0.35 - d, 0, 1) * 1.2)
    refl = (y > horizon) & (np.abs(x - 0.66) < 0.05 + sea_t * 0.12)
    dashes = _strokes(h, w, rng, 2, 18, 1.0) > 0.05
    shimmer = dashes & refl
    col = np.where(shimmer[..., None], _lerp(col, [1, 0.86, 0.62], np.full((h, w), 0.35)), col)
    # Distant headland.
    land = (y > horizon - 0.06 * np.exp(-((x - 0.15) / 0.12) ** 2)) & (y <= horizon) & (x < 0.35)
    col = np.where(land[..., None], [0.3, 0.33, 0.4], col)
    # Sailboat.
    bx, by = 0.32, 0.6
    hull = (np.abs(y - by) < 0.012) & (np.abs(x - bx) < 0.05 - (y - by + 0.012) * 1.2)
    sail = (y < by - 0.012) & (y > by - 0.13) & (x > bx - 0.005) & (x < bx + (y - (by - 0.13)) * 0.45)
    sail2 = (y < by - 0.012) & (y > by - 0.09) & (x < bx - 0.008) & (x > bx - (y - (by - 0.09)) * 0.4)
    col = np.where(hull[..., None], [0.25, 0.14, 0.1], col)
    col = np.where((sail | sail2)[..., None], [0.97, 0.93, 0.86], col)
    col = col + _strokes(h, w, rng, 4, 30, 0.04)[..., None] * np.array([1, 1, 1.1])
    col = col + _strokes(h, w, rng, 2, 10, 0.02)[..., None]
    rgba = np.ones((h, w, 4))
    rgba[..., :3] = np.clip(col, 0, 1)
    return rgba


def painting_meadow(w=512, h=512):
    """Small landscape: rolling hills and a cottage under a pale sky."""
    rng = np.random.default_rng(5)
    y = np.linspace(0, 1, h)[:, None] * np.ones((1, w))
    x = np.ones((h, 1)) * np.linspace(0, 1, w)[None, :]
    col = _lerp([0.6, 0.75, 0.88], [0.95, 0.93, 0.85], np.clip(y / 0.5, 0, 1))
    for i, (base, amp, freq, c) in enumerate([(0.5, 0.05, 5, [0.45, 0.6, 0.42]), (0.62, 0.06, 3, [0.36, 0.52, 0.3]), (0.75, 0.05, 4, [0.5, 0.62, 0.3])]):
        hill = y > base + amp * np.sin(x * freq + i * 1.7)
        col = np.where(hill[..., None], c, col)
    house = (np.abs(x - 0.62) < 0.06) & (y > 0.5) & (y < 0.58)
    roof = (y > 0.44) & (y <= 0.5) & (np.abs(x - 0.62) < (y - 0.44) * 1.3)
    col = np.where(house[..., None], [0.92, 0.88, 0.8], col)
    col = np.where(roof[..., None], [0.6, 0.25, 0.2], col)
    flowers = (rng.random((h, w)) > 0.996) & (y > 0.78)
    col = np.where(flowers[..., None], [0.95, 0.85, 0.4], col)
    col = col + _strokes(h, w, rng, 3, 20, 0.03)[..., None]
    rgba = np.ones((h, w, 4))
    rgba[..., :3] = np.clip(col, 0, 1)
    return rgba


def photo_sepia(w=256, h=256):
    """Old family photo: a woman and a child on a porch, sepia with a vignette."""
    rng = np.random.default_rng(3)
    y = np.linspace(0, 1, h)[:, None] * np.ones((1, w))
    x = np.ones((h, 1)) * np.linspace(0, 1, w)[None, :]
    v = 0.75 - 0.25 * y
    v = np.where(y > 0.78, 0.45, v)
    def person(cx, top, width, height):
        head = np.hypot((x - cx) / (width * 0.45), (y - top - width * 0.4) / (width * 0.5)) < 1
        body = (y > top + width * 0.8) & (y < top + height) & (np.abs(x - cx) < width * (0.45 + (y - top) * 0.6))
        return head | body
    v = np.where(person(0.4, 0.25, 0.14, 0.6)[..., None][..., 0], 0.22, v)
    v = np.where(person(0.6, 0.45, 0.09, 0.4)[..., None][..., 0], 0.3, v)
    k = np.ones(7) / 7
    v = np.apply_along_axis(lambda r: np.convolve(r, k, mode="same"), 1, v)
    v = np.apply_along_axis(lambda c: np.convolve(c, k, mode="same"), 0, v)
    vig = np.clip(1.2 - 1.4 * np.hypot(x - 0.5, y - 0.5), 0, 1)
    v = v * vig + rng.standard_normal((h, w)) * 0.025
    col = np.stack([v * 1.05 + 0.08, v * 0.92 + 0.05, v * 0.72], -1)
    border = (x < 0.05) | (x > 0.95) | (y < 0.05) | (y > 0.95)
    col = np.where(border[..., None], [0.93, 0.9, 0.82], col)
    rgba = np.ones((h, w, 4))
    rgba[..., :3] = np.clip(col, 0, 1)
    return rgba


def main():
    out = Path(sys.argv[1] if len(sys.argv) > 1 else ".")
    (out / "Symbols").mkdir(parents=True, exist_ok=True)
    (out / "FX").mkdir(parents=True, exist_ok=True)
    for name, fn in [("moon", moon), ("star", lambda x, y: star(x, -y)), ("sun", sun), ("heart", heart), ("cloud", cloud)]:
        write_png(out / "Symbols" / f"symbol_{name}.png", icon(fn, glow=6))
    write_png(out / "Symbols" / "symbol_slot_empty.png", icon(ring_outline))
    write_png(out / "FX" / "fx_soft_dot.png", soft_dot())
    write_png(out / "FX" / "fx_sparkle.png", sparkle())
    write_png(out / "FX" / "fx_soft_ring.png", soft_ring())
    write_png(out / "FX" / "fx_trail.png", trail())
    write_png(out / "FX" / "window_evening_sky.png", evening_sky())
    (out / "Art").mkdir(parents=True, exist_ok=True)
    write_png(out / "Art" / "painting_grandmother_sea.png", painting_sea())
    write_png(out / "Art" / "painting_meadow.png", painting_meadow())
    write_png(out / "Art" / "photo_family_sepia.png", photo_sepia())


if __name__ == "__main__":
    main()
