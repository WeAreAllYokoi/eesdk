"""Practical provenance checks for a mod package: does it carry bytes of the game's ROM?

python -I tools/sdk/check_mod_provenance.py <mod.zip | mod folder> --rom <the player's own ROM> [--window 32]

What it checks, against the local ROM (which is never copied or written anywhere):
  1. Verbatim copies: any run of --window bytes (default 32, one 16-colour palette) of a package file that appears in the ROM at a
     --window/2-byte boundary. A copied run of 1.5x the window or longer is always found. Windows of one or two byte
     values (padding, blank tiles) are skipped: they match any ROM.
  2. Converted pictures: each PNG in the package is converted the way the runtime converts it (4bpp tiles when it has at
     most 16 colours, else 8bpp, and its 15-bit palette), and the result is searched for in the ROM the same way. This
     finds an extracted icon, palette or footprint (searched for whole, at any offset, up to 4 KiB), and a picture whose
     tiles the ROM keeps uncompressed.

What it cannot see (so a clean result is not proof): pictures the ROM keeps compressed (LZ77 or smol: most Pokémon and
trainer pictures), extractions that were recoloured, redrawn, scaled, shifted or re-arranged, data shorter than the window,
and anything outside the package (downloads at run time). The checks catch the common
mistakes of copying game files into a mod.

Exit code: 0 no finding, 1 findings (listed), 2 bad arguments.
"""

import argparse
import pathlib
import struct
import sys
import zipfile
import zlib


def files_of(package):
    path = pathlib.Path(package)
    if path.is_dir():
        for f in sorted(path.rglob("*")):
            if f.is_file():
                yield f.relative_to(path).as_posix(), f.read_bytes()
    else:
        with zipfile.ZipFile(path) as z:
            for name in sorted(z.namelist()):
                if not name.endswith("/"):
                    yield name, z.read(name)


def plain(window_bytes):
    return len(set(window_bytes)) <= 2


def index_rom(rom, window):
    step = window // 2
    index = {}
    for i in range(0, len(rom) - window + 1, step):
        chunk = rom[i : i + window]
        if not plain(chunk):
            index.setdefault(chunk, i)
    return index


def find(data, index, window):
    hits = []
    i = 0
    while i + window <= len(data):
        chunk = data[i : i + window]
        offset = None if plain(chunk) else index.get(chunk)
        if offset is not None:
            hits.append((i, offset))
            i += window
        else:
            i += 1
    return hits


def decode_png(data):
    """Indexed or 8-bit truecolour/greyscale PNG to (width, height, indices, palette as (r, g, b)); None if not a PNG."""
    if not data.startswith(b"\x89PNG\r\n\x1a\n"):
        return None
    pos, idat, palette, header = 8, b"", None, None
    while pos + 8 <= len(data):
        length, kind = struct.unpack(">I4s", data[pos : pos + 8])
        body = data[pos + 8 : pos + 8 + length]
        if kind == b"IHDR":
            header = struct.unpack(">IIBBBBB", body)
        elif kind == b"PLTE":
            palette = [tuple(body[i : i + 3]) for i in range(0, len(body), 3)]
        elif kind == b"IDAT":
            idat += body
        elif kind == b"IEND":
            break
        pos += 12 + length
    if header is None:
        return None
    width, height, depth, colour, _, _, interlace = header
    if interlace or depth == 16:
        return None
    channels = {0: 1, 2: 3, 3: 1, 4: 2, 6: 4}[colour]
    stride = (width * channels * depth + 7) // 8
    bpp = max(1, channels * depth // 8)
    raw = zlib.decompress(idat)
    rows, previous = [], bytearray(stride)
    for y in range(height):
        f, line = raw[y * (stride + 1)], bytearray(raw[y * (stride + 1) + 1 : (y + 1) * (stride + 1)])
        for x in range(stride):
            a = line[x - bpp] if x >= bpp else 0
            b = previous[x]
            c = previous[x - bpp] if x >= bpp else 0
            if f == 1:
                line[x] = (line[x] + a) & 255
            elif f == 2:
                line[x] = (line[x] + b) & 255
            elif f == 3:
                line[x] = (line[x] + ((a + b) >> 1)) & 255
            elif f == 4:
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                line[x] = (line[x] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        rows.append(bytes(line))
        previous = line
    if colour == 3:
        indices = []
        for row in rows:
            for x in range(width):
                bit = x * depth
                indices.append((row[bit // 8] >> (8 - depth - bit % 8)) & ((1 << depth) - 1))
        return width, height, indices, palette or []
    order, indices = {}, []
    pixels = []
    for row in rows:
        for x in range(width):
            px = row[x * channels : (x + 1) * channels]
            rgba = (
                (px[0], px[0], px[0], 255 if channels == 1 else px[1])
                if channels <= 2
                else (px[0], px[1], px[2], 255 if channels == 3 else px[3])
            )
            pixels.append((0, 0, 0, 0) if rgba[3] == 0 else rgba)
    first = (0, 0, 0, 0) if (0, 0, 0, 0) in pixels else pixels[0]
    order[first] = 0
    for p in pixels:
        order.setdefault(p, len(order))
    indices = [order[p] for p in pixels]
    palette = [p[:3] for p, _ in sorted(order.items(), key=lambda kv: kv[1])]
    return width, height, indices, palette


def gba_forms(image):
    width, height, indices, palette = image
    forms = {}
    if width % 8 == 0 and height % 8 == 0 and indices and max(indices) < 256:
        bpp = 4 if max(indices) < 16 else 8
        tiles = bytearray()
        for ty in range(height // 8):
            for tx in range(width // 8):
                for y in range(8):
                    row = indices[(ty * 8 + y) * width + tx * 8 : (ty * 8 + y) * width + tx * 8 + 8]
                    if bpp == 8:
                        tiles += bytes(row)
                    else:
                        tiles += bytes(row[x] | row[x + 1] << 4 for x in range(0, 8, 2))
        forms[f"{bpp}bpp tiles"] = bytes(tiles)
    colours = 16 if indices and max(indices) < 16 else 256
    pal = bytearray()
    for i in range(colours):
        r, g, b = palette[i] if i < len(palette) else (0, 0, 0)
        pal += struct.pack("<H", (r >> 3) | (g >> 3) << 5 | (b >> 3) << 10)
    forms["palette"] = bytes(pal)
    return forms


def main():
    parser = argparse.ArgumentParser(description="Practical provenance checks for a mod package.")
    parser.add_argument("package")
    parser.add_argument("--rom", required=True)
    parser.add_argument("--window", type=int, default=32)
    args = parser.parse_args()
    if args.window < 16 or args.window % 2:
        print("--window is an even number of at least 16 bytes", file=sys.stderr)
        return 2
    rom = pathlib.Path(args.rom).read_bytes()
    index = index_rom(rom, args.window)
    findings = 0
    checked = 0
    for name, data in files_of(args.package):
        checked += 1
        for start, offset in find(data, index, args.window):
            findings += 1
            print(
                f"{name}: bytes {start}-{start + args.window - 1} are the ROM's bytes at 0x{0x08000000 + offset:08X} (copied verbatim)"
            )
        image = decode_png(data) if name.lower().endswith(".png") else None
        if image:
            for form, bytes_ in gba_forms(image).items():
                if plain(bytes_):
                    continue
                # Small forms (a palette, an icon) are searched for whole, at any offset; larger ones by window
                exact = rom.find(bytes_) if len(bytes_) <= 4096 else -1
                hits = [] if exact >= 0 else find(bytes_, index, args.window)
                if exact >= 0 or hits:
                    findings += 1
                    where = exact if exact >= 0 else hits[0][1]
                    print(f"{name}: its {form} match the ROM at 0x{0x08000000 + where:08X}: extracted game graphics")
    print(
        f"{checked} file(s) checked against the ROM ({len(rom)} bytes, {args.window}-byte windows): {findings} finding(s)."
    )
    print(
        "Not detectable here: graphics the ROM keeps compressed, edited or re-arranged extractions, data under the window size."
    )
    return 1 if findings else 0


if __name__ == "__main__":
    sys.exit(main())
