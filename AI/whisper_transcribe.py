"""Local Vietnamese Whisper Base transcription with CTranslate2 on CPU."""
import argparse
import os
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent
sys.path.insert(0, str(ROOT / "lib"))
import ctranslate2
import numpy as np
from tokenizers import Tokenizer
from faster_whisper.feature_extractor import FeatureExtractor


def transcribe(source, directory):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-nostdin", "-i", str(source),
                          "-vn", "-ac", "1", "-ar", "16000", "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    samples = np.frombuffer(raw, dtype="<f4")
    model = ctranslate2.models.Whisper(str(directory), device="cpu", compute_type="int8")
    tokenizer = Tokenizer.from_file(str(directory / "tokenizer.json"))
    prompt = [tokenizer.token_to_id(token) for token in
              ("<|startoftranscript|>", "<|vi|>", "<|transcribe|>", "<|notimestamps|>")]
    extractor = FeatureExtractor()
    lines = []
    for offset in range(0, samples.size, 480000):
        clip = samples[offset:offset + 480000]
        mel = extractor(np.pad(clip, (0, 480000 - clip.size)))[:, :3000]
        batch = np.ascontiguousarray(mel[None], dtype=np.float32)
        result = model.generate(ctranslate2.StorageView.from_array(batch), [prompt], beam_size=5)[0]
        lines.append(tokenizer.decode(result.sequences_ids[0], skip_special_tokens=True).strip())
    return "\n".join(lines)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("input", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    model = Path(os.environ["RINACHI_WHISPER_DIR"]) if os.environ.get("RINACHI_WHISPER_DIR") else ROOT / "models" / "whisper-base"
    if not (model / "model.bin").is_file():
        parser.exit(1, "Whisper Base is missing. Place its CTranslate2 files in AI/models/whisper-base.\n")
    text = transcribe(args.input, model)
    with args.output.open("x", encoding="utf-8") as output:
        output.write(text + "\n")

