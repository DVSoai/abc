from functools import lru_cache
from math import cos, pi, sin
from pathlib import Path

from PySide6.QtCore import QPointF, QRectF, Qt, Signal
from PySide6.QtGui import QColor, QFont, QImage, QLinearGradient, QPainter, QPainterPath, QPen, QPolygonF
from PySide6.QtWidgets import (QColorDialog, QComboBox, QDialog, QDialogButtonBox, QFileDialog, QFontComboBox,
                               QFormLayout, QHBoxLayout, QLabel, QLineEdit, QPushButton, QSpinBox, QVBoxLayout, QWidget)


PRESETS = ("Orbit", "Bloom", "Prism", "Aura", "Maison", "Frame", "Logo riêng")


def validate_logo(logo):
    if (not isinstance(logo, dict) or set(logo) != {"preset", "subtitle", "color", "path"}
            or logo["preset"] not in PRESETS or any(not isinstance(value, str) for value in logo.values())
            or len(logo["subtitle"]) > 120 or not QColor(logo["color"]).isValid()
            or (logo["preset"] == PRESETS[-1] and not Path(logo["path"]).is_absolute())):
        raise ValueError("Thiết lập logo không hợp lệ.")


def logo_bounds(width):
    return QRectF(-width / 2, -width * .145, width, width * .29)


@lru_cache(maxsize=8)
def logo_image(path, modified):
    return QImage(path)


def paint_logo(painter, box, logo, title, family):
    painter.save()
    painter.setRenderHint(QPainter.RenderHint.Antialiasing)
    painter.translate(box.topLeft())
    painter.scale(box.width() / 200, box.height() / 58)
    preset = logo["preset"]
    if preset == PRESETS[-1]:
        try:
            modified = Path(logo["path"]).stat().st_mtime_ns
            image = logo_image(logo["path"], modified)
        except OSError:
            image = QImage()
        if not image.isNull():
            scale = min(200 / image.width(), 58 / image.height())
            width, height = scale * image.width(), scale * image.height()
            painter.drawImage(QRectF((200 - width) / 2, (58 - height) / 2, width, height), image)
        painter.restore()
        return
    accent = QColor(logo["color"])
    soft = QColor("#91e1ef")
    painter.setPen(Qt.PenStyle.NoPen)
    painter.setBrush(accent)
    if preset == "Orbit":
        color = QLinearGradient(4, 5, 53, 48)
        color.setColorAt(0, soft)
        color.setColorAt(1, accent)
        painter.setPen(QPen(color, 7, Qt.PenStyle.SolidLine, Qt.PenCapStyle.RoundCap, Qt.PenJoinStyle.RoundJoin))
        painter.setBrush(Qt.BrushStyle.NoBrush)
        orbit = QPainterPath(QPointF(29, 25))
        orbit.cubicTo(21, 8, 10, 11, 7, 23)
        orbit.cubicTo(1, 38, 15, 43, 24, 32)
        orbit.cubicTo(31, 23, 37, 13, 43, 20)
        orbit.cubicTo(53, 31, 47, 42, 39, 36)
        orbit.cubicTo(35, 34, 33, 29, 29, 25)
        painter.drawPath(orbit)
        painter.setPen(Qt.PenStyle.NoPen)
        painter.setBrush(soft)
        painter.drawEllipse(QPointF(45, 12), 1.35, 1.35)
    elif preset == "Bloom":
        for index in range(8):
            angle = index * pi / 4
            painter.drawEllipse(QPointF(27 + 15 * cos(angle), 29 + 15 * sin(angle)), 8, 8)
        painter.setBrush(QColor("#fff1a9"))
        painter.drawEllipse(QPointF(27, 29), 8, 8)
    elif preset == "Prism":
        for color, points in ((soft, ((27, 6), (50, 18), (27, 31), (4, 18))),
                              (accent, ((27, 31), (50, 18), (50, 41), (27, 54))),
                              (accent.darker(145), ((27, 31), (4, 18), (4, 41), (27, 54)))):
            painter.setBrush(color)
            painter.drawPolygon(QPolygonF([QPointF(x, y) for x, y in points]))
    elif preset == "Aura":
        painter.rotate(-8)
        painter.drawEllipse(QRectF(4, 9, 47, 43))
        painter.setBrush(QColor("#e0fff3"))
        painter.drawEllipse(QRectF(13, 25, 30, 9))
        painter.rotate(8)
    elif preset == "Maison":
        painter.setBrush(QColor("#242939"))
        painter.setPen(QPen(accent, 1.5))
        painter.drawEllipse(QRectF(5, 7, 44, 44))
        painter.setFont(QFont("Georgia", 16))
        painter.drawText(QRectF(5, 7, 44, 44), Qt.AlignmentFlag.AlignCenter, title.strip()[:1].upper())
    else:
        for x, y, color in ((6, 9, "#feb489"), (28, 9, "#ffffcd"), (6, 31, "#ffc6ae"), (28, 31, logo["color"])):
            painter.setBrush(QColor(color))
            painter.drawRoundedRect(QRectF(x, y, 19, 19), 5, 5)
    painter.setPen(QColor("#f4f6fc"))
    font = QFont(family)
    font.setPixelSize(10)
    font.setBold(True)
    painter.setFont(font)
    painter.drawText(QRectF(62, 11, 137, 23), Qt.AlignmentFlag.AlignVCenter,
                     painter.fontMetrics().elidedText(title, Qt.TextElideMode.ElideRight, 137))
    font.setPixelSize(6)
    font.setBold(False)
    font.setLetterSpacing(QFont.SpacingType.AbsoluteSpacing, .85)
    painter.setFont(font)
    painter.setPen(accent)
    painter.drawText(QRectF(62, 31, 137, 14), Qt.AlignmentFlag.AlignVCenter,
                     painter.fontMetrics().elidedText(logo["subtitle"], Qt.TextElideMode.ElideRight, 137))
    painter.restore()


class LogoPreview(QWidget):
    placed = Signal(float, float)

    def __init__(self, frame, dialog):
        super().__init__()
        self.frame, self.dialog = frame, dialog
        self.setMinimumSize(410, 240)

    def canvas(self):
        ratio = self.frame.width() / self.frame.height() if not self.frame.isNull() else 16 / 9
        width = min(self.width(), self.height() * ratio)
        height = width / ratio
        return QRectF((self.width() - width) / 2, (self.height() - height) / 2, width, height)

    def paintEvent(self, _event):
        painter = QPainter(self)
        canvas = self.canvas()
        painter.fillRect(canvas, QColor("#111721"))
        if not self.frame.isNull():
            painter.drawImage(canvas, self.frame)
        name, family, logo, base = self.dialog.values()
        painter.setClipRect(canvas)
        painter.setOpacity(base["opacity"])
        box = logo_bounds(canvas.width() * base["scale"])
        box.translate(canvas.left() + canvas.width() * base["x"], canvas.top() + canvas.height() * base["y"])
        paint_logo(painter, box, logo, name, family)

    def mousePressEvent(self, event):
        canvas = self.canvas()
        if canvas.contains(event.position()):
            self.placed.emit((event.position().x() - canvas.left()) / canvas.width(),
                             (event.position().y() - canvas.top()) / canvas.height())


class ProjectLogoDialog(QDialog):
    def __init__(self, parent, frame, name, existing=None):
        super().__init__(parent)
        self.setWindowTitle("Logo toàn dự án")
        self.resize(920, 560)
        logo = existing.logo if existing else {}
        self.position = (existing.base_value("x"), existing.base_value("y")) if existing else (.875, .075)
        self.path = logo.get("path", "")
        self.color = QColor(logo.get("color", "#a48cff"))
        layout = QVBoxLayout(self)
        heading = QLabel("Logo toàn dự án")
        heading.setStyleSheet("font-size: 22px; font-weight: 700;")
        layout.addWidget(heading)
        layout.addWidget(QLabel("Chọn mẫu, sửa chữ hoặc nhập logo của bạn. Logo xuất hiện từ đầu đến cuối dự án."))
        body = QHBoxLayout()
        layout.addLayout(body, 1)
        left = QVBoxLayout()
        body.addLayout(left, 3)
        left.addWidget(QLabel("Xem trên khung hình"))
        self.preview = LogoPreview(frame, self)
        self.preview.placed.connect(self.place)
        left.addWidget(self.preview, 1)
        left.addWidget(QLabel("Nhấp vào khung hình để đặt vị trí."))
        form = QFormLayout()
        body.addLayout(form, 2)
        self.preset = QComboBox()
        self.preset.addItems(PRESETS)
        self.preset.setCurrentText(logo.get("preset", PRESETS[0]))
        self.name = QLineEdit(existing.text if existing else name)
        self.name.setMaxLength(120)
        self.subtitle = QLineEdit(logo.get("subtitle", "CREATIVE STUDIO"))
        self.subtitle.setMaxLength(120)
        self.family = QFontComboBox()
        self.family.setCurrentFont(QFont(existing.font_family if existing else "Segoe UI"))
        image = QPushButton("Chọn logo riêng…")
        image.clicked.connect(self.choose_image)
        self.size_input = QSpinBox()
        self.size_input.setRange(5, 100)
        self.size_input.setSuffix("% chiều rộng")
        self.size_input.setValue(round((existing.base_value("scale") if existing else .2) * 100))
        self.opacity = QSpinBox()
        self.opacity.setRange(0, 100)
        self.opacity.setSuffix("%")
        self.opacity.setValue(round((existing.base_value("opacity") if existing else 1.) * 100))
        self.accent = QPushButton(self.color.name().upper())
        self.accent.clicked.connect(self.choose_color)
        for label, widget in (("Mẫu logo", self.preset), ("Tên / chữ logo", self.name), ("Dòng phụ", self.subtitle),
                              ("Phông chữ", self.family), ("Logo của bạn", image), ("Kích thước", self.size_input),
                              ("Độ rõ", self.opacity), ("Màu nhấn", self.accent)):
            form.addRow(label, widget)
        self.buttons = QDialogButtonBox(QDialogButtonBox.StandardButton.Ok | QDialogButtonBox.StandardButton.Cancel)
        self.buttons.button(QDialogButtonBox.StandardButton.Ok).setText("Áp dụng logo")
        self.buttons.button(QDialogButtonBox.StandardButton.Cancel).setText("Hủy")
        self.buttons.accepted.connect(self.accept)
        self.buttons.rejected.connect(self.reject)
        layout.addWidget(self.buttons)
        for signal in (self.preset.currentIndexChanged, self.name.textChanged, self.subtitle.textChanged,
                       self.family.currentFontChanged, self.size_input.valueChanged, self.opacity.valueChanged):
            signal.connect(self.update_preview)
        self.update_preview()

    def values(self):
        return (self.name.text().strip() or "Logo", self.family.currentFont().family(),
                dict(preset=self.preset.currentText(), subtitle=self.subtitle.text(), path=self.path, color=self.color.name()),
                dict(x=self.position[0], y=self.position[1], scale=self.size_input.value() / 100,
                     opacity=self.opacity.value() / 100))

    def update_preview(self, *_):
        self.buttons.button(QDialogButtonBox.StandardButton.Ok).setEnabled(self.preset.currentText() != PRESETS[-1] or bool(self.path))
        self.preview.update()

    def choose_image(self):
        path, _ = QFileDialog.getOpenFileName(self, "Chọn ảnh logo", "", "Ảnh (*.png *.jpg *.jpeg *.webp *.bmp)")
        if path and not QImage(path).isNull():
            self.path = path
            self.preset.setCurrentText(PRESETS[-1])
            self.update_preview()

    def choose_color(self):
        color = QColorDialog.getColor(self.color, self)
        if color.isValid():
            self.color = color
            self.accent.setText(color.name().upper())
            self.update_preview()

    def place(self, x, y):
        self.position = x, y
        self.preview.update()
