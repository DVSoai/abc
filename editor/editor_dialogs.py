from copy import deepcopy

from PySide6.QtCore import QPointF, QRectF, Qt, QTimer, QUrl, Signal
from PySide6.QtGui import QColor, QFont, QPainter, QPainterPath, QPen
from PySide6.QtMultimedia import QAudioOutput, QMediaPlayer
from PySide6.QtWidgets import (
    QColorDialog, QComboBox, QDialog, QDialogButtonBox, QDoubleSpinBox, QFontComboBox, QFormLayout,
    QHBoxLayout, QLabel, QPlainTextEdit, QPushButton, QScrollArea, QVBoxLayout, QWidget,
)

from animation_curves import controls, raw_ease
from editor_catalog import EFFECT_GROUPS, TEXT_STYLES
from effects_engine import default_effect_params, effect_controls


class TextDialog(QDialog):
    def __init__(self, parent, clip=None):
        super().__init__(parent)
        self.setWindowTitle("Chỉnh lớp chữ" if clip else "Thêm lớp chữ")
        self.resize(435, 305)
        form = QFormLayout(self)
        self.text = QPlainTextEdit(clip.text if clip else "")
        self.text.setPlaceholderText("Nhập nội dung chữ")
        self.font = QFontComboBox()
        self.font.setCurrentFont(QFont(clip.font_family if clip else "Segoe UI"))
        self.color = QColor(clip.color if clip else "#ffffff")
        self.style = QComboBox()
        self.style.addItem("Tùy chỉnh", "")
        for key, style in TEXT_STYLES.items():
            self.style.addItem(style["name"], key)
        self.style.setCurrentIndex(self.style.findData(clip.style if clip else ""))
        self.style.activated.connect(self.use_style_color)
        self.color_button = QPushButton()
        self.color_button.clicked.connect(self.choose_color)
        self.show_color()
        self.duration = QDoubleSpinBox()
        self.duration.setRange(.05, 86400)
        self.duration.setDecimals(3)
        self.duration.setSuffix(" s")
        self.duration.setValue((clip.duration if clip else 3000) / 1000)
        form.addRow("Nội dung", self.text)
        form.addRow("Font chữ", self.font)
        form.addRow("Kiểu chữ", self.style)
        form.addRow("Màu chữ", self.color_button)
        if not clip:
            form.addRow("Thời lượng", self.duration)
        buttons = QDialogButtonBox(QDialogButtonBox.StandardButton.Ok | QDialogButtonBox.StandardButton.Cancel)
        buttons.button(QDialogButtonBox.StandardButton.Ok).setText("Áp dụng")
        buttons.button(QDialogButtonBox.StandardButton.Cancel).setText("Hủy")
        buttons.accepted.connect(self.accept)
        buttons.rejected.connect(self.reject)
        form.addRow(buttons)
        self.confirm = buttons.button(QDialogButtonBox.StandardButton.Ok)
        self.text.textChanged.connect(self.update_confirmation)
        self.update_confirmation()

    def update_confirmation(self):
        self.confirm.setEnabled(bool(self.text.toPlainText().strip()))

    def choose_color(self):
        color = QColorDialog.getColor(self.color, self, "Màu lớp chữ")
        if color.isValid():
            self.color = color
            self.show_color()

    def show_color(self):
        self.color_button.setText(self.color.name())
        ink = "#141821" if self.color.lightness() > 140 else "#f0f4ff"
        self.color_button.setStyleSheet(f"background: {self.color.name()}; color: {ink};")

    def use_style_color(self, _index):
        key = self.style.currentData()
        if key:
            self.color = QColor(TEXT_STYLES[key]["color"])
            self.show_color()

    def values(self):
        return self.text.toPlainText(), self.font.currentFont().family(), self.color.name()


class EffectDialog(QDialog):
    def __init__(self, parent, category, key, parameters=None, duration=None, edge=False):
        super().__init__(parent)
        effect = EFFECT_GROUPS[category][key]
        self.setWindowTitle(effect.name)
        self.resize(420, 400)
        root = QVBoxLayout(self)
        hint = QLabel(effect.description)
        hint.setWordWrap(True)
        root.addWidget(hint)
        scroll = QScrollArea()
        scroll.setWidgetResizable(True)
        body = QWidget()
        form = QFormLayout(body)
        scroll.setWidget(body)
        root.addWidget(scroll)
        defaults = default_effect_params(key, category) | (parameters or {})
        self.fields = {}
        for name, label, minimum, maximum, step, default in effect_controls(category, key):
            field = QDoubleSpinBox()
            field.setDecimals(3)
            field.setRange(minimum, maximum)
            field.setSingleStep(step)
            field.setValue(defaults.get(name, default))
            self.fields[name] = field
            form.addRow(label, field)
        self.duration = QDoubleSpinBox()
        if duration is not None:
            self.duration.setDecimals(3)
            self.duration.setRange(.001, duration / 1000)
            self.duration.setValue(min(1.2, duration / 1000))
            self.duration.setSuffix(" s")
            form.addRow("Thời lượng", self.duration)
        self.edge = QComboBox()
        if edge:
            self.edge.addItem("Vào clip", "in")
            self.edge.addItem("Ra khỏi clip", "out")
            form.addRow("Vị trí", self.edge)
        buttons = QDialogButtonBox(QDialogButtonBox.StandardButton.Ok | QDialogButtonBox.StandardButton.Cancel)
        buttons.accepted.connect(self.accept)
        buttons.rejected.connect(self.reject)
        root.addWidget(buttons)

    def values(self):
        return {name: field.value() for name, field in self.fields.items()}


class AudioEffectDialog(EffectDialog):
    def __init__(self, parent, key, clip):
        super().__init__(parent, "audio", key, clip.audio_effects.get(key))
        self.key, self.clip = key, clip
        self.cache = parent.preview.audio_cache
        self.position = parent.position
        self.sample = None
        self.player = QMediaPlayer(self)
        self.output = QAudioOutput(self)
        self.player.setAudioOutput(self.output)
        self.output.setVolume(.7)
        self.player.errorOccurred.connect(lambda _, message: self.status.setText(message))
        self.poll = QTimer(self, interval=50)
        self.poll.timeout.connect(self.start_when_ready)
        self.status = QLabel()
        self.status.setWordWrap(True)
        buttons = self.findChild(QDialogButtonBox)
        listen = buttons.addButton("Nghe thử", QDialogButtonBox.ButtonRole.ActionRole)
        listen.clicked.connect(self.request_sample)
        reset = buttons.addButton("Đặt lại mặc định", QDialogButtonBox.ButtonRole.ResetRole)
        reset.clicked.connect(self.reset)
        self.layout().insertWidget(self.layout().count() - 1, self.status)
        self.finished.connect(self.stop_sample)

    def reset(self):
        for key, value in default_effect_params(self.key, "audio").items():
            self.fields[key].setValue(value)

    def request_sample(self):
        self.stop_sample()
        clip = deepcopy(self.clip)
        length = min(2500, clip.duration)
        local = max(0, min(self.position - clip.start, clip.duration - length))
        clip.trim, clip.duration = clip.source_position(local), length
        clip.audio_effects[self.key] = self.values()
        try:
            self.sample = self.cache.request(clip)
        except OSError as error:
            self.status.setText(str(error))
            return
        self.status.setText("Đang chuẩn bị âm thanh nghe thử…")
        self.poll.start()

    def start_when_ready(self):
        if not self.sample.done():
            return
        self.poll.stop()
        try:
            path = self.sample.result()
        except Exception as error:
            self.status.setText(str(error))
            return
        self.player.setSource(QUrl.fromLocalFile(str(path)))
        self.player.play()
        self.status.setText("Đang nghe thử đoạn âm thanh.")

    def stop_sample(self):
        self.poll.stop()
        self.player.stop()
        self.player.setSource(QUrl())


class BezierGraph(QWidget):
    dragged = Signal(int, float, float)

    def __init__(self, parent=None):
        super().__init__(parent)
        self.setMinimumSize(370, 236)
        self.setAccessibleName("Đồ thị tay nắm Bézier")
        self.values = controls({})
        self.selected = -1

    def axes(self):
        x1, y1, x2, y2 = self.values
        lower = min(-.1, y1 - .08, y2 - .08)
        upper = max(1.1, y1 + .08, y2 + .08)
        return QRectF(39, 16, self.width() - 67, self.height() - 44), lower, upper

    @staticmethod
    def point(x, y, axes):
        rect, lower, upper = axes
        return QPointF(rect.left() + x * rect.width(), rect.bottom() - (y - lower) / (upper - lower) * rect.height())

    def paintEvent(self, _event):
        p = QPainter(self)
        p.setRenderHint(QPainter.RenderHint.Antialiasing)
        p.fillRect(self.rect(), QColor("#171e29"))
        axes = self.axes()
        rect = axes[0]
        p.setPen(QColor("#3d4b61"))
        for index in range(5):
            value = index / 4
            a, b = self.point(value, 0, axes), self.point(value, 1, axes)
            p.drawLine(a, b)
            p.drawLine(self.point(0, value, axes), self.point(1, value, axes))
        p.setPen(QColor("#a9b6ca"))
        p.drawText(QPointF(rect.left() - 13, self.point(0, 0, axes).y() + 5), "0")
        p.drawText(QPointF(rect.left() - 13, self.point(0, 1, axes).y() + 5), "1")
        x1, y1, x2, y2 = self.values
        start, end = self.point(0, 0, axes), self.point(1, 1, axes)
        h1, h2 = self.point(x1, y1, axes), self.point(x2, y2, axes)
        p.setPen(QPen(QColor("#a4b4e0"), 1.5, Qt.PenStyle.DashLine))
        p.drawLine(start, h1)
        p.drawLine(end, h2)
        curve = QPainterPath(start)
        point = {"easing": "bezier", "bezier": self.values}
        for index in range(1, 101):
            x = index / 100
            curve.lineTo(self.point(x, raw_ease(point, x), axes))
        p.setPen(QPen(QColor("#83d6d9"), 2.6))
        p.drawPath(curve)
        p.setPen(QColor("#e2e9f8"))
        p.setBrush(QColor("#a8badf"))
        for handle in (h1, h2):
            p.drawEllipse(handle, 5, 5)

    def mousePressEvent(self, event):
        if event.button() != Qt.MouseButton.LeftButton:
            return
        axes = self.axes()
        handles = [self.point(*self.values[n:n + 2], axes) for n in (0, 2)]
        distances = [(event.position() - handle).manhattanLength() for handle in handles]
        index = distances.index(min(distances))
        if distances[index] <= 18:
            self.selected, self.drag_axes = index, axes

    def mouseMoveEvent(self, event):
        if self.selected < 0:
            return
        rect, lower, upper = self.drag_axes
        x = min(1., max(0., (event.position().x() - rect.left()) / rect.width()))
        y = min(3., max(-2., lower + (rect.bottom() - event.position().y()) / rect.height() * (upper - lower)))
        self.dragged.emit(self.selected, x, y)

    def mouseReleaseEvent(self, _event):
        self.selected = -1


class BezierDialog(QDialog):
    def __init__(self, parent, values):
        super().__init__(parent)
        self.setWindowTitle("Đường cong Bézier")
        root = QVBoxLayout(self)
        root.addWidget(QLabel("Kéo hai tay nắm hoặc nhập tọa độ của đoạn đến keyframe kế tiếp."))
        self.graph = BezierGraph(self)
        root.addWidget(self.graph)
        row = QHBoxLayout()
        self.fields = []
        for name, value in zip(("X1", "Y1", "X2", "Y2"), values):
            field = QDoubleSpinBox()
            field.setAccessibleName(name)
            field.setRange(0, 1) if name.startswith("X") else field.setRange(-2, 3)
            field.setDecimals(3)
            field.setSingleStep(.025)
            field.setValue(value)
            field.valueChanged.connect(self.sync_graph)
            row.addWidget(QLabel(name))
            row.addWidget(field)
            self.fields.append(field)
        root.addLayout(row)
        buttons = QDialogButtonBox(QDialogButtonBox.StandardButton.Ok | QDialogButtonBox.StandardButton.Cancel |
                                   QDialogButtonBox.StandardButton.Reset)
        buttons.accepted.connect(self.accept)
        buttons.rejected.connect(self.reject)
        buttons.button(QDialogButtonBox.StandardButton.Reset).clicked.connect(self.reset)
        root.addWidget(buttons)
        self.graph.dragged.connect(self.set_handle)
        self.sync_graph()

    def values(self):
        return tuple(field.value() for field in self.fields)

    def sync_graph(self):
        self.graph.values = self.values()
        self.graph.update()

    def set_handle(self, index, x, y):
        self.fields[2 * index].setValue(x)
        self.fields[2 * index + 1].setValue(y)

    def reset(self):
        for field, value in zip(self.fields, controls({})):
            field.setValue(value)
