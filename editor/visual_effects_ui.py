from functools import lru_cache
from pathlib import Path

from PySide6.QtCore import QRect, Qt, Signal
from PySide6.QtGui import QPixmap
from PySide6.QtWidgets import (
    QDialog, QDialogButtonBox, QFrame, QLabel, QScrollArea, QSizePolicy, QTabWidget, QVBoxLayout, QWidget,
)

from editor_catalog import EFFECT_GROUPS
from editor_inspector import InspectorValue
from effects_engine import effect_controls
from timeline_widget import CLIP_EFFECT_MIME
from waveform_ui import PresetButton


ARTWORK = Path(__file__).resolve().parent.parent / "assets" / "effect-art"
ATLAS = {
    "effects": (3, 2, ("soft_glow", "sharpen", "gaussian_blur", "neon_glow", "film_grain", "vhs")),
    "filters": (4, 3, ("grayscale", "sepia", "vignette", "cinematic", "warm_tone", "cool_tone", "dream",
                       "noir", "teal_amber", "bleach_bypass", "vintage_film", "matte_fade")),
}


@lru_cache(maxsize=2)
def atlas_image(group):
    return QPixmap(str(ARTWORK / group / "previews.png"))


def effect_art(key):
    for group, (columns, rows, effects) in ATLAS.items():
        if key not in effects:
            continue
        sheet = atlas_image(group)
        row, column = divmod(effects.index(key), columns)
        left, right = (round(index * sheet.width() / columns) for index in (column, column + 1))
        top, bottom = (round(index * sheet.height() / rows) for index in (row, row + 1))
        return sheet.copy(left, top, right - left, bottom - top)
    return QPixmap()


class EffectArtwork(QLabel):
    def __init__(self, pixmap):
        super().__init__()
        self.art = pixmap
        self.setFixedHeight(84)
        self.setSizePolicy(QSizePolicy.Policy.Ignored, QSizePolicy.Policy.Fixed)
        self.setAlignment(Qt.AlignmentFlag.AlignCenter)

    def resizeEvent(self, event):
        super().resizeEvent(event)
        if not self.art.isNull() and self.width() > 0:
            scaled = self.art.scaled(self.size(), Qt.AspectRatioMode.KeepAspectRatioByExpanding,
                                      Qt.TransformationMode.SmoothTransformation)
            area = QRect((scaled.width() - self.width()) // 2, (scaled.height() - self.height()) // 2,
                         self.width(), self.height())
            self.setPixmap(scaled.copy(area))


class VisualEffectCard(PresetButton):
    def __init__(self, key, kind):
        super().__init__("video:" + key, CLIP_EFFECT_MIME)
        effect = EFFECT_GROUPS["video"][key]
        self.setAccessibleName(effect.name)
        self.setToolTip(effect.description)
        self.setObjectName("visualEffectCard")
        self.setSizePolicy(QSizePolicy.Policy.Ignored, QSizePolicy.Policy.Fixed)
        self.setFixedHeight(190)
        layout = QVBoxLayout(self)
        layout.setContentsMargins(8, 8, 8, 8)
        layout.setSpacing(5)
        caption = QLabel(kind, objectName="effectCardKind")
        caption.setFixedHeight(13)
        title = QLabel(effect.name, objectName="waveformName")
        title.setFixedHeight(18)
        description = QLabel(effect.description, objectName="waveformDescription")
        description.setWordWrap(True)
        description.setMinimumHeight(44)
        for widget in (EffectArtwork(effect_art(key)), caption, title, description):
            widget.setAttribute(Qt.WidgetAttribute.WA_TransparentForMouseEvents)
            layout.addWidget(widget)


def effect_page(title, description, first, second):
    page = QWidget()
    layout = QVBoxLayout(page)
    layout.setContentsMargins(10, 10, 9, 0)
    layout.setSpacing(6)
    layout.addWidget(QLabel(title, objectName="section"))
    summary = QLabel(description, objectName="effectSectionHint")
    summary.setWordWrap(True)
    layout.addWidget(summary)
    tabs = QTabWidget(objectName="visualEffectTabs")
    tabs.tabBar().setExpanding(True)
    pages = []
    for tab, name, hint in (first, second):
        scroll = QScrollArea()
        scroll.setFrameShape(QFrame.Shape.NoFrame)
        scroll.setWidgetResizable(True)
        scroll.setHorizontalScrollBarPolicy(Qt.ScrollBarPolicy.ScrollBarAlwaysOff)
        body = QWidget()
        scroll.setWidget(body)
        rows = QVBoxLayout(body)
        rows.setContentsMargins(4, 8, 6, 4)
        rows.setSpacing(8)
        rows.addWidget(QLabel(name, objectName="effectSectionTitle"))
        text = QLabel(hint, objectName="effectSectionHint")
        text.setWordWrap(True)
        rows.addWidget(text)
        tabs.addTab(scroll, tab.replace("&", "&&"))
        pages.append(rows)
    layout.addWidget(tabs, 1)
    return page, tabs, *pages


class VisualEffectDialog(QDialog):
    updated = Signal()

    def __init__(self, parent, key, values):
        super().__init__(parent)
        effect = EFFECT_GROUPS["video"][key]
        self.setWindowTitle(f"Tinh chỉnh · {effect.name}")
        self.resize(490, 420)
        layout = QVBoxLayout(self)
        layout.addWidget(QLabel(effect.name, objectName="title"))
        help_text = QLabel("Thay đổi hiện trên trình phát. Áp dụng để lưu hoặc Hủy để trở lại như cũ.")
        help_text.setWordWrap(True)
        layout.addWidget(help_text)
        scroll = QScrollArea()
        scroll.setWidgetResizable(True)
        fields_page = QWidget()
        scroll.setWidget(fields_page)
        layout.addWidget(scroll, 1)
        fields = QVBoxLayout(fields_page)
        self.fields, self.defaults = {}, {}
        for name, label, minimum, maximum, step, default in effect_controls("video", key):
            field = InspectorValue(label, minimum, maximum, step)
            field.set_value(values.get(name, default))
            field.committed.connect(lambda _: self.updated.emit())
            field.slider.sliderMoved.connect(lambda position, key=name, control=field: self.preview_slider(key, control, position))
            self.fields[name] = field
            self.defaults[name] = default
            fields.addWidget(field)
        self.drag_value = None
        fields.addStretch(1)
        actions = QDialogButtonBox()
        actions.addButton("Đặt lại mặc định", QDialogButtonBox.ButtonRole.ResetRole).clicked.connect(self.reset)
        actions.addButton("Hủy", QDialogButtonBox.ButtonRole.RejectRole).clicked.connect(self.reject)
        actions.addButton("Áp dụng", QDialogButtonBox.ButtonRole.AcceptRole).clicked.connect(self.accept)
        layout.addWidget(actions)

    def preview_slider(self, key, control, position):
        self.drag_value = key, min(control.high, control.low + position * control.step)
        self.updated.emit()
        self.drag_value = None

    def reset(self):
        for key, field in self.fields.items():
            field.set_value(self.defaults[key])
        self.updated.emit()

    def values(self):
        values = {key: field.current for key, field in self.fields.items()}
        if self.drag_value:
            key, value = self.drag_value
            values[key] = value
        return values
