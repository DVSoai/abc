from pathlib import Path

from PySide6.QtCore import QRectF, Qt, Signal
from PySide6.QtGui import QColor, QImage, QLinearGradient, QPainter, QPixmap
from PySide6.QtWidgets import (
    QDialog, QDialogButtonBox, QHBoxLayout, QLabel, QPushButton, QScrollArea, QSizePolicy, QVBoxLayout, QWidget,
)

from editor_inspector import InspectorValue
from effects_engine import effect_controls
from timeline_project import Clip, Transition
from timeline_render import draw_transition
from waveform_ui import PresetButton
from visual_effects_ui import EffectArtwork


ART = Path(__file__).resolve().parents[1] / "assets" / "effect-art"


def transition_art(effect):
    width, height = 216, 82
    images = [QImage(width, height, QImage.Format.Format_ARGB32_Premultiplied) for _ in range(2)]
    for image, (first, second, light) in zip(images, (("#26394c", "#85c6aa", "#f7d49b"), ("#393450", "#9e6588", "#ffae91"))):
        image.fill(QColor(first))
        painter = QPainter(image)
        gradient = QLinearGradient(0, 0, width, height)
        gradient.setColorAt(0, QColor(first))
        gradient.setColorAt(1, QColor(second))
        painter.fillRect(image.rect(), gradient)
        painter.setBrush(QColor(light))
        painter.setPen(Qt.PenStyle.NoPen)
        painter.drawEllipse(QRectF(width * (.67 if image is images[0] else .23), 13, 26, 26))
        painter.fillRect(QRectF(0, 57, width, 25), QColor(first))
        painter.end()
    canvas = QImage(width, height, QImage.Format.Format_ARGB32_Premultiplied)
    canvas.fill(QColor("#141820"))
    painter = QPainter(canvas)
    draw_transition(painter, Clip("first", "layer", "", "image", 1500), Clip("second", "layer", "", "image", 1500),
                    Transition("first", "second", effect, 1500), 730,
                    lambda clip, _local: images[0 if clip.id == "first" else 1], width, height)
    painter.end()
    return QPixmap.fromImage(canvas)


class TransitionCard(PresetButton):
    def __init__(self, effect, mime_type):
        super().__init__(f"audio:{effect.id}" if effect.category == "audio" else effect.id, mime_type)
        self.setObjectName("waveformCard")
        self.setAccessibleName(effect.name)
        self.setToolTip(effect.description)
        self.setSizePolicy(QSizePolicy.Policy.Ignored, QSizePolicy.Policy.Fixed)
        self.setFixedHeight(202)
        layout = QVBoxLayout(self)
        layout.setContentsMargins(8, 7, 8, 7)
        group = {"object": "motion", "audio": "audio"}.get(effect.category, "transition")
        pixmap = QPixmap(str(ART / group / f"{effect.id}.jpg"))
        if pixmap.isNull():
            pixmap = QPixmap(str(ART / "motion" / f"{effect.id}.jpg"))
        if pixmap.isNull() and group == "transition":
            pixmap = transition_art(effect.id)
        art = EffectArtwork(pixmap)
        caption = QLabel({"object": "MOTION", "audio": "AUDIO FX"}.get(effect.category, "TRANSITION"),
                         objectName="effectCardKind")
        title = QLabel(effect.name, objectName="waveformName")
        summary = QLabel(effect.description, objectName="waveformDescription")
        summary.setWordWrap(True)
        for label in art, caption, title, summary:
            label.setAttribute(Qt.WidgetAttribute.WA_TransparentForMouseEvents)
            layout.addWidget(label)


class TransitionDialog(QDialog):
    updated = Signal()

    def __init__(self, parent, effect, duration, maximum, parameters):
        super().__init__(parent)
        self.setWindowTitle(f"Tinh chỉnh · {effect.name}")
        self.resize(495, 530)
        root = QVBoxLayout(self)
        root.addWidget(QLabel(effect.name, objectName="title"))
        hint = QLabel("Thay đổi hiện trên trình phát. Áp dụng để lưu hoặc Hủy để trở lại như cũ.")
        hint.setWordWrap(True)
        root.addWidget(hint)
        scroll = QScrollArea()
        scroll.setWidgetResizable(True)
        content = QWidget()
        scroll.setWidget(content)
        root.addWidget(scroll, 1)
        form = QVBoxLayout(content)
        row = QHBoxLayout()
        self.duration = InspectorValue("Thời lượng (giây)", .05, maximum / 1000, .01)
        self.duration.set_value(duration / 1000)
        self.duration.committed.connect(lambda _: self.updated.emit())
        row.addWidget(self.duration, 1)
        full = QPushButton("Hết clip")
        full.clicked.connect(lambda: self.set_duration(maximum / 1000))
        row.addWidget(full)
        form.addLayout(row)
        self.fields = {}
        self.defaults = {}
        for key, label, low, high, step, default in effect_controls("transition", effect.id):
            field = InspectorValue(label, low, high, step)
            field.set_value(parameters.get(key, default))
            field.committed.connect(lambda _: self.updated.emit())
            self.fields[key] = field
            self.defaults[key] = default
            form.addWidget(field)
        form.addStretch()
        actions = QDialogButtonBox()
        reset = actions.addButton("Đặt lại mặc định", QDialogButtonBox.ButtonRole.ResetRole)
        reset.clicked.connect(self.reset)
        cancel = actions.addButton("Hủy", QDialogButtonBox.ButtonRole.RejectRole)
        cancel.clicked.connect(self.reject)
        apply = actions.addButton("Áp dụng", QDialogButtonBox.ButtonRole.AcceptRole)
        apply.clicked.connect(self.accept)
        root.addWidget(actions)

    def set_duration(self, seconds):
        self.duration.set_value(seconds)
        self.updated.emit()

    def reset(self):
        for key, field in self.fields.items():
            field.set_value(self.defaults[key])
        self.set_duration(min(1.5, self.duration.high))

    def values(self):
        return min(round(self.duration.high * 1000), round(self.duration.current * 1000)), {
            key: field.current for key, field in self.fields.items()
        }
