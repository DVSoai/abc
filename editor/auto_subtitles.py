import json
from pathlib import Path
from tempfile import TemporaryDirectory
from textwrap import wrap

from PySide6.QtGui import QFont, QTextLayout, QTextOption
from PySide6.QtWidgets import (
    QCheckBox, QComboBox, QDialog, QDialogButtonBox, QFileDialog, QFormLayout, QGroupBox,
    QHBoxLayout, QLabel, QLineEdit, QPushButton, QVBoxLayout,
)

from studio_preferences import dubbing_number, preference
from subtitle_tracks import write_cues
from timeline_review import recognize
from timeline_voice import invoke_with_timeout


LANGUAGES = (("vi", "Tiếng Việt"), ("en", "Tiếng Anh"), ("zh", "Tiếng Trung"),
             ("ja", "Tiếng Nhật"), ("ko", "Tiếng Hàn"), ("fr", "Tiếng Pháp"),
             ("de", "Tiếng Đức"), ("es", "Tiếng Tây Ban Nha"), ("th", "Tiếng Thái"),
             ("id", "Tiếng Indonesia"), ("ru", "Tiếng Nga"))


def subtitle_mode():
    return "local" if preference("subtitle-ai-mode") == "local" else "online"


class SubtitleDialog(QDialog):
    def __init__(self, editor):
        super().__init__(editor)
        self.setWindowTitle("Tạo phụ đề tự động")
        self.resize(790, 380)
        self.project = editor.project
        self.source_track = editor.track_id
        layout = QVBoxLayout(self)
        layout.addWidget(QLabel("Tạo phụ đề tự động", objectName="title"))
        layout.addWidget(QLabel(self.project.name))
        columns = QHBoxLayout()
        layout.addLayout(columns)
        sources = QGroupBox("Nội dung nguồn")
        source_form = QFormLayout(sources)
        columns.addWidget(sources, 1)
        self.kind = QComboBox()
        self.kind.addItem("Âm thanh gốc", "audio")
        self.kind.addItem("Layer phụ đề", "text")
        self.layer = QComboBox()
        self.source_language = QComboBox()
        self.source_language.addItem("Tự nhận dạng", "")
        for key, name in LANGUAGES:
            self.source_language.addItem(name, key)
        self.source_language.setCurrentIndex(max(0, self.source_language.findData(preference("stt-language"))))
        source_form.addRow("Nguồn", self.kind)
        source_form.addRow("Layer sử dụng", self.layer)
        source_form.addRow("Ngôn ngữ nguồn", self.source_language)
        outputs = QGroupBox("Phụ đề & đầu ra")
        output_form = QFormLayout(outputs)
        columns.addWidget(outputs, 1)
        self.target = QComboBox()
        self.target.addItem("Giữ ngôn ngữ nguồn", "")
        for key, name in LANGUAGES:
            self.target.addItem(name, key)
        self.mode = QComboBox()
        self.mode.addItem("Trực tuyến", "online")
        self.mode.addItem("Cục bộ", "local")
        self.mode.setCurrentIndex(self.mode.findData(subtitle_mode()))
        self.timeline = QCheckBox("Đưa phụ đề vào timeline", checked=True)
        self.srt = QCheckBox("Lưu kèm tệp SRT", checked=True)
        output_form.addRow("Ngôn ngữ phụ đề", self.target)
        output_form.addRow("Nguồn dịch phụ đề", self.mode)
        output_form.addRow(self.timeline)
        output_form.addRow(self.srt)
        self.path = QLineEdit(str(editor.path.with_name(f"{editor.path.stem}-phu-de.srt")))
        browse = QPushButton("Chọn tệp…")
        browse.clicked.connect(self.browse)
        row = QHBoxLayout()
        row.addWidget(self.path, 1)
        row.addWidget(browse)
        layout.addWidget(QLabel("Tệp SRT lưu kết quả"))
        layout.addLayout(row)
        self.status = QLabel()
        self.status.setWordWrap(True)
        layout.addWidget(self.status)
        actions = QDialogButtonBox(QDialogButtonBox.StandardButton.Cancel)
        actions.button(QDialogButtonBox.StandardButton.Cancel).setText("Hủy")
        actions.rejected.connect(self.reject)
        self.run = actions.addButton("Tạo phụ đề", QDialogButtonBox.ButtonRole.AcceptRole)
        self.run.clicked.connect(self.validate)
        layout.addWidget(actions)
        self.kind.currentIndexChanged.connect(self.refresh_source)
        self.target.currentIndexChanged.connect(lambda: self.mode.setEnabled(bool(self.target.currentData())))
        self.mode.setEnabled(False)
        self.srt.toggled.connect(self.path.setEnabled)
        self.srt.toggled.connect(browse.setEnabled)
        self.refresh_source()

    def clips(self, track_id):
        audio = self.kind.currentData() == "audio"
        return sorted((clip for clip in self.project.clips if clip.track == track_id and
                       (clip.has_audio if audio else clip.kind == "text" and clip.watermark is None)),
                      key=lambda clip: clip.start)

    def refresh_source(self):
        self.layer.clear()
        for track in self.project.tracks:
            count = len(self.clips(track.id))
            if count:
                self.layer.addItem(f"{track.name} · {count} clip", track.id)
        preferred = self.layer.findData(self.source_track)
        if preferred >= 0:
            self.layer.setCurrentIndex(preferred)
        audio = self.kind.currentData() == "audio"
        self.status.setText("Nhận dạng bằng Whisper đã cài. Chọn ngôn ngữ đích để dịch bằng nguồn trong Cấu hình AI."
                            if audio else "Dùng lại nội dung và mốc thời gian từ layer chữ đang chọn.")
        self.run.setEnabled(self.layer.count() > 0)

    def browse(self):
        filename, _ = QFileDialog.getSaveFileName(self, "Lưu phụ đề", self.path.text(), "Phụ đề SRT (*.srt)")
        if filename:
            self.path.setText(filename)

    def validate(self):
        self.destination = None
        if not self.srt.isChecked() and not self.timeline.isChecked():
            self.status.setText("Chọn ít nhất một đầu ra.")
            return
        if self.srt.isChecked():
            filename = self.path.text().strip()
            if not filename or Path(filename).suffix.lower() != ".srt":
                self.status.setText("Chọn tên tệp có đuôi .srt.")
                return
            self.destination = Path(filename)
            if self.destination.exists():
                self.status.setText("Tệp đã tồn tại. Chọn tên khác.")
                return
        self.accept()


def generate_subtitles(clips, audio, language, target, destination, mode=None, canvas_width=None):
    if audio:
        with TemporaryDirectory(prefix="rinachi-subtitles-") as workspace:
            rows = recognize(clips, language, Path(workspace), timestamps=True)
    else:
        rows = [(clip.start, clip.end, clip.text) for clip in clips]
    cues = sorted((start, end, text.strip()) for start, end, text in rows if end > start >= 0 and text.strip())
    if not cues:
        raise ValueError("Không tìm thấy lời thoại hoặc nội dung phụ đề trong layer đã chọn.")
    if target and target != language:
        cues = translate_cues(cues, language, target, mode or subtitle_mode())
    cues = format_subtitle_cues(cues, dubbing_number("stt-line-width", 20, 80, 54), canvas_width)
    if destination is not None:
        write_cues(destination, cues)
    return cues


def translate_cues(cues, source, target, mode):
    with TemporaryDirectory(prefix="rinachi-subtitle-translation-") as folder:
        request = Path(folder) / "subtitles.json"
        response = Path(folder) / "translated.json"
        request.write_text(json.dumps(dict(Source=source, Target=target, Mode=mode, Lines=[text for _, _, text in cues]),
                                      ensure_ascii=False), encoding="utf-8")
        invoke_with_timeout(900, "--subtitle-translate", request, response)
        result = json.loads(response.read_text(encoding="utf-8"))
    if not isinstance(result, list) or len(result) != len(cues) or any(
        not isinstance(text, str) or not text.strip() for text in result
    ):
        raise ValueError("Nguồn dịch trả về số dòng phụ đề không khớp.")
    return [(start, end, text.strip()) for (start, end, _), text in zip(cues, result)]


def visual_lines(paragraph, width, font, options):
    if font is None:
        return [paragraph]
    encoded = paragraph.encode("utf-16-le")
    layout = QTextLayout(paragraph, font)
    layout.setTextOption(options)
    result = []
    layout.beginLayout()
    try:
        while (line := layout.createLine()).isValid():
            line.setLineWidth(width * .8)
            begin = line.textStart() * 2
            end = begin + line.textLength() * 2
            result.append(encoded[begin:end].decode("utf-16-le").strip())
    finally:
        layout.endLayout()
    return result


def format_subtitle_cues(cues, columns, canvas_width=None):
    font = QFont("Segoe UI", max(12, round(30 * canvas_width / 1280)), QFont.Weight.Bold) if canvas_width else None
    options = QTextOption()
    options.setWrapMode(QTextOption.WrapMode.WrapAtWordBoundaryOrAnywhere)
    windows = []
    for start, end, text in sorted(cues, key=lambda cue: cue[0]):
        if windows:
            before, until, previous = windows[-1]
            if start == before:
                windows[-1] = (before, max(until, end), previous if text == previous else previous + "\n" + text)
                continue
            if start < until:
                windows[-1] = (before, start, previous)
        windows.append((start, end, text))
    result = []
    for start, end, text in windows:
        lines = [line for row in text.splitlines() if row.strip()
                 for segment in visual_lines(row.strip(), canvas_width, font, options)
                 for line in wrap(segment, width=columns, break_on_hyphens=False)]
        if not lines:
            continue
        pages = ["\n".join(lines[index:index + 2]) for index in range(0, len(lines), 2)]
        count = min(len(pages), end - start)
        if count < len(pages):
            # Keep the complete text when there are fewer milliseconds than pages.
            result.append((start, end, "\n".join(lines)))
            continue
        weights = [max(1, len(page.replace("\n", "").replace(" ", ""))) for page in pages]
        total = sum(weights)
        elapsed = 0
        left = start
        for index, (page, weight) in enumerate(zip(pages, weights)):
            elapsed += weight
            right = min(end - (len(pages) - index - 1), max(left + 1, start + round((end - start) * elapsed / total)))
            result.append((left, right, page))
            left = right
    return result
