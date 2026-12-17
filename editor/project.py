from __future__ import annotations

from dataclasses import dataclass
from decimal import Decimal, InvalidOperation
from pathlib import Path
import os
import shutil
import subprocess
from tempfile import NamedTemporaryFile, TemporaryDirectory

from effects_engine import VIDEO_EFFECTS, build_video_filter_chain, layer_gain_filter

LEGACY = "RINACHI-CLONE-VIDEO-1"
FORMAT = "RINACHI-CLONE-VIDEO-2"
EFFECT_IDS = frozenset(effect.id for effect in VIDEO_EFFECTS)


@dataclass
class Project:
    name: str
    source: Path
    trim: bool = False
    start_ms: int = 0
    end_ms: int = 1000
    effect: str = ""
    volume: int = 100

    def validate(self):
        if not self.name.strip() or "\n" in self.name or "\r" in self.name or not self.source.is_absolute():
            raise ValueError("Tên dự án hoặc đường dẫn clip không hợp lệ.")
        if not all(0 <= time <= 86400000 for time in (self.start_ms, self.end_ms)):
            raise ValueError("Mốc cắt phải nằm trong khoảng 0 đến 24 giờ.")
        if self.trim and self.end_ms <= self.start_ms:
            raise ValueError("Mốc kết thúc phải sau mốc bắt đầu.")
        if self.effect not in EFFECT_IDS | {""} or not 0 <= self.volume <= 100:
            raise ValueError("Bộ lọc hoặc âm lượng không hợp lệ.")

    @classmethod
    def load(cls, path: Path):
        if path.stat().st_size > 65536:
            raise ValueError("Tệp dự án vượt quá giới hạn.")
        data = path.read_text(encoding="utf-8-sig").splitlines()
        if (len(data) != 6 or data[0] != LEGACY) and (len(data) != 8 or data[0] != FORMAT):
            raise ValueError("Tệp dự án video không hợp lệ.")
        if data[3] not in {"0", "1"}:
            raise ValueError("Trạng thái cắt clip không hợp lệ.")
        try:
            start, end = (int(round(Decimal(value) * 1000)) for value in data[4:6])
            volume = int(data[7]) if len(data) == 8 else 100
        except (InvalidOperation, ValueError, OverflowError) as error:
            raise ValueError("Mốc cắt hoặc âm lượng không hợp lệ.") from error
        project = cls(data[1], Path(data[2]), data[3] == "1", start, end,
                      data[6] if len(data) == 8 else "", volume)
        project.validate()
        return project

    def save(self, path: Path):
        self.validate()
        lines = (FORMAT, self.name, str(self.source), str(int(self.trim)),
                 seconds(self.start_ms), seconds(self.end_ms), self.effect, str(self.volume))
        with NamedTemporaryFile(mode="w", encoding="utf-8", dir=path.parent, delete=False) as stream:
            temp = Path(stream.name)
        try:
            temp.write_text("\n".join(lines) + "\n", encoding="utf-8")
            temp.replace(path)
        finally:
            temp.unlink(missing_ok=True)


def seconds(milliseconds):
    return f"{Decimal(milliseconds) / 1000:.3f}"


def export_mp4(project: Project, destination: Path):
    project.validate()
    if not project.source.is_file():
        raise FileNotFoundError("Không tìm thấy clip nguồn.")
    if destination.exists():
        raise FileExistsError("Hãy chọn tên tệp xuất mới.")
    executable = shutil.which("ffmpeg.exe")
    if not executable:
        raise RuntimeError("Cần cài FFmpeg và thêm ffmpeg.exe vào PATH.")
    with TemporaryDirectory(prefix=".rinachi-", dir=destination.parent) as directory:
        temporary = Path(directory) / "video.mp4"
        command = [executable, "-nostdin", "-hide_banner", "-loglevel", "error", "-n"]
        if project.trim:
            command += ["-ss", seconds(project.start_ms)]
        command += ["-i", str(project.source.resolve())]
        if project.trim:
            command += ["-t", seconds(project.end_ms - project.start_ms)]
        command += ["-map", "0:v:0", "-map", "0:a:0?"]
        filters = [build_video_filter_chain([project.effect])] if project.effect else []
        filters += ["pad=ceil(iw/2)*2:ceil(ih/2)*2"]
        command += ["-vf", ",".join(filters)]
        gain = layer_gain_filter(project.volume / 100).lstrip(",")
        if gain:
            command += ["-af", gain]
        command += ["-c:v", "libx264", "-pix_fmt", "yuv420p", "-c:a", "aac",
                    "-movflags", "+faststart", str(temporary)]
        result = subprocess.run(command, capture_output=True, text=True, encoding="utf-8",
                                errors="replace", creationflags=subprocess.CREATE_NO_WINDOW)
        if result.returncode:
            raise RuntimeError(result.stderr.strip() or "FFmpeg không thể xuất video.")
        # On Windows rename refuses to replace a file created after the initial check.
        os.rename(temporary, destination)
