from pathlib import Path

from PySide6.QtCore import QMimeData, Qt
from PySide6.QtGui import QDrag, QPixmap
from PySide6.QtWidgets import (
    QApplication, QComboBox, QDialog, QDialogButtonBox, QFormLayout, QLabel, QPushButton,
    QSizePolicy, QVBoxLayout,
)

from timeline_widget import WAVEFORM_PRESET_MIME
from waveform_presets import Waveform, waveform_image


class PresetButton(QPushButton):
    def __init__(self, preset_id, mime_type, parent=None):
        super().__init__(parent)
        self.key = preset_id
        self.mime_type = mime_type
        self.drag_start = None

    def mousePressEvent(self, event):
        if event.button() == Qt.MouseButton.LeftButton:
            self.drag_start = event.position()
        super().mousePressEvent(event)

    def mouseMoveEvent(self, event):
        if (self.drag_start is not None and event.buttons() & Qt.MouseButton.LeftButton
                and (event.position() - self.drag_start).manhattanLength() >= QApplication.startDragDistance()):
            self.drag_start = None
            self.setDown(False)
            drag = QDrag(self)
            mime = QMimeData()
            mime.setData(self.mime_type, self.key.encode("ascii"))
            drag.setMimeData(mime)
            drag.setPixmap(self.grab())
            drag.exec(Qt.DropAction.CopyAction)
            return
        super().mouseMoveEvent(event)

    def mouseReleaseEvent(self, event):
        self.drag_start = None
        super().mouseReleaseEvent(event)


class WaveformCard(PresetButton):
    def __init__(self, preset):
        super().__init__(preset["id"], WAVEFORM_PRESET_MIME)
        self.setObjectName("waveformCard")
        self.setAccessibleName(preset["name"])
        self.setToolTip("Nhấp hoặc kéo vào timeline để chọn nguồn âm thanh.")
        self.setSizePolicy(QSizePolicy.Policy.Ignored, QSizePolicy.Policy.Fixed)
        self.setFixedHeight(180)
        layout = QVBoxLayout(self)
        layout.setContentsMargins(9, 8, 9, 8)
        artwork = QLabel()
        artwork.setAlignment(Qt.AlignmentFlag.AlignCenter)
        artwork.setPixmap(QPixmap.fromImage(waveform_image(Waveform(self.key), card=True)).scaled(
            195, 62, Qt.AspectRatioMode.KeepAspectRatio, Qt.TransformationMode.SmoothTransformation))
        title = QLabel(preset["name"], objectName="waveformName")
        tag = QLabel("MẪU SÓNG NHẠC", objectName="effectCardKind")
        description = QLabel(preset["description"], objectName="waveformDescription")
        description.setWordWrap(True)
        detail = QLabel("Chọn nguồn âm thanh để phân tích phổ.", objectName="waveformDescription")
        for label in (artwork, tag, title, description, detail):
            label.setTextFormat(Qt.TextFormat.PlainText)
            label.setAttribute(Qt.WidgetAttribute.WA_TransparentForMouseEvents)
            layout.addWidget(label)


class WaveformSourceDialog(QDialog):
    def __init__(self, editor, preset, preferred="", reconnect=False):
        super().__init__(editor)
        self.setWindowTitle("Kết nối âm thanh · Tạo sóng nhạc")
        self.resize(485, 190)
        layout = QVBoxLayout(self)
        layout.addWidget(QLabel("Chọn âm thanh cho sóng nhạc", objectName="title"))
        hint = QLabel(f'Mẫu: {preset["name"]}\nChọn clip âm thanh hoặc video có tiếng. Sóng phản hồi theo âm thanh trên timeline.')
        hint.setWordWrap(True)
        layout.addWidget(hint)
        self.sources = QComboBox()
        self.sources.setAccessibleName("Nguồn âm thanh")
        self.sources.addItem("Chọn clip âm thanh hoặc video có tiếng…", "")
        for clip in editor.project.clips:
            if clip.has_audio and Path(clip.path).is_file():
                self.sources.addItem(f"{clip.label} · {clip.start / 1000:.2f}s · {clip.duration / 1000:.1f}s", clip.id)
        self.sources.setCurrentIndex(max(0, self.sources.findData(preferred)))
        if self.sources.count() == 1:
            self.sources.setItemText(0, "Không có clip âm thanh khả dụng")
            self.sources.setEnabled(False)
        form = QFormLayout()
        form.addRow("Nguồn âm thanh", self.sources)
        layout.addLayout(form)
        actions = QDialogButtonBox(QDialogButtonBox.StandardButton.Cancel)
        actions.button(QDialogButtonBox.StandardButton.Cancel).setText("Hủy")
        self.connect_button = actions.addButton("Đổi nguồn" if reconnect else "Kết nối và thêm sóng",
                                                QDialogButtonBox.ButtonRole.AcceptRole)
        self.connect_button.setEnabled(bool(self.source_id))
        self.sources.currentIndexChanged.connect(lambda _: self.connect_button.setEnabled(bool(self.source_id)))
        actions.accepted.connect(self.accept)
        actions.rejected.connect(self.reject)
        layout.addWidget(actions)

    @property
    def source_id(self):
        return self.sources.currentData()
