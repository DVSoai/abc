from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory


def export(text, target, voice, rate):
    try:
        import edge_tts
    except ImportError:
        raise RuntimeError("Cần cài edge-tts trong Python dùng để chạy Rinachi.") from None
    try:
        with TemporaryDirectory(prefix=".tts-", dir=target.parent) as folder:
            mp3 = Path(folder) / "speech.mp3"
            wav = Path(folder) / "speech.wav"
            edge_tts.Communicate(text, voice, rate=f"{rate * 8:+d}%", connect_timeout=15, receive_timeout=30).save_sync(str(mp3))
            subprocess.run(["ffmpeg.exe", "-v", "error", "-nostdin", "-i", str(mp3), "-c:a", "pcm_s16le", str(wav)],
                           stdin=subprocess.DEVNULL, capture_output=True, check=True, timeout=120,
                           creationflags=subprocess.CREATE_NO_WINDOW)
            wav.rename(target)
    except Exception as error:
        if isinstance(error, FileExistsError):
            raise ValueError("Tệp WAV đã tồn tại. Hãy chọn tên mới.") from None
        if type(error).__name__ in ("ConnectionClosedBeforeAudio", "WebSocketError", "TimeoutError"):
            raise RuntimeError("Edge TTS đã ngắt kết nối trước khi có âm thanh. Có thể thử lại hoặc chọn nguồn Windows.") from None
        raise RuntimeError(f"Không xuất được giọng Edge TTS ({type(error).__name__}).") from None


if __name__ == "__main__":
    try:
        body, target, voice, rate = sys.argv[1:]
        export(Path(body).read_text(encoding="utf-8-sig"), Path(target), voice, int(rate))
    except (OSError, ValueError, RuntimeError) as error:
        print(str(error), file=sys.stderr)
        raise SystemExit(1)
