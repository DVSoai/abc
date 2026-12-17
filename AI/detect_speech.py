"""Run the release's Silero VAD and write detected speech intervals as TSV."""
import argparse
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent
sys.path.insert(0, str(ROOT / "lib"))
import numpy as np
from faster_whisper.vad import get_speech_timestamps


def detect(input_path):
    decoded = subprocess.run(
        ["ffmpeg", "-nostdin", "-v", "error", "-i", str(input_path),
         "-vn", "-ac", "1", "-ar", "16000", "-f", "f32le", "pipe:1"],
        capture_output=True, check=True)
    audio = np.frombuffer(decoded.stdout, dtype="<f4")
    return [(item["start"] / 16000, item["end"] / 16000)
            for item in get_speech_timestamps(audio)]


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    segments = detect(args.input)
    with args.output.open("x", encoding="utf-8") as report:
        report.write("start_s\tend_s\n")
        for start, end in segments:
            report.write(f"{start:.3f}\t{end:.3f}\n")
    print(len(segments))
