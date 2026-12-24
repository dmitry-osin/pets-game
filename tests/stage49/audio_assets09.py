"""Verify the shipped event audio or prepare it once in a new directory."""
import argparse
from pathlib import Path
import math
import re
import subprocess
import wave

GAME = Path(__file__).resolve().parents[2] / 'game' / 'audio'
MUSIC_SECONDS = (19.7, 8, 1.9, 9.8, 9.8, 9.8, 6.8, 3.3, 6.2)


def levels(ffmpeg, path):
    scan = subprocess.run([ffmpeg, '-nostdin', '-hide_banner', '-i', path,
                           '-af', 'ebur128=peak=true', '-f', 'null', '-'],
                          check=True, capture_output=True)
    stats = scan.stderr.decode('utf-8', 'replace').split('Summary:')[-1]
    loudness = re.search(r'I:\s+(-?[\d.]+) LUFS', stats)
    peak = re.search(r'Peak:\s+(-?[\d.]+) dBFS', stats)
    if not loudness or not peak or float(loudness[1]) < -55:
        raise ValueError(f'Silent or unreadable clip: {path.name}')
    return float(loudness[1]), float(peak[1])


def prepare(ffmpeg, source, dest, music, seconds):
    loudness, peak = levels(ffmpeg, source)
    target = -20.5 if music else -23.5
    gain = min(target - loudness, -5 - peak)
    filters = [f'volume={gain:.2f}dB']
    if music:
        # The second wake take starts with 0.37 seconds of silence.
        start = .30 if dest.stem == 'M03' else 0
        fade = .48 if dest.stem == 'M03' else .17
        filters.extend([f'atrim=start={start}:duration={seconds}', 'asetpts=PTS-STARTPTS',
                        f'afade=t=out:st={seconds-fade}:d={fade}'])
    codec = ['-c:a', 'libvorbis', '-q:a', '5'] if music else ['-c:a', 'pcm_s16le']
    dest.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run([ffmpeg, '-nostdin', '-v', 'error', '-n', '-i', source, '-map_metadata', '-1',
                    '-af', ','.join(filters), '-ar', '48000', '-ac', '2' if music else '1',
                    *codec, dest], check=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--ffmpeg', default='ffmpeg')
    parser.add_argument('--originals', type=Path)
    parser.add_argument('--output', type=Path)
    args = parser.parse_args()
    if bool(args.originals) != bool(args.output) or (args.output and args.output.exists()):
        parser.error('For conversion give both --originals and a new --output folder')
    for prefix, count in [('N', 23), ('H', 13), ('M', 9)]:
        music = prefix == 'M'
        for i in range(1, count+1):
            key = f'{prefix}{i:02}'
            rel = f'music/{key}.ogg' if music else f'narration/{key}.wav'
            dest = (args.output or GAME) / rel
            seconds = MUSIC_SECONDS[i-1] if music else None
            if args.originals:
                source = 'M03b.wav' if key == 'M03' else key + ('.wav' if music else '.mp3')
                prepare(args.ffmpeg, args.originals / source, dest, music, seconds)
            loudness, peak = levels(args.ffmpeg, dest)
            if peak > -3 or not math.isclose(loudness, -20.5 if music else -23.5, abs_tol=2):
                raise ValueError(f'{key}: {loudness} LUFS, {peak} dBTP')
            if not music:
                with wave.open(str(dest), 'rb') as wav:
                    if wav.getparams()[:3] != (1, 2, 48000):
                        raise ValueError(f'Bad speech format: {dest}')
                    seconds = wav.getnframes() / wav.getframerate()
            print(f'{key} {seconds:.3f}s {loudness:.1f} LUFS {peak:.1f} dBTP')
    print('PASS 45 event clips')


if __name__ == '__main__':
    main()
