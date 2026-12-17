from PySide6.QtCore import QRectF, Qt, Signal
from PySide6.QtGui import QColor, QFont, QImage, QPainter, QPen
from PySide6.QtWidgets import (
    QCheckBox, QColorDialog, QComboBox, QDialog, QDialogButtonBox, QDoubleSpinBox,
    QFontComboBox, QFormLayout, QHBoxLayout, QLabel, QPlainTextEdit, QPushButton, QTabWidget, QVBoxLayout, QWidget,
)

from timeline_project import Clip
from timeline_render import paint_text
from video_overlays import COVER_MODES, WATERMARK_MOTIONS, SubtitleCover, Watermark, cover_frame


def number(value, minimum=0., maximum=1., step=.01):
    field = QDoubleSpinBox()
    field.setRange(minimum, maximum)
    field.setDecimals(3)
    field.setSingleStep(step)
    field.setValue(value)
    return field


class ColorButton(QPushButton):
    def __init__(self, value):
        super().__init__(value)
        self.clicked.connect(self.choose)

    def choose(self):
        color = QColorDialog.getColor(QColor(self.text()), self, "Chọn màu")
        if color.isValid():
            self.setText(color.name())


class WatermarkDialog(QDialog):
    def __init__(self, parent, clip, duration, frame=None):
        super().__init__(parent)
        self.setWindowTitle("Watermark")
        self.resize(960, 625)
        root = QVBoxLayout(self)
        workspace = QTabWidget()
        root.addWidget(workspace, 1)
        create = QWidget()
        workspace.addTab(create, "Tạo watermark")
        create_layout = QVBoxLayout(create)
        create_layout.addWidget(QLabel("Tạo watermark", objectName="title"))
        create_layout.addWidget(QLabel("Watermark phủ toàn thời lượng, kể cả video thêm sau."))
        config = clip.watermark if clip else Watermark()
        self.text = QPlainTextEdit(clip.text if clip else "")
        self.text.setPlaceholderText("Tên thương hiệu hoặc kênh")
        self.text.setMaximumHeight(50)
        self.duration = number(duration / 1000, .05, 86400)
        self.style = QComboBox(self)
        self.style.addItem("Kiểu hiện tại", clip.style if clip else "")
        self.style.hide()
        self.font = QFontComboBox()
        self.font.setCurrentFont(QFont(clip.font_family if clip else "Segoe UI"))
        self.color = ColorButton(clip.color if clip else "#ffffff")
        self.bold = QCheckBox("Đậm")
        self.bold.setChecked(not clip or clip.base.get("font_weight", 700) >= 600)
        self.italic = QCheckBox("Nghiêng")
        self.italic.setChecked(config.italic)
        self.show_watermark = QCheckBox("Hiển thị watermark")
        self.show_watermark.setChecked(config.visible)
        self.motion = QComboBox()
        for key, label in WATERMARK_MOTIONS.items():
            self.motion.addItem(label, key)
        self.motion.setCurrentIndex(self.motion.findData(config.motion))
        self.interval = number(config.interval, .25, 60, .25)
        self.interval.setSuffix(" s")
        self.x = number(clip.base.get("x", .79) if clip else .79)
        self.y = number(clip.base.get("y", .12) if clip else .12)
        self.opacity = number(clip.base.get("opacity", .42) if clip else .42)
        self.size = number(clip.base.get("font_size", 34) if clip else 34, 12, 300, 1)
        self.size.setSuffix(" px")
        self.background = QCheckBox("Nền bo góc")
        self.background.setChecked(config.background)
        self.background_color = ColorButton(config.background_color)
        self.background_opacity = number(config.background_opacity)
        row = QHBoxLayout()
        create_layout.addLayout(row, 1)
        left = QVBoxLayout()
        row.addLayout(left, 3)
        left.addWidget(QLabel("Xem trước"))
        self.preview = WatermarkPreview(frame if frame is not None else QImage(), self)
        left.addWidget(self.preview, 1)
        left.addWidget(QLabel("Nhấp vào vị trí muốn đặt watermark."))
        tabs = QTabWidget()
        row.addWidget(tabs, 2)
        fonts = QHBoxLayout()
        fonts.addWidget(self.bold)
        fonts.addWidget(self.italic)
        for label, fields in (
            ("Chữ", (("", self.show_watermark), ("Nội dung", self.text), ("Phông chữ", self.font),
                     ("Kiểu chữ", fonts), ("Cỡ chữ", self.size), ("Độ hiện rõ", self.opacity))),
            ("Màu và nền", (("Màu chữ", self.color), ("Nền", self.background), ("Màu nền", self.background_color),
                           ("Độ đậm nền", self.background_opacity))),
            ("Chuyển động", (("Di chuyển", self.motion), ("Chu kỳ", self.interval), ("Vị trí ngang", self.x),
                            ("Vị trí dọc", self.y))),
        ):
            page = QWidget()
            form = QFormLayout(page)
            for name, field in fields:
                form.addRow(name, field)
            tabs.addTab(page, label)
        remove_page = QWidget()
        remove_layout = QVBoxLayout(remove_page)
        remove_layout.addWidget(QLabel("Xóa watermark chữ đã tạo trong dự án."))
        remove = QPushButton("Xóa watermark khỏi dự án")
        remove.setEnabled(clip is not None)
        remove.clicked.connect(self.remove)
        remove_layout.addWidget(remove)
        remove_layout.addStretch()
        workspace.addTab(remove_page, "Xóa watermark")
        workspace.setTabEnabled(1, clip is not None)
        self.remove_requested = False
        buttons = QDialogButtonBox(QDialogButtonBox.StandardButton.Ok | QDialogButtonBox.StandardButton.Cancel)
        self.confirm = buttons.button(QDialogButtonBox.StandardButton.Ok)
        self.confirm.setText("Áp dụng watermark")
        buttons.button(QDialogButtonBox.StandardButton.Cancel).setText("Hủy")
        buttons.accepted.connect(self.accept)
        buttons.rejected.connect(self.reject)
        root.addWidget(buttons)
        for field in (self.x, self.y, self.size, self.opacity, self.background_opacity, self.interval):
            field.valueChanged.connect(self.refresh_preview)
        for field in (self.show_watermark, self.bold, self.italic, self.background):
            field.toggled.connect(self.refresh_preview)
        self.text.textChanged.connect(self.refresh_preview)
        self.font.currentFontChanged.connect(self.refresh_preview)
        self.color.clicked.connect(self.refresh_preview)
        self.background_color.clicked.connect(self.refresh_preview)
        workspace.currentChanged.connect(self.refresh_preview)
        self.workspace = workspace
        self.refresh_preview()

    def remove(self):
        self.remove_requested = True
        self.accept()

    def refresh_preview(self, *_):
        self.confirm.setEnabled(bool(self.text.toPlainText().strip()) and self.workspace.currentIndex() == 0)
        self.preview.update()

    def values(self):
        return self.text.toPlainText().strip(), self.font.currentFont().family(), self.color.text()

    def config(self):
        return Watermark(self.motion.currentData(), self.interval.value(), self.background.isChecked(),
                         self.background_color.text(), self.background_opacity.value(), entire_project=True,
                         italic=self.italic.isChecked(), visible=self.show_watermark.isChecked())

    def layout_values(self):
        return {"x": self.x.value(), "y": self.y.value(), "opacity": self.opacity.value(),
                "font_size": self.size.value(), "font_weight": 700 if self.bold.isChecked() else 400}


class WatermarkPreview(QWidget):
    def __init__(self, frame, dialog):
        super().__init__()
        self.frame, self.dialog = frame, dialog
        self.setMinimumSize(400, 250)

    def canvas(self):
        aspect = self.frame.width() / self.frame.height() if not self.frame.isNull() else 16 / 9
        width = min(self.width(), self.height() * aspect)
        height = width / aspect
        return QRectF((self.width() - width) / 2, (self.height() - height) / 2, width, height)

    def paintEvent(self, _event):
        painter = QPainter(self)
        canvas = self.canvas()
        painter.fillRect(canvas, QColor("#101722"))
        if not self.frame.isNull():
            painter.drawImage(canvas, self.frame)
        text, font, color = self.dialog.values()
        if text and self.dialog.show_watermark.isChecked():
            base = self.dialog.layout_values()
            clip = Clip("preview", "", "", "text", 1, base=base, text=text, color=color,
                        font_family=font, watermark=self.dialog.config())
            painter.setClipRect(canvas)
            painter.setOpacity(base["opacity"])
            painter.translate(canvas.left() + base["x"] * canvas.width(), canvas.top() + base["y"] * canvas.height())
            paint_text(painter, clip, 0, canvas.width(), canvas.height())

    def mousePressEvent(self, event):
        canvas = self.canvas()
        if canvas.contains(event.position()):
            self.dialog.x.setValue((event.position().x() - canvas.left()) / canvas.width())
            self.dialog.y.setValue((event.position().y() - canvas.top()) / canvas.height())


class CoverPreview(QWidget):
    selected = Signal(object)

    def __init__(self, frame):
        super().__init__()
        self.setMinimumSize(360, 180)
        self.setAccessibleName("Kéo để chọn vùng che phụ đề")
        self.frame = frame
        self.processed = QImage()
        self.settings = SubtitleCover()
        self.drag_start = None
        self.drag_region = None
        self.show_result = False

    def screen_rect(self):
        width, height = (16, 9) if self.frame.isNull() else (self.frame.width(), self.frame.height())
        scale = min(self.width() / width, self.height() / height)
        w, h = width * scale, height * scale
        return QRectF((self.width() - w) / 2, (self.height() - h) / 2, w, h)

    def paintEvent(self, _event):
        rect = self.screen_rect()
        painter = QPainter(self)
        painter.fillRect(self.rect(), QColor("#101722"))
        if not self.frame.isNull():
            painter.drawImage(rect, self.processed if not self.processed.isNull() else self.frame)
        if not self.show_result:
            x, y, w, h = self.drag_region or self.settings.region
            box = QRectF(rect.x() + rect.width() * x, rect.y() + rect.height() * y,
                         rect.width() * w, rect.height() * h)
            painter.setPen(QPen(QColor("#85c7db"), 1.4))
            painter.drawRect(box)
            for point in (box.topLeft(), box.topRight(), box.bottomLeft(), box.bottomRight()):
                painter.fillRect(QRectF(point.x() - 3, point.y() - 3, 6, 6), QColor("#85c7db"))

    def normalized(self, point):
        rect = self.screen_rect()
        return (min(1., max(0., (point.x() - rect.x()) / rect.width())),
                min(1., max(0., (point.y() - rect.y()) / rect.height())))

    def mousePressEvent(self, event):
        if event.button() == Qt.MouseButton.LeftButton and not self.show_result:
            self.drag_start = self.normalized(event.position())

    def mouseMoveEvent(self, event):
        if self.drag_start is not None:
            ax, ay = self.drag_start
            bx, by = self.normalized(event.position())
            self.drag_region = (min(ax, bx), min(ay, by), abs(bx - ax), abs(by - ay))
            self.update()

    def mouseReleaseEvent(self, _event):
        if self.drag_region and min(self.drag_region[2:]) >= .005:
            self.selected.emit(self.drag_region)
        self.drag_start, self.drag_region = None, None
        self.update()

    def refresh(self, settings, show):
        self.settings = settings
        self.show_result = show
        self.processed = cover_frame(self.frame, settings) if show else QImage()
        self.update()


class CoverDialog(QDialog):
    def __init__(self, parent, existing, frame, source_name="", timing_tracks=()):
        super().__init__(parent)
        self.setWindowTitle("Che Sub")
        self.resize(920, 550)
        config = existing or SubtitleCover()
        root = QVBoxLayout(self)
        root.addWidget(QLabel("Che Sub", objectName="title"))
        root.addWidget(QLabel("Khoanh vùng phụ đề trên video mẫu. Áp dụng cho video hiện tại và video thêm sau."))
        body = QHBoxLayout()
        root.addLayout(body, 1)
        left = QVBoxLayout()
        body.addLayout(left, 3)
        left.addWidget(QLabel("Khung hình của clip"))
        if source_name:
            left.addWidget(QLabel(source_name))
        previews = QHBoxLayout()
        left.addLayout(previews)
        outline = QPushButton("Khoanh vùng")
        outline.setCheckable(True)
        outline.setChecked(True)
        self.show_cover = QPushButton("Xem kết quả")
        self.show_cover.setCheckable(True)
        from PySide6.QtWidgets import QButtonGroup
        modes = QButtonGroup(self)
        modes.addButton(outline)
        modes.addButton(self.show_cover)
        previews.addWidget(outline)
        previews.addWidget(self.show_cover)
        previews.addStretch()
        self.preview = CoverPreview(frame)
        left.addWidget(self.preview, 1)
        left.addWidget(QLabel("Kéo quanh vùng phụ đề trên khung hình."))
        form = QFormLayout()
        body.addLayout(form, 2)
        form.addRow(QLabel("Thiết lập vùng che"))
        self.enabled = QCheckBox("Bật che phụ đề gốc")
        self.enabled.setChecked(True)
        form.addRow(self.enabled)
        self.mode = QComboBox()
        for key, label in COVER_MODES.items():
            self.mode.addItem(label, key)
        self.mode.setCurrentIndex(self.mode.findData(config.mode))
        form.addRow("Cách che", self.mode)
        self.region = []
        for value in config.region:
            field = number(value)
            self.region.append(field)
        self.strength, self.rounding, self.feather = (number(value) for value in
                                                      (config.strength, config.rounding, config.feather))
        for name, field in (("Cường độ", self.strength), ("Bo góc", self.rounding), ("Mềm viền", self.feather)):
            form.addRow(name, field)
        self.color = ColorButton(config.color)
        form.addRow("Màu che", self.color)
        self.timing = QComboBox()
        self.timing.addItem("Dải cố định · toàn dự án", "")
        for track in timing_tracks:
            self.timing.addItem(track.name, track.id)
        self.timing.setCurrentIndex(max(0, self.timing.findData(config.track_id)))
        form.addRow("Khoảng thời gian", self.timing)
        reset = QPushButton("Đặt lại vùng che")
        reset.clicked.connect(lambda: self.select_region(SubtitleCover().region))
        form.addRow(reset)
        self.status = QLabel()
        form.addRow(self.status)
        self.remove_requested = False
        buttons = QDialogButtonBox(QDialogButtonBox.StandardButton.Ok | QDialogButtonBox.StandardButton.Cancel)
        if existing:
            remove = buttons.addButton("Bỏ vùng che", QDialogButtonBox.ButtonRole.DestructiveRole)
            remove.clicked.connect(self.remove)
        self.confirm = buttons.button(QDialogButtonBox.StandardButton.Ok)
        self.confirm.setText("Áp dụng vùng che")
        buttons.button(QDialogButtonBox.StandardButton.Cancel).setText("Hủy")
        buttons.accepted.connect(self.accept)
        buttons.rejected.connect(self.reject)
        root.addWidget(buttons)
        self.preview.selected.connect(self.select_region)
        self.mode.currentIndexChanged.connect(self.changed)
        self.color.clicked.connect(self.changed)
        self.show_cover.toggled.connect(self.changed)
        self.enabled.toggled.connect(self.changed)
        for field in (*self.region, self.strength, self.rounding, self.feather):
            field.valueChanged.connect(self.changed)
        self.changed()

    def config(self):
        return SubtitleCover(tuple(field.value() for field in self.region), self.mode.currentData(),
                             self.strength.value(), self.rounding.value(), self.feather.value(), self.color.text(),
                             self.timing.currentData())

    def select_region(self, values):
        x, y, width, height = (round(value, 3) for value in values)
        for field, value in zip(self.region, (x, y, min(width, 1 - x), min(height, 1 - y))):
            field.blockSignals(True)
            field.setValue(value)
            field.blockSignals(False)
        self.changed()

    def changed(self):
        settings = self.config()
        try:
            settings.validate()
        except ValueError as error:
            self.status.setText(str(error))
            self.confirm.setEnabled(False)
            return
        self.confirm.setEnabled(True)
        self.status.clear()
        self.preview.refresh(settings, self.enabled.isChecked() and self.show_cover.isChecked())

    def remove(self):
        self.remove_requested = True
        self.accept()
