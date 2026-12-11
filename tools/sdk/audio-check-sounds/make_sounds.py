"""Writes the original sounds of the audio-check and audio-check-rival example mods.

Each sound is a pure tone at its own frequency, so the AudioCheck verification can tell from the host's recorded output which
one plays (ADMG-101's check_audio_tap.py):

- audio-check/assets/theme.ogg: 1000 Hz, 2 s at 32000 Hz, looping from 0.5 s to its end (LOOPSTART=16000, LOOPLENGTH=48000);
- audio-check-rival/assets/rival-theme.ogg: 1500 Hz, the same length and loop;
- audio-check/assets/chime.wav: 2500 Hz, 0.4 s at 22050 Hz, 16-bit;
- audio-check/assets/cry.wav: 3000 Hz, 0.6 s at 22050 Hz, 16-bit.

The tones start and end with 10 ms ramps; the looping themes are whole periods, so their loops are seamless. The Ogg files are
encoded by ffmpeg's libvorbis (ffmpeg on PATH). Run from anywhere:

    python make_sounds.py
"""

import math
import pathlib
import struct
import subprocess
import tempfile

EXAMPLES = pathlib.Path(__file__).resolve().parents[3] / "mods" / "emerald-expansion" / "sdk-examples"


def tone(frequency: float, rate: int, seconds: float, amplitude: float, ramps: bool) -> list[int]:
    count = round(rate * seconds)
    ramp = round(rate * 0.01)
    samples = []
    for i in range(count):
        gain = min(1.0, i / ramp, (count - 1 - i) / ramp) if ramps else 1.0
        samples.append(round(32767 * amplitude * gain * math.sin(2 * math.pi * frequency * i / rate)))
    return samples


def wav(samples: list[int], rate: int) -> bytes:
    data = struct.pack(f"<{len(samples)}h", *samples)
    header = (
        b"RIFF"
        + struct.pack("<I", 36 + len(data))
        + b"WAVEfmt "
        + struct.pack("<IHHIIHH", 16, 1, 1, rate, rate * 2, 2, 16)
    )
    return header + b"data" + struct.pack("<I", len(data)) + data


def ogg(samples: list[int], rate: int, path: pathlib.Path, loop_start: int, loop_length: int) -> None:
    with tempfile.TemporaryDirectory() as folder:
        source = pathlib.Path(folder) / "tone.wav"
        source.write_bytes(wav(samples, rate))
        subprocess.run(
            [
                "ffmpeg",
                "-y",
                "-loglevel",
                "error",
                "-i",
                str(source),
                "-c:a",
                "libvorbis",
                "-q:a",
                "5",
                "-map_metadata",
                "-1",
                "-metadata",
                f"LOOPSTART={loop_start}",
                "-metadata",
                f"LOOPLENGTH={loop_length}",
                "-fflags",
                "+bitexact",
                "-flags:a",
                "+bitexact",
                str(path),
            ],
            check=True,
        )


def main() -> None:
    check = EXAMPLES / "audio-check" / "assets"
    rival = EXAMPLES / "audio-check-rival" / "assets"
    check.mkdir(parents=True, exist_ok=True)
    rival.mkdir(parents=True, exist_ok=True)
    # Whole periods at 32000 Hz (32 and 64/3 samples): 2 s of each tone, looping its last 1.5 s
    ogg(tone(1000, 32000, 2.0, 0.3, ramps=False), 32000, check / "theme.ogg", 16000, 48000)
    ogg(tone(1500, 32000, 2.0, 0.3, ramps=False), 32000, rival / "rival-theme.ogg", 16000, 48000)
    (check / "chime.wav").write_bytes(wav(tone(2500, 22050, 0.4, 0.4, ramps=True), 22050))
    (check / "cry.wav").write_bytes(wav(tone(3000, 22050, 0.6, 0.4, ramps=True), 22050))
    for path in sorted([*check.iterdir(), *rival.iterdir()]):
        print(path, path.stat().st_size)


if __name__ == "__main__":
    main()
