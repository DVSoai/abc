from concurrent.futures import ThreadPoolExecutor
from copy import deepcopy
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
from threading import Thread

from project import seconds
from timeline_project import ffmpeg_tool
from timeline_render import clip_audio_filters


class AudioPreviewCache:
    def __init__(self):
        self.executor = ThreadPoolExecutor(max_workers=2)
        self.folder = None
        self.jobs = {}

    def request(self, clip):
        source = Path(clip.path).stat()
        signature = (clip.path, source.st_size, source.st_mtime_ns, clip.trim, clip.duration, clip.speed,
                     json.dumps(clip.audio_effects), json.dumps(clip.audio_tuning))
        if signature not in self.jobs:
            if self.folder is None:
                self.folder = TemporaryDirectory(prefix="rinachi-sound-", ignore_cleanup_errors=True)
            path = Path(self.folder.name) / f"{len(self.jobs)}.wav"
            self.jobs[signature] = self.executor.submit(render_audio, deepcopy(clip), path)
        return self.jobs[signature]

    def close(self):
        self.executor.shutdown(wait=False, cancel_futures=True)
        if self.folder is not None:
            Thread(target=self.cleanup, daemon=False).start()

    def cleanup(self):
        self.executor.shutdown(wait=True)
        self.folder.cleanup()


def render_audio(clip, path):
    result = subprocess.run([
        ffmpeg_tool("ffmpeg"), "-hide_banner", "-loglevel", "error", "-nostdin",
        "-ss", seconds(clip.trim), "-t", seconds(clip.source_length), "-i", clip.path,
        "-map", "0:a:0", "-af", clip_audio_filters(clip), "-c:a", "pcm_s16le", str(path),
    ], capture_output=True, encoding="utf-8", errors="replace", creationflags=subprocess.CREATE_NO_WINDOW,
        timeout=180)
    if result.returncode:
        raise RuntimeError(result.stderr.strip() or "Không chuẩn bị được tiếng xem trước.")
    return path
