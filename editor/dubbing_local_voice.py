"""Local dubbing voices use the clone's resources and the shared local TTS runner."""

import os
from pathlib import Path
import subprocess
import sys
import json
from functools import lru_cache

from studio_preferences import preference

ENGINES = {
    "vieneu": "VieNeu-TTS v3 Turbo",
    "chatterbox": "Chatterbox đa ngôn ngữ",
    "piper": "Piper · tiếng Việt",
    "kokoro": "Kokoro v1.1 INT8",
}


@lru_cache(maxsize=1)
def vieneu_catalog():
    return json.loads(Path(__file__).with_name("vieneu_voice_catalog.json").read_text(encoding="utf-8"))


def model_directory(engine):
    configured = preference("models-directory")
    root = Path(configured).expanduser() if configured and Path(configured).is_dir() else Path(__file__).resolve().parents[1] / "AI" / "models"
    return root / ("piper-vi" if engine == "piper" else engine)


def choices(engine):
    def record(name, voice, language):
        return {"name": name, "id": voice, "language": language}
    if engine == "piper":
        return [record("VAIS1000 · tiếng Việt", "vi_VN-vais1000-medium", "vi")]
    if engine == "vieneu":
        metadata = vieneu_catalog()
        return ([record("Giọng mặc định của VieNeu", "", lang) for lang in ("vi", "en")] +
                [record(item["label"], "__vieneu_style__:" + item["id"], "vi") for item in metadata["styles"]] +
                [dict(record(f"{name} · {description}", "__vieneu_preset__:" + name, "vi"), description=description)
                 for name, description in metadata["presets"]] +
                [record("Adam", "__vieneu_preset__:Adam", "en")])
    if engine == "chatterbox":
        languages = ("en", "zh", "ja", "ko", "fr", "de", "es", "it", "pt", "ru", "hi")
        return [record("Giọng gốc Chatterbox", lang, lang) for lang in languages]
    variants = [("0", "Maple", "en"), ("1", "Sol", "en"), ("2", "Vale", "en"), ("3", "ZF 001", "zh"),
                ("5", "ZF 003", "zh"), ("14", "ZF 021", "zh"), ("58", "ZM 009", "zh"), ("74", "ZM 037", "zh"),
                ("102", "ZM 100", "zh")]
    if (model_directory(engine) / "kokoro-v1.1-zh.int8.onnx").is_file():
        variants = [("af_heart", "Heart", "en"), ("am_michael", "Michael", "en"),
                    ("zf_001", "ZF 001", "zh"), ("zm_001", "ZM 001", "zh")]
    return [record(name, voice, lang) for voice, name, lang in variants]


def synthesize_local(words, options, directory):
    target = directory / "local-voice.wav"
    engine = options.engine
    models = model_directory(engine)
    if not models.is_dir():
        raise FileNotFoundError(f"Thiếu {ENGINES[engine]}. Kiểm tra Tài nguyên của clone.")
    if engine == "piper":
        model = models / "vi_VN-vais1000-medium.onnx"
        if not model.is_file() or not model.with_suffix(".onnx.json").is_file():
            raise FileNotFoundError("Thiếu giọng Piper VAIS1000 trong Tài nguyên của clone.")
        args = ["piper.exe", "--model", str(model), "--output_file", str(target)]
        payload = words + "\n"
    else:
        reference = ""
        if engine in ("vieneu", "chatterbox"):
            if getattr(options,"configured_pacing",False):
                reference = options.reference_audio
            elif preference("voiceover-reference-enabled")=="1":
                reference = preference("voiceover-reference")
        if reference and not Path(reference).is_file():
            raise FileNotFoundError("Không tìm thấy tệp giọng mẫu đã chọn.")
        args = [sys.executable, "-B", "-X", "utf8", str(Path(__file__).with_name("studio_tts.py"))]
        payload = json.dumps(dict(engine=engine, text=words, target=str(target), voice=options.voice,
                                  service=str(models), reference=reference), ensure_ascii=False)
    env = dict(os.environ, HF_HUB_OFFLINE="1", TRANSFORMERS_OFFLINE="1",
               HF_HOME=str(models / ".hf"), HF_HUB_CACHE=str(models / "hub"),
               TRANSFORMERS_CACHE=str(models / ".transformers"), TORCH_HOME=str(models / ".torch"))
    completed = subprocess.run(args, input=payload, encoding="utf-8", capture_output=True,
                               env=env, timeout=180, creationflags=subprocess.CREATE_NO_WINDOW)
    if completed.returncode:
        raise RuntimeError(completed.stderr.strip() or "Giọng cục bộ không tạo được âm thanh.")
    if not target.is_file():
        raise RuntimeError("Giọng cục bộ không trả về tệp WAV.")
    return target
