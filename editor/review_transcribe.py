"""Transcribe selected source ranges in the clone's bundled Whisper runtime."""
import json
import os
from pathlib import Path
import re
import subprocess
import sys


def model_directory(ai):
    def ready(directory):
        try:
            for filename in ("model.bin", "tokenizer.json", "config.json", "vocabulary.txt"):
                with (directory / filename).open("rb") as file:
                    if not file.read(1):
                        return False
        except OSError:
            return False
        return True

    variant = os.environ.get("RINACHI_WHISPER_VARIANT", "base")
    if variant not in ("base", "small", "medium"):
        raise ValueError("Model Whisper không được hỗ trợ.")
    override = os.environ.get("RINACHI_WHISPER_DIR")
    if override:
        directory = Path(override)
        if ready(directory):
            return directory
        raise FileNotFoundError(f"Thiếu model Whisper {variant} trong thư mục đã chọn.")
    local = Path(os.environ.get("RINACHI_WHISPER_MODELS") or ai / "models") / f"whisper-{variant}"
    if not ready(local):
        raise FileNotFoundError(f"Thiếu model Whisper {variant} trong thư mục Tài nguyên.")
    return local


def transcribe(ai, job):
    sys.path.insert(0, str(ai / "lib"))
    import ctranslate2
    import numpy as np
    from faster_whisper.feature_extractor import FeatureExtractor
    from tokenizers import Tokenizer

    timestamps = job.get("timestamps", False)
    directory = model_directory(ai)
    model = ctranslate2.models.Whisper(str(directory), device="cpu", compute_type="int8")
    tokenizer = Tokenizer.from_file(str(directory / "tokenizer.json"))
    extractor = FeatureExtractor()
    rows = []
    for clip in job["clips"]:
        length = round(clip["duration"] * clip["speed"])
        for offset in range(0, length, 25000):
            command = [job["ffmpeg"], "-v", "error", "-nostdin", "-ss", str((clip["trim"] + offset) / 1000),
                       "-i", clip["path"], "-t", str(min(25000, length - offset) / 1000),
                       "-map", "0:a:0", "-ac", "1", "-ar", "16000", "-f", "f32le", "-"]
            raw = subprocess.run(command, stdin=subprocess.DEVNULL, capture_output=True, check=True,
                                 creationflags=subprocess.CREATE_NO_WINDOW, timeout=60).stdout
            samples = np.frombuffer(raw, dtype="<f4")
            if samples.size < 4000 or np.sqrt(np.mean(samples * samples)) < .001:
                continue
            padded = np.pad(samples[:480000], (0, max(0, 480000 - samples.size)))
            mel = np.ascontiguousarray(extractor(padded)[None, :, :3000], dtype=np.float32)
            features = model.encode(ctranslate2.StorageView.from_array(mel))
            language = job["language"]
            language_token = f"<|{language}|>" if language else model.detect_language(features)[0][0][0]
            tokens = ["<|startoftranscript|>", language_token, "<|transcribe|>"]
            if not timestamps:
                tokens.append("<|notimestamps|>")
            prompt = [tokenizer.token_to_id(token) for token in tokens]
            result = model.generate(features, [prompt], beam_size=5, return_no_speech_prob=True)[0]
            if result.no_speech_prob >= .75:
                continue
            ids = result.sequences_ids[0]
            start = clip["start"] + round(offset / clip["speed"])
            if timestamps:
                for begin, end, text in timed_rows(tokenizer, ids, 0, round(samples.size / 16)):
                    first = start + round(begin / clip["speed"])
                    last = min(clip["start"] + clip["duration"], start + round(end / clip["speed"]))
                    if last > first:
                        rows.append((first, last, text))
            else:
                words = tokenizer.decode(ids, skip_special_tokens=True).strip()
                if words:
                    rows.append((start, words))
    return rows


def timed_rows(tokenizer, ids, offset, duration):
    rows, words, begin = [], [], 0
    for token in ids:
        timestamp = re.fullmatch(r"<\|(\d+\.\d+)\|>", tokenizer.id_to_token(token) or "")
        if not timestamp:
            words.append(token)
            continue
        end = min(duration, round(float(timestamp[1]) * 1000))
        text = tokenizer.decode(words, skip_special_tokens=True).strip()
        if text and end > begin:
            rows.append((offset + begin, offset + end, text))
        begin = max(begin, end)
        words.clear()
    text = tokenizer.decode(words, skip_special_tokens=True).strip()
    if text and duration > begin:
        rows.append((offset + begin, offset + duration, text))
    return rows


def stamp(ms):
    hours, ms = divmod(ms, 3600000)
    minutes, ms = divmod(ms, 60000)
    seconds, ms = divmod(ms, 1000)
    return f"{hours:02}:{minutes:02}:{seconds:02},{ms:03}"


def export_speech(ai, source, output, language):
    ffmpeg = "ffmpeg.exe"
    info = subprocess.run(["ffprobe.exe", "-v", "error", "-show_entries", "format=duration", "-of",
                           "default=noprint_wrappers=1:nokey=1", str(source)], stdin=subprocess.DEVNULL,
                          capture_output=True, check=True, creationflags=subprocess.CREATE_NO_WINDOW, timeout=30)
    duration = round(float(info.stdout.strip()) * 1000)
    job = {"ffmpeg": ffmpeg, "language": language, "timestamps": True,
           "clips": [{"path": str(source), "trim": 0, "start": 0, "duration": duration, "speed": 1}]}
    rows = transcribe(ai, job)
    text = "\n\n".join(f"{i}\n{stamp(begin)} --> {stamp(end)}\n{line}" for i, (begin, end, line) in enumerate(rows, 1))
    with output.open("x", encoding="utf-8") as file:
        file.write(text + "\n" if text else "")


if __name__ == "__main__":
    try:
        if sys.argv[1] == "--srt":
            ai, source, output = map(Path, sys.argv[2:5])
            export_speech(ai, source, output, sys.argv[5])
        else:
            ai, input_file, output_file = map(Path, sys.argv[1:])
            rows = transcribe(ai, json.loads(input_file.read_text(encoding="utf-8")))
            output_file.write_text(json.dumps(rows, ensure_ascii=False), encoding="utf-8")
    except (OSError, ValueError, RuntimeError, subprocess.SubprocessError) as error:
        print(str(error), file=sys.stderr)
        raise SystemExit(1)
