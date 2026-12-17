import json
import os
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
from uuid import uuid4

from PySide6.QtWidgets import QComboBox, QDialog, QDialogButtonBox, QFormLayout, QLabel, QPlainTextEdit, QSpinBox
from studio_preferences import voiceover_rate


def voice_helper():
    path = Path(os.environ.get("RINACHI_CLONE_EXE") or
                Path(__file__).resolve().parent.parent / "bin" / "Recovered" / "Rinachi Studio-clone.exe")
    if not path.is_file():
        raise FileNotFoundError("Hãy mở dự án bằng EXE Rinachi Clone để sử dụng giọng Windows.")
    return path


def invoke(*args):
    return invoke_with_timeout(120, *args)


def invoke_with_timeout(timeout, *args):
    result = subprocess.run([str(voice_helper()), *map(str, args)], capture_output=True, text=True,
                            encoding="utf-8", errors="replace", creationflags=subprocess.CREATE_NO_WINDOW, timeout=timeout)
    if result.returncode:
        raise RuntimeError(result.stderr.strip() or "Bộ giọng Windows gặp lỗi.")
    return result.stdout


def installed_voices():
    voices = json.loads(invoke("--timeline-voices"))
    return sorted(voices, key=lambda item: (not item["language"].lower().startswith("vi"), item["name"]))


def synthesize(rows, directory, voice, rate):
    directory.mkdir(parents=True, exist_ok=True)
    completed = []
    try:
        with TemporaryDirectory(prefix="rinachi-script-") as folder:
            text = Path(folder) / "words.txt"
            for start, words in rows:
                text.write_text(words, encoding="utf-8")
                target = directory / f"Long-tieng-{uuid4().hex[:10]}.wav"
                invoke("--timeline-speak", text, target, voice, rate)
                completed.append((start, target))
        return completed
    except BaseException:
        for _, path in completed:
            path.unlink(missing_ok=True)
        raise


class VoiceDialog(QDialog):
    def __init__(self, parent, voices, text_clips, selected, position):
        super().__init__(parent)
        self.setWindowTitle("Lồng tiếng vào timeline")
        self.resize(505, 325)
        self.text_clips = text_clips
        self.selected = selected
        self.position = position
        form = QFormLayout(self)
        self.mode = QComboBox()
        if selected:
            self.mode.addItem("Lớp chữ đang chọn", "selected")
        if text_clips:
            self.mode.addItem("Tất cả lớp chữ", "all")
        self.mode.addItem("Nhập văn bản", "manual")
        self.words = QPlainTextEdit()
        self.words.setPlaceholderText("Nhập lời thoại sẽ được đọc tại đầu phát.")
        self.voice = QComboBox()
        for item in voices:
            self.voice.addItem(f"{item['name']} · {item['language']}", item["name"])
        self.rate = QSpinBox()
        self.rate.setRange(-10, 10)
        self.rate.setValue(voiceover_rate())
        form.addRow("Nguồn lời", self.mode)
        form.addRow(self.words)
        form.addRow("Giọng Windows", self.voice)
        form.addRow("Tốc độ", self.rate)
        if not any(item["language"].lower().startswith("vi") for item in voices):
            hint = QLabel("Chưa có giọng tiếng Việt trong danh sách giọng Windows của máy.")
            hint.setWordWrap(True)
            form.addRow(hint)
        buttons = QDialogButtonBox(QDialogButtonBox.StandardButton.Ok | QDialogButtonBox.StandardButton.Cancel)
        self.confirm = buttons.button(QDialogButtonBox.StandardButton.Ok)
        self.confirm.setText("Tạo bản lồng tiếng")
        buttons.accepted.connect(self.accept)
        buttons.rejected.connect(self.reject)
        form.addRow(buttons)
        self.mode.currentIndexChanged.connect(self.refresh)
        self.words.textChanged.connect(self.refresh)
        self.refresh()

    def refresh(self):
        manual = self.mode.currentData() == "manual"
        self.words.setVisible(manual)
        self.confirm.setEnabled(self.voice.count() > 0 and (not manual or bool(self.words.toPlainText().strip())))

    def rows(self):
        mode = self.mode.currentData()
        if mode == "manual":
            return [(self.position, self.words.toPlainText().strip())]
        clips = [self.selected] if mode == "selected" else self.text_clips
        return sorted((clip.start, clip.text) for clip in clips)
