from dataclasses import asdict, replace
from pathlib import Path
from subprocess import SubprocessError

from PySide6.QtCore import Qt
from PySide6.QtGui import QIcon
from PySide6.QtWidgets import (
    QCheckBox, QComboBox, QDialog, QDialogButtonBox, QDoubleSpinBox, QFileDialog, QFormLayout, QHBoxLayout,
    QLabel, QLineEdit, QPushButton, QScrollArea, QSlider, QSpinBox, QTabWidget, QVBoxLayout, QWidget,
)

from export_options import AUDIO_RATES, CODEC_LABELS, CONTAINER_CODECS, FPS_CHOICES, OPUS_RATES, QUALITY, RESOLUTIONS, ExportOptions
from export_presets import AUDIO_FIELDS, AUDIO_PRESETS, COLOR_FIELDS, COLOR_PRESETS
from studio_preferences import preference
from timeline_render import EXPORT_FORMATS, copy_source


def suggested_video_path(project_file):
    project_output = Path(project_file).with_suffix(".mp4")
    folder = preference("video-export-folder")
    if folder and Path(folder).is_dir():
        return Path(folder) / project_output.name
    return project_output


class ExportDialog(QDialog):
    def __init__(self, parent, project, suggested=None, *, compact=False):
        super().__init__(parent)
        self.project = project
        self.settings_only = suggested is None
        self.compact = compact and not self.settings_only
        self.setWindowTitle("Biến đổi video" if self.settings_only else "Xuất video · Rinachi Studio")
        self.resize(*((700, 740) if self.settings_only else (680, 625)))
        self.setMinimumSize(520, 475)
        layout = QVBoxLayout(self)
        if self.settings_only:
            self.setObjectName("transformDialog")
            self.setWindowIcon(QIcon(str(Path(__file__).resolve().parents[1] / "assets" / "workspace-brand.png")))
            self.setStyleSheet("""
                QDialog#transformDialog { background: #171c24; }
                QWidget#transformBody, QWidget#transformOff { background:#171c24; }
                QLabel#transformTitle { background:transparent; color:#edf2ff; font-size:22px; font-weight:600; }
                QLabel#transformHint { background:transparent; color:#94a8c5; }
                QLabel#transformMessage { background:transparent; }
                QLabel#transformSummary { background:#242e41; border:1px solid #455670; border-radius:8px; padding:8px; }
                QPushButton#transformToggle, QPushButton#transformSecondary { background:#243043; border:1px solid #435774; border-radius:6px; }
                QPushButton#transformToggle:checked { background:#9fc8ba; color:#18282b; border-color:#78a99a; }
                QPushButton#transformPrimary { background:#a1b5e0; color:#182034; border:1px solid #8297be; border-radius:6px; }
                QPushButton#transformPrimary:disabled { background:#39455b; color:#a8b4cb; }
            """)
            layout.setContentsMargins(18, 16, 18, 14)
            layout.setSpacing(10)
            heading = QLabel("Biến đổi video")
            heading.setObjectName("transformTitle")
            layout.addWidget(heading)
            hint = QLabel("Thiết lập riêng cho dự án này. Các tùy chọn được áp dụng khi xuất video.")
            hint.setObjectName("transformHint")
            hint.setWordWrap(True)
            layout.addWidget(hint)
            self.override = QPushButton()
            self.override.setObjectName("transformToggle")
            self.override.setCheckable(True)
            self.override.setFixedSize(170, 42)
            self.override.setAccessibleName("Bật biến đổi khi xuất")
            layout.addWidget(self.override, 0, Qt.AlignmentFlag.AlignHCenter)
            self.disabled_page = QWidget(objectName="transformOff")
            disabled = QVBoxLayout(self.disabled_page)
            disabled.setContentsMargins(0, 0, 0, 0)
            message = QLabel("Biến đổi đang tắt. Video được xuất theo thiết lập thông thường.",
                             objectName="transformMessage")
            message.setWordWrap(True)
            disabled.addWidget(message)
            disabled.addStretch()
            layout.addWidget(self.disabled_page, 1)
        else:
            location = QFormLayout()
            self.path = QLineEdit(str(suggested))
            row = QHBoxLayout()
            row.addWidget(self.path, 1)
            browse = QPushButton("Chọn…")
            browse.clicked.connect(self.browse)
            row.addWidget(browse)
            location.addRow("Nơi lưu", row)
            layout.addLayout(location)
        self.body = QWidget()
        if self.settings_only:
            self.body.setObjectName("transformBody")
        body = QVBoxLayout(self.body)
        body.setContentsMargins(0, 0, 0, 0)
        layout.addWidget(self.body, 1)
        mode_form = QFormLayout()
        self.mode = self.combo(mode_form, "Chế độ xuất", (
            ("Mã hóa lại timeline", "encode"), ("Đóng gói nguyên bản · không mã hóa lại", "copy"),
        ))
        body.addLayout(mode_form)
        self.tabs = QTabWidget()
        body.addWidget(self.tabs, 1)
        form = self.add_tab("Xuất")
        self.container = self.combo(form, "Định dạng",
                                    ((label.split(" (")[0], suffix) for suffix, (label, _, _) in EXPORT_FORMATS.items()))
        self.codec = self.combo(form, "Codec video", ())
        self.rate_control = self.combo(form, "Điều khiển chất lượng", (
            ("Bitrate mục tiêu", "bitrate"), ("Chất lượng cố định · CRF", "crf"),
        ))
        self.video_rate = self.number(form, "Bitrate video", .1, 150., " Mbps", decimals=1, slider=self.settings_only)
        self.quality = self.number(form, "Chất lượng · CRF", 0, 51, slider=self.settings_only)
        self.resolution = self.combo(form, "Độ phân giải · cạnh ngắn",
            [(f"Theo dự án · {project.width} × {project.height}", None)] +
            [(label, size) for size, label in RESOLUTIONS.items()])
        self.fps = self.combo(form, "FPS xuất",
            [(f"Theo dự án · {project.fps} FPS", None)] + [(f"{fps} FPS", fps) for fps in FPS_CHOICES])
        self.audio_rate = self.number(form, "Bitrate âm thanh", 32, 320, " kbps")
        self.sample_rate = self.combo(form, "Tần số lấy mẫu", ())
        self.channels = self.combo(form, "Kênh âm thanh",
                                    (("Stereo · 2 kênh", 2), ("Mono · 1 kênh", 1)))
        self.prefer_gpu = QCheckBox("Tự chọn GPU phù hợp, dự phòng CPU")
        form.addRow(self.prefer_gpu)
        self.strip = QCheckBox("Không sao chép metadata và chương từ nguồn")
        form.addRow(self.strip)

        form = self.add_tab("Âm thanh")
        self.source_gain = self.number(form, "Âm lượng tiếng gốc", 0, 200, " %")
        self.mute_source = QCheckBox("Tắt âm thanh gốc của video")
        form.addRow(self.mute_source)
        self.audio_preset = self.preset_combo(form, "Mẫu âm thanh", AUDIO_PRESETS)
        self.pitch_method = self.combo(form, "Xử lý cao độ", (
            ("Giữ đặc trưng giọng · Rubber Band", "rubberband"), ("Đổi cao độ cơ bản", "resample"),
        ))
        self.preserve_formants = QCheckBox("Giữ đặc trưng giọng khi đổi cao độ")
        form.addRow(self.preserve_formants)
        self.audio_parameters = self.parameters(form, AUDIO_FIELDS, (
            ("Cao độ", -8, 8, " bán cung", 1), ("Âm trầm · bass", -12, 12, " dB", 1),
            ("Âm cao · treble", -12, 12, " dB", 1), ("Lọc tần thấp", 0, 500, " Hz"),
            ("Lọc tần cao", 0, 22000, " Hz"), ("Tỷ lệ nén", 1, 10, "", 2),
            ("Âm trung", -12, 12, " dB", 1), ("Tần số âm trung", 100, 10000, " Hz"),
            ("Độ rộng EQ · Q", .1, 5, "", 2), ("Giảm âm xì", 0, 1, "", 2),
            ("Độ rộng stereo", 0, 2, "", 2), ("Giới hạn đỉnh tiếng gốc", -9, 0, " dB", 1),
        ))
        self.normalize_output = QCheckBox("Chuẩn hóa âm lượng bản hòa âm cuối · hai lượt")
        form.addRow(self.normalize_output)
        self.normalization = self.parameters(form, ("target_lufs", "target_peak", "target_lra"), (
            ("Âm lượng mục tiêu", -24, -10, " LUFS", 1), ("Đỉnh thực", -9, 0, " dBTP", 1),
            ("Dải động mục tiêu", 1, 20, " LU", 1),
        ))

        form = self.add_tab("Hình ảnh")
        self.color_preset = self.preset_combo(form, "Mẫu màu", COLOR_PRESETS)
        self.flip_horizontal, self.flip_vertical = QCheckBox("Lật ngang"), QCheckBox("Lật dọc")
        flips = QHBoxLayout()
        flips.addWidget(self.flip_horizontal)
        flips.addWidget(self.flip_vertical)
        form.addRow("Lật khung hình", flips)
        self.color_parameters = self.parameters(form, COLOR_FIELDS, (
            ("Độ sáng", -.4, .4, "", 2), ("Tương phản", .5, 2, "", 2),
            ("Bão hòa", 0, 2, "", 2), ("Gamma", .5, 2, "", 2), ("Sắc độ", -180, 180, " °", 1),
            ("Nhiệt độ màu", 2000, 12000, " K"), ("Ám màu", -.3, .3, "", 2),
            ("Làm nét", 0, 2, "", 2), ("Giảm nhiễu không gian", 0, 6, "", 2),
            ("Tối viền", 0, 1, "", 2), ("Phóng hình", 0, 40, " %", 1), ("Xoay và cắt giữa", -30, 30, " °", 1),
        ))
        self.transform_parameters = {**self.audio_parameters, **self.normalization, **self.color_parameters}
        self.write_uuid = QCheckBox("Thêm UUID riêng vào metadata của mỗi tệp xuất")
        self.checksums = QCheckBox("Xuất báo cáo SHA-256 và MD5 cạnh video")
        body.addWidget(self.write_uuid)
        body.addWidget(self.checksums)
        self.summary = QLabel()
        self.summary.setWordWrap(True)
        self.summary.setObjectName("transformSummary" if self.settings_only else "projectProfile")
        layout.addWidget(self.summary)

        if self.settings_only:
            footer = QHBoxLayout()
            footer.setSpacing(12)
            reset = QPushButton("Về mặc định", objectName="transformSecondary")
            reset.setFixedSize(93, 32)
            reset.clicked.connect(self.reset_settings)
            cancel = QPushButton("Hủy", objectName="transformSecondary")
            cancel.setFixedSize(50, 32)
            cancel.clicked.connect(self.reject)
            self.confirm = QPushButton("Áp dụng cho dự án", objectName="transformPrimary")
            self.confirm.setFixedSize(132, 32)
            self.confirm.clicked.connect(self.accept)
            footer.addWidget(reset)
            footer.addStretch()
            footer.addWidget(cancel)
            footer.addWidget(self.confirm)
            layout.addLayout(footer)
        else:
            buttons = QDialogButtonBox(QDialogButtonBox.StandardButton.Ok | QDialogButtonBox.StandardButton.Cancel)
            self.confirm = buttons.button(QDialogButtonBox.StandardButton.Ok)
            self.confirm.setText("Bắt đầu xuất")
            buttons.button(QDialogButtonBox.StandardButton.Cancel).setText("Hủy")
            buttons.accepted.connect(self.accept)
            buttons.rejected.connect(self.reject)
            layout.addWidget(buttons)
        self.encode_controls = (
            self.codec, self.rate_control, self.resolution, self.fps, self.audio_rate, self.sample_rate, self.channels,
            self.prefer_gpu,
        )
        self.loading = False
        self.copy_problem = ""
        try:
            copy_source(project)
        except (ValueError, OSError, RuntimeError, SubprocessError) as error:
            self.copy_problem = str(error)
        self.load_settings(project.export_settings)
        self.audio_preset.currentIndexChanged.connect(
            lambda: self.apply_preset(self.audio_preset, AUDIO_PRESETS, self.audio_parameters))
        self.color_preset.currentIndexChanged.connect(
            lambda: self.apply_preset(self.color_preset, COLOR_PRESETS, self.color_parameters))
        for control in (*self.audio_parameters.values(), self.pitch_method, self.preserve_formants):
            signal = (control.currentIndexChanged if isinstance(control, QComboBox)
                      else control.toggled if isinstance(control, QCheckBox) else control.valueChanged)
            signal.connect(lambda: self.mark_custom(self.audio_preset))
        for control in self.color_parameters.values():
            control.valueChanged.connect(lambda: self.mark_custom(self.color_preset))
        self.container.currentIndexChanged.connect(self.change_container)
        for control in self.findChildren(QComboBox):
            control.currentIndexChanged.connect(self.update_info)
        for control in (*self.findChildren(QSpinBox), *self.findChildren(QDoubleSpinBox)):
            control.valueChanged.connect(self.update_info)
        for control in self.findChildren(QCheckBox):
            control.toggled.connect(self.update_info)
        if self.settings_only:
            self.override.toggled.connect(self.update_info)
        else:
            self.path.textChanged.connect(self.update_info)
        if self.compact:
            self.setup_compact(layout)
        self.update_info()

    def setup_compact(self, layout):
        self.setMinimumSize(460, 380)
        self.resize(520, 430)
        self.body.hide()
        heading = QLabel("Thiết lập video xuất")
        heading.setObjectName("section")
        layout.insertWidget(0, heading)
        location = layout.itemAt(1).layout()
        location.insertRow(0, "Định dạng", self.container)
        initial = self.destination()
        candidate = initial
        sequence = 2
        while candidate.exists() or (self.checksums.isChecked() and
                candidate.with_suffix(candidate.suffix + ".checksums.txt").exists()):
            candidate = initial.with_stem(f"{initial.stem}-{sequence}")
            sequence += 1
        self.path.setText(str(candidate))
        self.clip_name = QLineEdit(candidate.stem)
        self.clip_name.setAccessibleName("Tên clip")
        location.insertRow(1, "Tên clip", self.clip_name)
        location.addRow("Độ phân giải", self.resolution)
        location.addRow("Khung hình/giây", self.fps)
        quality_label = (f"Theo Biến đổi · {self.video_rate.value():g} Mbps"
                         if self.rate_control.currentData() == "bitrate" else f"Theo thiết lập · CRF {self.quality.value()}")
        qualities = [(label, value) for value, label in QUALITY.items()]
        if self.project.export_settings is not None:
            qualities.insert(0, (quality_label, None))
        self.simple_quality = self.combo(location, "Chất lượng", qualities)
        self.saved_rate_control = self.rate_control.currentData()
        self.saved_quality = self.quality.value()
        self.select(self.simple_quality, None if self.project.export_settings is not None else self.saved_quality)
        self.simple_quality.currentIndexChanged.connect(self.change_quality)
        self.clip_name.textEdited.connect(self.change_name)
        self.path.textChanged.connect(self.sync_name)
        copying = self.mode.currentData() == "copy"
        self.simple_quality.setEnabled(not copying)

    def change_quality(self):
        quality = self.simple_quality.currentData()
        self.select(self.rate_control, self.saved_rate_control if quality is None else "crf")
        self.quality.setValue(self.saved_quality if quality is None else quality)

    def change_name(self, text):
        name = text.strip()
        if name and not any(char in name for char in '<>:"/\\|?*') and name not in (".", ".."):
            self.path.setText(str(Path(self.path.text()).with_name(name + self.container.currentData())))
        else:
            self.update_info()

    def sync_name(self):
        if not self.clip_name.hasFocus() and self.path.text().strip():
            self.clip_name.setText(Path(self.path.text()).stem)
        self.update_info()

    def add_tab(self, title):
        scroll = QScrollArea()
        scroll.setWidgetResizable(True)
        page = QWidget()
        scroll.setWidget(page)
        self.tabs.addTab(scroll, title)
        return QFormLayout(page)

    @staticmethod
    def combo(form, label, options):
        control = QComboBox()
        control.setAccessibleName(label)
        for text, key in options:
            control.addItem(text, key)
        form.addRow(label, control)
        return control

    @staticmethod
    def number(form, label, low, high, suffix="", decimals=0, slider=False):
        if decimals:
            control = QDoubleSpinBox()
            control.setDecimals(decimals)
            control.setSingleStep(10 ** -decimals)
        else:
            control = QSpinBox()
        control.setAccessibleName(label)
        control.setRange(low, high)
        control.setSuffix(suffix)
        if slider:
            factor = 10 ** decimals
            bar = QSlider(Qt.Orientation.Horizontal)
            bar.setRange(round(low * factor), round(high * factor))
            bar.valueChanged.connect(lambda value: control.setValue(value / factor if decimals else value))
            control.valueChanged.connect(lambda value: bar.setValue(round(value * factor)))
            control.setMinimumWidth(100)
            row_widget = QWidget()
            row = QHBoxLayout(row_widget)
            row.setContentsMargins(0, 0, 0, 0)
            row.addWidget(bar, 1)
            row.addWidget(control)
            form.addRow(label, row_widget)
            control.slider = bar
        else:
            form.addRow(label, control)
        return control

    @staticmethod
    def select(combo, key):
        combo.setCurrentIndex(max(0, combo.findData(key)))

    def preset_combo(self, form, label, presets):
        return self.combo(form, label, [*((title, key) for key, (title, _) in presets.items()), ("Tùy chỉnh", "")])

    def parameters(self, form, names, definitions):
        return {name: self.number(form, *definition) for name, definition in zip(names, definitions, strict=True)}

    def mark_custom(self, combo):
        if not self.loading:
            self.select(combo, "")

    def apply_preset(self, combo, presets, parameters):
        if self.loading or not combo.currentData():
            return
        self.loading = True
        try:
            for control, value in zip(parameters.values(), presets[combo.currentData()][1], strict=True):
                control.setValue(value)
            if combo is self.audio_preset:
                self.select(self.pitch_method, "rubberband")
                self.preserve_formants.setChecked(True)
        finally:
            self.loading = False

    def load_settings(self, preset):
        self.loading = True
        defaults = (ExportOptions(fps=30, rate_control="bitrate", audio_kbps=192, sample_rate=48000, channels=2,
                                  write_uuid=True, checksums=True, prefer_gpu=True, audio_preset="balanced",
                                  color_preset="finish", pitch_method="rubberband", normalize_output=True,
                                  **dict(zip(AUDIO_FIELDS, AUDIO_PRESETS["balanced"][1], strict=True)),
                                  **dict(zip(COLOR_FIELDS, COLOR_PRESETS["finish"][1], strict=True)))
                    if self.settings_only and preset is None else ExportOptions(sample_rate=44100 if self.compact else None))
        settings = replace(defaults, **{name: value for name, value in (preset or {}).items() if name != "container"})
        if self.settings_only:
            self.override.setChecked(preset is not None)
        self.select(self.container, (preset or {}).get("container", ".mp4"))
        self.change_container(settings.codec, settings.sample_rate or 48000)
        for combo, key in ((self.mode, settings.mode), (self.rate_control, "crf" if settings.rate_control == "legacy"
                            else settings.rate_control), (self.channels, settings.channels or 2),
                           (self.resolution, settings.short_edge), (self.fps, settings.fps)):
            if key is not None and combo.findData(key) < 0 and combo in (self.resolution, self.fps):
                suffix = " px" if combo == self.resolution else " FPS"
                combo.addItem(f"{key}{suffix}", key)
            self.select(combo, key)
        for control, value in ((self.video_rate, settings.video_kbps / 1000), (self.quality, settings.crf),
                               (self.audio_rate, settings.audio_kbps or 192), (self.source_gain, settings.source_gain)):
            control.setValue(value)
        for name, control in self.transform_parameters.items():
            control.setValue(getattr(settings, name))
        self.select(self.audio_preset, settings.audio_preset)
        self.select(self.color_preset, settings.color_preset)
        self.select(self.pitch_method, settings.pitch_method)
        for control, value in ((self.strip, settings.strip_metadata), (self.write_uuid, settings.write_uuid),
                               (self.checksums, settings.checksums), (self.prefer_gpu, settings.prefer_gpu),
                               (self.mute_source, settings.mute_source), (self.preserve_formants, settings.preserve_formants),
                               (self.normalize_output, settings.normalize_output),
                               (self.flip_horizontal, settings.flip_horizontal), (self.flip_vertical, settings.flip_vertical)):
            control.setChecked(value)
        self.loading = False
        self.update_info()

    def reset_settings(self):
        self.load_settings(None)

    def change_container(self, codec_or_index=None, sample_rate=None):
        suffix = self.container.currentData()
        codec = codec_or_index if isinstance(codec_or_index, str) else self.codec.currentData()
        sample_rate = sample_rate or self.sample_rate.currentData() or 48000
        for control in (self.codec, self.sample_rate):
            control.blockSignals(True)
            control.clear()
        for key in CONTAINER_CODECS[suffix]:
            self.codec.addItem(CODEC_LABELS[key], key)
        self.select(self.codec, codec)
        for rate in (OPUS_RATES if suffix == ".webm" else AUDIO_RATES):
            self.sample_rate.addItem(f"{rate} Hz", rate)
        self.select(self.sample_rate, sample_rate if self.sample_rate.findData(sample_rate) >= 0 else 48000)
        for control in (self.codec, self.sample_rate):
            control.blockSignals(False)
        if not self.settings_only and self.path.text().strip():
            try:
                self.path.setText(str(self.destination()))
            except ValueError:
                pass

    def browse(self):
        suffix = self.container.currentData()
        path, _ = QFileDialog.getSaveFileName(self, "Nơi lưu video", str(self.destination()) if self.path.text().strip() else "",
                                              EXPORT_FORMATS[suffix][0], options=QFileDialog.Option.DontConfirmOverwrite)
        if path:
            self.path.setText(path)

    def destination(self):
        return Path(self.path.text().strip()).expanduser().with_suffix(self.container.currentData())

    def project_settings(self):
        return ({"container": self.container.currentData(), **asdict(self.options())} if self.override.isChecked() else None)

    def options(self):
        return ExportOptions(
            short_edge=self.resolution.currentData(), fps=self.fps.currentData(), crf=self.quality.value(),
            codec=self.codec.currentData(), rate_control=self.rate_control.currentData(),
            video_kbps=round(self.video_rate.value() * 1000), audio_kbps=self.audio_rate.value(),
            sample_rate=self.sample_rate.currentData(), channels=self.channels.currentData(),
            strip_metadata=self.strip.isChecked(), write_uuid=self.write_uuid.isChecked(), checksums=self.checksums.isChecked(),
            prefer_gpu=self.prefer_gpu.isChecked(),
            mode=self.mode.currentData(), source_gain=self.source_gain.value(), mute_source=self.mute_source.isChecked(),
            audio_preset=self.audio_preset.currentData(), color_preset=self.color_preset.currentData(),
            pitch_method=self.pitch_method.currentData(), preserve_formants=self.preserve_formants.isChecked(),
            normalize_output=self.normalize_output.isChecked(),
            flip_horizontal=self.flip_horizontal.isChecked(), flip_vertical=self.flip_vertical.isChecked(),
            **{name: control.value() for name, control in self.transform_parameters.items()},
        )

    def update_info(self, *_):
        if self.loading:
            return
        if self.settings_only:
            enabled = self.override.isChecked()
            self.override.setText("Đang bật" if enabled else "Đang tắt")
            self.body.setVisible(enabled)
            self.disabled_page.setVisible(not enabled)
            self.summary.setVisible(enabled)
            if not enabled:
                self.confirm.setEnabled(True)
                return
        options = self.options()
        copying = options.mode == "copy"
        for control in self.encode_controls:
            control.setEnabled(not copying)
        self.tabs.setTabEnabled(1, not copying)
        self.tabs.setTabEnabled(2, not copying)
        self.video_rate.setEnabled(not copying and options.rate_control == "bitrate")
        self.quality.setEnabled(not copying and options.rate_control != "bitrate")
        if self.settings_only:
            self.video_rate.slider.setEnabled(self.video_rate.isEnabled())
            self.quality.slider.setEnabled(self.quality.isEnabled())
        for control in (self.source_gain, self.audio_preset, self.pitch_method, *self.audio_parameters.values()):
            control.setEnabled(not options.mute_source)
        self.preserve_formants.setEnabled(not options.mute_source and options.pitch_method == "rubberband")
        for control in self.normalization.values():
            control.setEnabled(options.normalize_output)
        try:
            options.validate(self.container.currentData())
        except ValueError as error:
            self.summary.setText(str(error))
            self.confirm.setEnabled(False)
            return
        if not self.settings_only:
            try:
                dest = self.destination()
                valid_path = bool(self.path.text().strip()) and dest.is_absolute() and dest.parent.is_dir()
                if self.compact and hasattr(self, "clip_name"):
                    valid_path = valid_path and self.clip_name.text().strip() == dest.stem
                valid_path = valid_path and not dest.is_dir()
            except (OSError, ValueError, RuntimeError):
                valid_path = False
            if valid_path and (dest.exists() or (options.checksums and
                    dest.with_suffix(dest.suffix + ".checksums.txt").exists())):
                self.summary.setText("Tệp xuất hoặc báo cáo đã tồn tại. Chọn tên khác.")
                self.confirm.setEnabled(False)
                return
            if not valid_path:
                self.summary.setText("Chọn đường dẫn lưu video.")
                self.confirm.setEnabled(False)
                return
        self.confirm.setEnabled(not copying or not self.copy_problem)
        if copying:
            self.summary.setText(self.copy_problem or "Giữ codec và các thông số của clip nguồn.")
            return
        width, height = options.size(self.project.width, self.project.height)
        fps = options.fps or self.project.fps
        video = f"{options.video_kbps / 1000:g} Mbps" if options.rate_control == "bitrate" else f"CRF {options.crf}"
        self.summary.setText(f"{self.container.currentData()[1:].upper()} · {CODEC_LABELS[options.codec]} · "
                             f"{width} × {height} · {fps} FPS\n{video} · Tiếng {options.audio_kbps} kbps")
