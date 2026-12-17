"""Synthesize a raw audio file for the desktop TTS workbench."""
import asyncio
import json
import os
from pathlib import Path
import random
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory


def edge_voices():
    import edge_tts

    async def load():
        return await asyncio.wait_for(edge_tts.list_voices(), timeout=25)

    return [{"id": item["ShortName"], "name": item.get("DisplayName") or item["FriendlyName"].split(" - ", 1)[0],
             "language": item["Locale"], "gender": item.get("Gender", "")}
            for item in sorted(asyncio.run(load()), key=lambda item: (not item["Locale"].startswith("vi"), item["Locale"], item["ShortName"]))]


def google_translate_speech(body, target, language):
    runtime = Path(__file__).resolve().parent.parent / "AI" / "tts-lib"
    if runtime.is_dir():
        sys.path.insert(0, str(runtime))
    try:
        from gtts import gTTS
        from gtts.tts import gTTSError
    except ImportError:
        raise RuntimeError("Thiếu thư viện gTTS của Google Dịch trong môi trường TTS.") from None
    try:
        gTTS(body, lang=language, timeout=(8, 25)).save(str(target))
    except gTTSError:
        raise RuntimeError("Google Dịch TTS không trả được âm thanh. Hãy kiểm tra kết nối.") from None


def local_speech(engine, body, target, voice, config):
    directory = Path(config["service"]).resolve()
    os.environ["HF_HUB_OFFLINE"] = "1"
    os.environ["TRANSFORMERS_OFFLINE"] = "1"
    try:
        if engine == "vieneu":
            if (directory / "hub").is_dir():
                os.environ["HF_HUB_CACHE"] = str(directory / "hub")
            from vieneu import Vieneu

            graph = next((root for root in (directory / "onnx_int8", directory / "onnx_update", directory)
                          if (root / "vieneu_prefill.onnx").is_file()), None)
            if graph is None:
                raise ValueError("Chưa có tài nguyên ONNX VieNeu-TTS v3 Turbo.")
            tts = Vieneu(mode="v3turbo", backbone_repo=str(directory), onnx_dir=str(graph), backend="onnx", device="cpu")
            synthesize_vieneu_voice(tts, body, target, voice, config.get("reference"))
        elif engine == "chatterbox":
            from chatterbox.mtl_tts import ChatterboxMultilingualTTS
            import torchaudio

            tts = ChatterboxMultilingualTTS.from_local(directory, device="cpu")
            if config.get("randomVoice") and not config.get("reference"):
                import torch
                torch.manual_seed(random.SystemRandom().randrange(2**31))
            wave = tts.generate(body, language_id=voice or "en", audio_prompt_path=config.get("reference") or None)
            torchaudio.save(str(target), wave, tts.sr)
        elif (directory / "model.int8.onnx").is_file():
            import sherpa_onnx
            import soundfile as sf

            asset = lambda name: str(directory / name)
            kokoro = sherpa_onnx.OfflineTtsKokoroModelConfig(
                model=asset("model.int8.onnx"), voices=asset("voices.bin"), tokens=asset("tokens.txt"),
                lexicon=",".join(asset(name) for name in ("lexicon-us-en.txt", "lexicon-zh.txt")),
                data_dir=asset("espeak-ng-data"),
            )
            options = sherpa_onnx.OfflineTtsConfig(
                model=sherpa_onnx.OfflineTtsModelConfig(kokoro=kokoro, provider="cpu", num_threads=2),
                rule_fsts=",".join(asset(name) for name in ("phone-zh.fst", "date-zh.fst", "number-zh.fst")),
                max_num_sentences=2,
            )
            tts = sherpa_onnx.OfflineTts(options)
            sid = int(voice) if voice.isdecimal() else {"af_heart": 0, "am_michael": 1, "zf_001": 3}.get(voice, 0)
            audio = tts.generate(body, sid=sid)
            if len(audio.samples) == 0:
                raise ValueError("Kokoro không tạo được âm thanh.")
            sf.write(target, audio.samples, audio.sample_rate)
        else:
            from kokoro_onnx import Kokoro
            import soundfile as sf

            model = directory / "kokoro-v1.1-zh.int8.onnx"
            voices = directory / "voices-v1.1-zh.bin"
            if not model.is_file() or not voices.is_file():
                raise ValueError("Chưa có model và gói giọng Kokoro v1.1 INT8.")
            tts = Kokoro(str(model), str(voices))
            language = "cmn" if voice.startswith("z") else "en-us"
            samples, rate = tts.create(body, voice=voice, lang=language)
            sf.write(target, samples, rate)
    except ImportError:
        raise RuntimeError(f"Chưa có bộ chạy Python của model {engine}.") from None


def synthesize_vieneu_voice(tts, body, target, voice, reference=None):
    preset_prefix, style_prefix = "__vieneu_preset__:", "__vieneu_style__:"
    if voice=="__vieneu_random__":
        choices=[voice_id for _,voice_id in tts.list_preset_voices()]
        if not choices:
            raise ValueError("Không có giọng preset VieNeu trong model cục bộ.")
        voice=preset_prefix+random.choice(choices)
    if not voice.startswith((preset_prefix, style_prefix)):
        tts.save(tts.infer(body, voice=voice or None, ref_audio=reference or None), str(target))
        return
    voice_type, identifier = voice.split(":", 1)
    filters = []
    if voice_type + ":" == style_prefix:
        from dubbing_local_voice import vieneu_catalog
        style = next((item for item in vieneu_catalog()["styles"] if item["id"] == identifier), None)
        if style is None:
            raise ValueError("Phong cách VieNeu đã chọn không có trong danh mục clone.")
        identifier, filters = style["base_voice"], style["filters"]
    if not any(voice_id == identifier for _, voice_id in tts.list_preset_voices()):
        raise ValueError(f"Giọng {identifier} không có trong runtime VieNeu cục bộ.")
    audio = tts.infer(body, voice=identifier)
    if not filters:
        tts.save(audio, str(target))
        return
    ffmpeg = shutil.which("ffmpeg.exe")
    if ffmpeg is None:
        raise RuntimeError("Cần FFmpeg để áp dụng phong cách VieNeu.")
    with TemporaryDirectory(dir=target.parent, prefix="vieneu-") as scratch:
        raw = Path(scratch) / "voice.wav"
        tts.save(audio, str(raw))
        result = subprocess.run([ffmpeg, "-v", "error", "-nostdin", "-y", "-i", str(raw),
                                 "-af", ",".join(filters), str(target)],
                                capture_output=True, encoding="utf-8", timeout=90,
                                creationflags=subprocess.CREATE_NO_WINDOW)
        if result.returncode!=0:
            raise RuntimeError(result.stderr.strip() or "Không áp dụng được phong cách VieNeu.")


def synthesize(config):
    body = config["text"]
    target = Path(config["target"])
    voice = config["voice"]
    engine = config["engine"]
    if engine == "edge":
        try:
            import edge_tts
        except ImportError:
            raise RuntimeError("Thiếu thư viện edge-tts trong Python.") from None
        edge_tts.Communicate(body, voice, connect_timeout=15, receive_timeout=30).save_sync(str(target))
        return
    if engine == "google" and voice in ("vi", "en", "zh-CN"):
        google_translate_speech(body, target, voice)
        return
    if engine in ("vieneu", "chatterbox", "kokoro"):
        local_speech(engine, body, target, voice, config)
        return
    if engine == "capcut":
        from capcut_stream import synthesize as capcut_synthesize
        def report(index, total, attempt):
            print(f"CapCut · Đoạn {index}/{total} · Lần {attempt}/3", flush=True)
        asyncio.run(capcut_synthesize(config.get("service") or "", voice, body, target, report))
        return
    if engine != "google":
        raise ValueError("Nguồn giọng không được hỗ trợ.")
    from review_providers import google_audio
    audio = google_audio(voice, body)
    with target.open("xb") as output:
        output.write(audio)


if __name__ == "__main__":
    try:
        if sys.argv[1:] == ["--edge-voices"]:
            print(json.dumps(edge_voices(), ensure_ascii=False))
        else:
            synthesize(json.loads(sys.stdin.read().lstrip("\ufeff")))
    except Exception as error:
        print(str(error) if isinstance(error, (ValueError, RuntimeError)) else "Không tạo được giọng (" + type(error).__name__ + ").", file=sys.stderr)
        raise SystemExit(1)
