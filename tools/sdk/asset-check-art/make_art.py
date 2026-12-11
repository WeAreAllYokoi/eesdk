"""Generates the original test art of the asset-check verification mods. Nothing here comes from a ROM.

python -I tools/sdk/asset-check-art/make_art.py

Writes, deterministically (the same bytes every run):
  mods/emerald-expansion/sdk-examples/asset-check/assets/
    pixelpup-front.png   64x64 indexed, 9 colours: PIXELPUP, an added species (one frame; the SDK uses it for both)
    pixelpup-back.png    64x64 indexed, the same palette
    pixelpup-shiny.png   64x64 truecolour, drawn over the same pixels as the front with other colours (palette by pairing)
    pixelpup-icon.4bpp   two 32x32 frames of preconverted 4bpp tiles (indices into shared icon palette 0)
    torchic-front.png    64x128 indexed test card (two frames): replaces game:pokemon/torchic/front at priority 1
    mudkip-front-a.png   64x128 indexed horizontal stripes: replaces game:pokemon/mudkip/front at priority 0
    wrong-size.png       64x64 indexed: replaces game:pokemon/bulbasaur/front, which is 64x128, so it is refused
  mods/emerald-expansion/sdk-examples/asset-check-rival/assets/
    torchic-front.png    64x128 vertical stripes at priority 0: loses to asset-check's
    mudkip-front-b.png   64x128 vertical stripes at priority 0: ties with asset-check's (the host reports it)
"""

import pathlib
import struct
import zlib

ROOT = pathlib.Path(__file__).resolve().parents[3]
EXAMPLES = ROOT / "mods" / "emerald-expansion" / "sdk-examples"

# Index 0 is transparent (tRNS alpha 0), as GBA sprites draw it
PUP_PALETTE = [
    (255, 0, 255),
    (40, 32, 56),
    (248, 168, 64),
    (200, 112, 40),
    (248, 232, 200),
    (248, 248, 248),
    (16, 16, 24),
    (232, 80, 96),
    (96, 168, 232),
]
PUP_SHINY = {2: (120, 200, 248), 3: (64, 128, 200), 4: (232, 248, 255), 7: (248, 160, 200)}
CARD_PALETTE = [(255, 0, 255)] + [((i * 53) % 256, (i * 97) % 256, (i * 151) % 256) for i in range(1, 16)]


def chunk(kind, body):
    return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body) & 0xFFFFFFFF)


def png_indexed(width, height, pixels, palette):
    raw = b"".join(b"\x00" + bytes(pixels[y * width : (y + 1) * width]) for y in range(height))
    return (
        b"\x89PNG\r\n\x1a\n"
        + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 3, 0, 0, 0))
        + chunk(b"PLTE", b"".join(bytes(c) for c in palette))
        + chunk(b"tRNS", b"\x00")
        + chunk(b"IDAT", zlib.compress(raw, 9))
        + chunk(b"IEND", b"")
    )


def png_rgba(width, height, colours):
    raw = b"".join(b"\x00" + b"".join(bytes(c) for c in colours[y * width : (y + 1) * width]) for y in range(height))
    return (
        b"\x89PNG\r\n\x1a\n"
        + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0))
        + chunk(b"IDAT", zlib.compress(raw, 9))
        + chunk(b"IEND", b"")
    )


def pup(back=False):
    """A round pup sitting at the bottom of a 64x64 frame: ears, body, belly, and a face unless seen from behind."""
    w = h = 64
    px = [0] * (w * h)

    def disc(cx, cy, r, colour, outline=True):
        for y in range(h):
            for x in range(w):
                d = (x - cx) ** 2 + (y - cy) ** 2
                if d <= r * r:
                    px[y * w + x] = 1 if outline and d > (r - 1.5) ** 2 else colour

    for ex in (20, 44):  # ears: triangles
        for y in range(12, 30):
            half = (y - 12) // 2
            for x in range(ex - half, ex + half + 1):
                px[y * w + x] = 1 if x in (ex - half, ex + half) or y == 29 else 3
    disc(32, 40, 20, 2)
    disc(32, 50, 10, 4 if not back else 3, outline=False)
    if not back:
        for ex in (24, 40):
            disc(ex, 36, 4, 5, outline=False)
            disc(ex + 1, 37, 2, 6, outline=False)
        disc(32, 44, 2, 7, outline=False)
        px[47 * w + 30 : 47 * w + 35] = [1] * 5
    else:
        disc(32, 22, 3, 8, outline=False)  # a tuft between the ears
    return px


def card(seed, stripes=None):
    """A two-frame 64x128 test card: bands of colours 1-15, offset in the second frame."""
    w, h = 64, 128
    px = []
    for y in range(h):
        frame = y // 64
        for x in range(w):
            if stripes == "h":
                px.append(1 + ((y // 4 + seed) % 15))
            elif stripes == "v":
                px.append(1 + ((x // 4 + seed) % 15))
            else:
                checker = ((x // 8) + (y // 8) + frame) % 2
                px.append(0 if (x < 2 or x > 61) else 1 + ((x // 8 + y // 16 + seed + checker * 7) % 15))
    return px


def icon_tiles():
    """Two 32x32 frames of 4bpp tiles: a small round face in icon palette indices 1-6, bobbing one pixel in frame 2."""
    frames = []
    for frame in range(2):
        px = [0] * (32 * 32)
        for y in range(32):
            for x in range(32):
                d = (x - 16) ** 2 + (y - 18 - frame) ** 2
                if d <= 100:
                    px[y * 32 + x] = 1 if d > 81 else 3
        for ex in (12, 20):
            px[(16 - frame) * 32 + ex] = 6
        tiles = bytearray()
        for ty in range(4):
            for tx in range(4):
                for y in range(8):
                    for x in range(0, 8, 2):
                        a = px[(ty * 8 + y) * 32 + tx * 8 + x]
                        b = px[(ty * 8 + y) * 32 + tx * 8 + x + 1]
                        tiles.append(a | b << 4)
        frames.append(bytes(tiles))
    return b"".join(frames)


def main():
    out = EXAMPLES / "asset-check" / "assets"
    rival = EXAMPLES / "asset-check-rival" / "assets"
    out.mkdir(parents=True, exist_ok=True)
    rival.mkdir(parents=True, exist_ok=True)
    front = pup()
    files = {
        out / "pixelpup-front.png": png_indexed(64, 64, front, PUP_PALETTE),
        out / "pixelpup-back.png": png_indexed(64, 64, pup(back=True), PUP_PALETTE),
        out / "pixelpup-shiny.png": png_rgba(
            64, 64, [(0, 0, 0, 0) if i == 0 else (*PUP_SHINY.get(i, PUP_PALETTE[i]), 255) for i in front]
        ),
        out / "pixelpup-icon.4bpp": icon_tiles(),
        out / "torchic-front.png": png_indexed(64, 128, card(0), CARD_PALETTE),
        out / "mudkip-front-a.png": png_indexed(64, 128, card(3, "h"), CARD_PALETTE),
        out / "wrong-size.png": png_indexed(64, 64, card(5)[: 64 * 64], CARD_PALETTE),
        rival / "torchic-front.png": png_indexed(64, 128, card(7, "v"), CARD_PALETTE),
        rival / "mudkip-front-b.png": png_indexed(64, 128, card(9, "v"), CARD_PALETTE),
    }
    for path, data in files.items():
        path.write_bytes(data)
        print(f"{path.relative_to(ROOT)}  {len(data)} bytes")


if __name__ == "__main__":
    main()
