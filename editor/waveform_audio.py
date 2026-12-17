"""Read only the audio needed around the playhead and cache its spectrum."""

from collections import OrderedDict
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import subprocess

import numpy as np

from timeline_project import ffmpeg_tool, property_value
from waveform_presets import SILENCE


RATE = 24000
WINDOW = 2048
STEP_MS = 20
CHUNK_MS = 8000
HOP = RATE * STEP_MS // 1000
WINDOW_FUNCTION = np.hanning(WINDOW).astype(np.float32)
BINS = np.geomspace(55., RATE * .48, num=len(SILENCE)) * WINDOW / RATE


def analyze_chunk(path, start):
    preroll = min(start, 1000 * (WINDOW // 2) // RATE)
    command = [ffmpeg_tool("ffmpeg"), "-v", "error", "-nostdin", "-ss", f"{(start - preroll) / 1000:.3f}",
               "-i", str(path), "-t", f"{(CHUNK_MS + preroll) / 1000 + WINDOW / RATE:.4f}", "-map", "0:a:0",
               "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"]
    result = subprocess.run(command, stdin=subprocess.DEVNULL, capture_output=True, timeout=30,
                            creationflags=subprocess.CREATE_NO_WINDOW, check=True)
    samples = np.frombuffer(result.stdout, dtype="<f4")
    count = CHUNK_MS // STEP_MS + 1
    left = WINDOW // 2 - round(preroll * RATE / 1000)
    right = max(0, (count - 1) * HOP + WINDOW - (left + samples.size))
    padded = np.pad(samples, (left, right))
    frames = np.lib.stride_tricks.sliding_window_view(padded, WINDOW)[::HOP][:count]
    magnitude = np.abs(np.fft.rfft(frames * WINDOW_FUNCTION, axis=1)) * (16 / WINDOW)
    lower = BINS.astype(int)
    peaks = magnitude[:, lower] + (magnitude[:, lower + 1] - magnitude[:, lower]) * (BINS - lower)
    return np.clip(peaks ** .65 * 255, 0, 255).astype(np.uint8)


class SpectrumCache:
    def __init__(self, notify=None):
        self.chunks = OrderedDict()
        self.notify = notify
        self.pool = ThreadPoolExecutor(max_workers=2) if notify else None
        self.closed = False

    def at(self, path, position):
        start = int(max(position, 0)) // CHUNK_MS * CHUNK_MS
        try:
            info = Path(path).stat()
        except OSError:
            return SILENCE
        key = (path, info.st_mtime_ns, info.st_size, start)
        if key not in self.chunks:
            if len(self.chunks) >= 16:
                _, evicted = self.chunks.popitem(last=False)
                if self.pool:
                    evicted.cancel()
            if self.pool:
                result = self.pool.submit(analyze_chunk, path, start)
                self.chunks[key] = result
                result.add_done_callback(self.completed)
            else:
                try:
                    self.chunks[key] = analyze_chunk(path, start)
                except (OSError, ValueError, subprocess.SubprocessError):
                    self.chunks[key] = None
        self.chunks.move_to_end(key)
        values = self.chunks[key]
        if self.pool:
            if not values.done():
                return SILENCE
            try:
                values = values.result()
            except (OSError, ValueError, subprocess.SubprocessError):
                return SILENCE
        if values is None:
            return SILENCE
        index = max(0, round((position - start) / STEP_MS))
        return values[min(index, len(values) - 1)] / 255.

    def completed(self, future):
        if not self.closed and not future.cancelled():
            self.notify()

    def close(self):
        self.closed = True
        if self.pool:
            self.pool.shutdown(wait=False, cancel_futures=True)
        self.chunks.clear()


def spectrum_for(project, waveform, position, analyzer):
    if not waveform.audio_id:
        return None
    source = next((clip for clip in project.clips if clip.id == waveform.audio_id and clip.has_audio), None)
    if source is None or analyzer is None or not source.start <= position < source.end:
        return SILENCE
    track = project.find_track(source.track)
    if source.muted or track.muted or not track.visible:
        return SILENCE
    local = position - source.start
    gain = track.gain * property_value(source, "volume", local)
    return tuple(min(1., level * gain) for level in analyzer.at(source.path, source.source_position(local)))
