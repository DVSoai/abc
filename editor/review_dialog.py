from concurrent.futures import ThreadPoolExecutor
from dataclasses import replace
from functools import partial
from importlib.util import find_spec
import json
import os
from pathlib import Path
from xml.etree import ElementTree
from zipfile import BadZipFile

from PySide6.QtCore import Qt, QTimer, QUrl
from PySide6.QtGui import QDesktopServices, QIcon
from PySide6.QtWidgets import (
    QApplication, QButtonGroup, QCheckBox, QComboBox, QDialog, QDialogButtonBox, QFileDialog, QFormLayout,
    QGroupBox, QHBoxLayout, QLabel, QLineEdit, QListWidget, QListWidgetItem, QPlainTextEdit,
    QPushButton, QSpinBox, QVBoxLayout, QWidget,
)

from editor_icons import editor_icon
from dubbing_local_voice import ENGINES as LOCAL_ENGINES, choices as local_voice_choices, model_directory
from review_providers import capcut_service_url, capcut_voices, gemini_models, tag_capcut_voice
from studio_preferences import dubbing_number, preference, voiceover_rate
from timeline_review import ReviewOptions, read_context, review_defaults, review_profile_notes, review_timing
from timeline_widget import clock


class ReviewDialog(QDialog):
    def __init__(self, parent, project, selected, voices, directory, *, dubbing=False):
        super().__init__(parent)
        self.dubbing = dubbing
        self.position = parent.position if dubbing else 0
        heading = "Lồng tiếng AI" if dubbing else "Review phim"
        self.setWindowTitle("Lồng tiếng" if dubbing else heading)
        self.setWindowIcon(QIcon(str(Path(__file__).resolve().parents[1] / "assets" / "workspace-brand.png")))
        self.resize(1080, 650)
        self.setMinimumSize(800, 530)
        self.setObjectName("movieSpeechDialog")
        self.setStyleSheet("""
            QDialog#movieSpeechDialog, QFrame#movieSpeechHeader { background:#1b212a; }
            QLabel#movieSpeechTitle { background:transparent; color:#e9eef9; font-size:22px; font-weight:700; }
            QLabel#movieSpeechMuted { background:transparent; color:#9aacC5; }
            QWidget#movieSpeechBar { background:#29364c; border:1px solid #3d4e69; border-radius:8px; }
            QWidget#movieSpeechBar QLabel { background:transparent; }
            QGroupBox#movieSpeechCard { border:1px solid #3b4659; border-radius:9px; margin-top:10px; padding:8px; font-weight:600; }
            QGroupBox#movieSpeechCard::title { subcontrol-origin:margin; left:11px; padding:1px 5px; color:#e3edf9; }
            QPushButton#movieSpeechMode:checked { background:#2b3850; border-color:#98afdd; }
            QPushButton#movieSpeechLink { border:0; background:transparent; padding:3px 7px; color:#a9bde2; }
            QPushButton#movieSpeechPrimary { background:#9eb2dd; color:#141d30; font-weight:700; border-radius:5px; }
            QPushButton#movieSpeechPrimary:disabled { background:#354256; color:#a5b1c6; }
        """)
        self.voices = voices
        self.capcut_catalog = []
        self.lookups = {}
        self.selected = selected
        self.sources = {
            "subtitles": [clip for clip in project.clips if clip.kind == "text" and clip.text.strip()
                          and clip.watermark is None and clip.logo is None],
            "audio": [clip for clip in project.clips if clip.kind in ("audio", "video") and clip.has_audio],
        }
        self.tracks = project.tracks
        self.mode = "audio" if self.sources["audio"] and (not self.sources["subtitles"] or selected in self.sources["audio"]) else "subtitles"
        if dubbing and not any(self.sources.values()):
            self.mode = "manual"
        self.choices = {}
        layout = QVBoxLayout(self)
        layout.setContentsMargins(17, 12, 17, 13)
        layout.setSpacing(9)
        header = QHBoxLayout()
        icon = QLabel()
        icon.setPixmap(editor_icon("voice" if dubbing else "media").pixmap(19, 19))
        header.addWidget(icon)
        names = QVBoxLayout()
        names.setSpacing(3)
        names.addWidget(QLabel(heading, objectName="movieSpeechTitle"))
        name = QLabel(project.name)
        name.setObjectName("movieSpeechMuted")
        name.setTextFormat(Qt.TextFormat.PlainText)
        names.addWidget(name)
        header.addLayout(names, 1)
        setup_button = QPushButton("Thiết lập trước khi chạy")
        setup_button.setCheckable(True)
        header.addWidget(setup_button)
        layout.addLayout(header)
        bar = QWidget(objectName="movieSpeechBar")
        bar_row = QHBoxLayout(bar)
        bar_row.setContentsMargins(12, 4, 8, 4)
        bar_row.addWidget(QLabel("AI dịch lời thoại" if dubbing else "AI viết lời dẫn"))
        self.provider_summary = QLabel()
        bar_row.addWidget(self.provider_summary, 1)
        open_setup = QPushButton("Thiết lập nguồn ›", objectName="movieSpeechLink")
        open_setup.clicked.connect(setup_button.toggle)
        bar_row.addWidget(open_setup)
        layout.addWidget(bar)
        setup = QGroupBox("Dịch lời thoại" if dubbing else "Viết lời dẫn", objectName="movieSpeechCard")
        setup.hide()
        setup_button.toggled.connect(setup.setVisible)
        settings = QFormLayout(setup)
        self.provider = QComboBox()
        self.provider.addItem("Cục bộ · Giữ nguyên lời thoại" if dubbing else "Cục bộ · Tóm tắt trích chọn", False)
        if dubbing:
            self.provider.setItemText(0, "Giữ nguyên lời thoại")
            self.provider.addItem("Trực tuyến · Theo Cấu hình AI", "online")
            self.provider.addItem("Cục bộ · Theo Cấu hình AI", "local")
        self.provider.addItem("Trực tuyến · Gemini API", True)
        if dubbing:
            self.provider.setCurrentIndex(max(0, self.provider.findData(preference("voiceover-translation"))))
        if not dubbing:
            mode, _ = review_defaults()
            self.provider.insertItem(0, "Theo Thiết lập chung · "+("Trực tuyến" if mode=="online" else "Cục bộ"), "configured")
            self.provider.setCurrentIndex(0)
        settings.addRow(self.provider)
        self.key = QLineEdit(os.environ.get("GEMINI_API_KEY", ""))
        self.key.setEchoMode(QLineEdit.EchoMode.Password)
        self.key.setPlaceholderText("Khóa API Gemini")
        self.model = QComboBox()
        self.model.setEditable(True)
        self.model.setEditText(os.environ.get("RINACHI_REVIEW_GEMINI_MODEL") or preference("review-model") or "gemini-3.8-flash")
        self.remote = QWidget()
        remote = QHBoxLayout(self.remote)
        remote.setContentsMargins(0, 0, 0, 0)
        remote.addWidget(self.key, 1)
        remote.addWidget(self.model, 1)
        self.get_models = QPushButton("Lấy danh sách model Gemini")
        self.get_models.clicked.connect(self.load_models)
        remote.addWidget(self.get_models)
        settings.addRow(self.remote)
        self.remote_notice = QLabel()
        self.remote_notice.setWordWrap(True)
        settings.addRow(self.remote_notice)
        layout.addWidget(setup)

        columns = QHBoxLayout()
        source_box = QGroupBox("01   Nội dung nguồn", objectName="movieSpeechCard")
        source = QVBoxLayout(source_box)
        modes = QHBoxLayout()
        group = QButtonGroup(self)
        source_modes = [("subtitles", "Layer phụ đề", "subtitle"), ("audio", "Âm thanh gốc", "audio")]
        if dubbing:
            source_modes.append(("manual", "Nhập văn bản", "text"))
        for mode, label, icon in source_modes:
            button = QPushButton(editor_icon(icon), label)
            button.setCheckable(True)
            button.setChecked(mode == self.mode)
            button.setEnabled(mode == "manual" or bool(self.sources[mode]))
            button.setObjectName("movieSpeechMode")
            button.clicked.connect(lambda checked, value=mode: self.select_mode(value))
            group.addButton(button)
            modes.addWidget(button)
        source.addLayout(modes)
        self.layer = QComboBox()
        self.layer_heading = QLabel()
        self.layer_heading.setObjectName("movieSpeechMuted")
        self.items = QListWidget()
        self.items.setMinimumHeight(100)
        self.items.setMaximumHeight(145)
        source.addWidget(self.layer_heading)
        source.addWidget(self.layer)
        self.selection = QPushButton(objectName="movieSpeechLink")
        self.selection.setCheckable(True)
        self.selection.toggled.connect(self.items.setVisible)
        source.addWidget(self.selection, 0, Qt.AlignmentFlag.AlignRight)
        source.addWidget(self.items)
        self.items.hide()
        self.manual = QPlainTextEdit()
        self.manual.setPlaceholderText("Nhập lời thoại để đọc tại đầu phát.")
        self.manual.setMaximumHeight(115)
        source.addWidget(self.manual)
        context_form = QFormLayout()
        self.language = QComboBox()
        for label, value in (("Tự nhận diện", ""), ("Tiếng Việt", "vi"), ("Tiếng Anh", "en"),
                             ("Tiếng Trung", "zh"), ("Tiếng Nhật", "ja"), ("Tiếng Hàn", "ko")):
            self.language.addItem(label, value)
        self.language.setCurrentIndex(max(0, self.language.findData(preference("stt-language"))))
        context_form.addRow("Ngôn ngữ nguồn", self.language)
        self.character = QLineEdit()
        self.character.setPlaceholderText("Tên nhân vật chính (tùy chọn)")
        context_form.addRow("Nhân vật chính", self.character)
        source.addLayout(context_form)
        context_label = QHBoxLayout()
        context_label.addWidget(QLabel("Ngữ cảnh cốt truyện"))
        context_label.addStretch(1)
        import_context = QPushButton("Mở Word / TXT…")
        import_context.clicked.connect(self.import_context)
        context_label.addWidget(import_context)
        if not dubbing:
            source.addLayout(context_label)
        else:
            import_context.hide()
            self.character.hide()
            context_form.labelForField(self.character).hide()
        self.context = QPlainTextEdit()
        self.context.setPlainText(preference("review-context") if dubbing else review_profile_notes(preference("review-style")))
        self.context.setPlaceholderText("Bổ sung tóm tắt hoặc bối cảnh (tùy chọn)")
        self.context.setFixedHeight(62)
        if not dubbing:
            source.addWidget(self.context)
        else:
            self.context.hide()
        source.addStretch()
        columns.addWidget(source_box, 1)

        voice_box = QGroupBox("02   Giọng đọc & đầu ra", objectName="movieSpeechCard")
        voice_column = QVBoxLayout(voice_box)
        voice_form = QFormLayout()
        self.engine = QComboBox()
        default_engine = preference("voiceover-engine") if dubbing else ""
        legacy_windows = default_engine == "windows" or (
            not default_engine and preference("voiceover-cast-engine") == "windows"
        )
        if voices and (not dubbing or legacy_windows):
            self.engine.addItem("Giọng Windows · trên máy", "windows")
        for identifier,name in LOCAL_ENGINES.items():
            self.engine.addItem(name+" · trên máy",identifier)
        if find_spec("edge_tts"):
            self.engine.addItem("Microsoft Edge TTS · trực tuyến", "edge")
        if not dubbing:
            self.engine.addItem("CapCut Web · dùng tài khoản Pro", "capcut-web")
        self.engine.addItem("CapCut TTS · trực tiếp hoặc dịch vụ riêng", "capcut")
        self.engine.addItem("Google TTS" if dubbing else "Google Cloud TTS · tiếng Việt", "google")
        configured_service = (os.environ.get("RINACHI_CAPCUT_TTS_URL") or "").strip() or preference("review-capcut-url").strip()
        if not dubbing:
            configured_service = preference("review-capcut-url").strip() or configured_service
        if dubbing and preference("tts-capcut-private") == "1":
            configured_service = preference("tts-capcut-url").strip() or configured_service
        if dubbing and preference("voiceover-capcut-private") == "1":
            configured_service = preference("voiceover-capcut-url").strip()
        if dubbing and not default_engine and preference("voiceover-cast") == "1":
            cast_source = preference("voiceover-cast-engine", "capcut")
            if cast_source != "capcut" or configured_service:
                default_engine = cast_source
        initial_engine = (default_engine or "capcut") if dubbing else (preference("review-voice-engine") or "capcut-web")
        if initial_engine == "capcut-direct" or (dubbing and preference("voiceover-capcut-private") == "0"):
            configured_service = ""
        if initial_engine == "capcut-direct":
            initial_engine = "capcut"
        engine_index = self.engine.findData(initial_engine)
        if dubbing and engine_index < 0:
            engine_index = self.engine.findData("capcut")
        if engine_index >= 0:
            self.engine.setCurrentIndex(engine_index)
        self.voice_language = QComboBox()
        self.voice = QComboBox()
        voice_form.addRow("Nguồn giọng", self.engine)
        voice_form.addRow("Ngôn ngữ", self.voice_language)
        voice_form.addRow("Giọng đọc", self.voice)
        voice_column.addLayout(voice_form)
        self.capcut_setup = QWidget()
        service = QHBoxLayout(self.capcut_setup)
        service.setContentsMargins(0, 0, 0, 0)
        self.capcut_url = QLineEdit(configured_service)
        if dubbing and configured_service:
            self.capcut_catalog = [tag_capcut_voice(item) for item in self.saved_dubbing_voices("capcut")]
        saved_voice = preference("review-voice-id").split("\t", 1)
        if configured_service and not self.capcut_catalog and len(saved_voice) == 2 and self.capcut_url.text() == preference("review-capcut-url"):
            self.capcut_catalog = [{"id": saved_voice[0], "name": saved_voice[1], "language": "vi-VN"}]
        self.capcut_url.setPlaceholderText("Để trống để dùng kết nối trực tiếp")
        self.capcut_url.textChanged.connect(self.capcut_url_changed)
        service.addWidget(self.capcut_url, 1)
        self.get_voices = QPushButton("Tải giọng tiếng Việt")
        self.get_voices.clicked.connect(self.load_voices)
        service.addWidget(self.get_voices)
        voice_column.addWidget(self.capcut_setup)
        self.voice_notice = QLabel()
        self.voice_notice.setWordWrap(True)
        voice_column.addWidget(self.voice_notice)
        self.quotes = QCheckBox("Văn bản trích dẫn")
        self.quotes.setChecked(True)
        if dubbing:
            self.quotes.hide()
            self.original_captions = QCheckBox("Thêm phụ đề gốc")
            self.dubbed_captions = QCheckBox("Phụ đề theo giọng lồng")
            self.cover_original = QCheckBox("Tự động che phụ đề gốc trong video")
            self.rate = QSpinBox()
            self.rate.setRange(-10, 10)
            self.rate.setValue(0 if preference("voiceover-speed") else voiceover_rate())
            if not preference("voiceover-speed") and self.rate.value():
                voice_form.addRow("Tốc độ Windows đã lưu", self.rate)
            self.dub_speed = QSpinBox()
            self.dub_speed.setRange(50, 150)
            self.dub_speed.setSuffix("%")
            self.dub_speed.setValue(dubbing_number("voiceover-speed", 50, 150, 100))
            self.dub_gap = QSpinBox()
            self.dub_gap.setRange(0, 1000)
            self.dub_gap.setSuffix(" ms")
            self.dub_gap.setValue(dubbing_number("voiceover-gap-ms", 0, 1000, 500))
            voice_form.addRow("Tốc độ đọc", self.dub_speed)
            voice_form.addRow("Dùng khoảng trống", self.dub_gap)
            self.dub_speed.valueChanged.connect(self.refresh)
            self.cast = QCheckBox("Bật lồng tiếng giọng nam nữ")
            self.cast.setChecked(preference("voiceover-cast") == "1")
            voice_form.addRow(self.cast)
            self.cast_male = QComboBox()
            self.cast_female = QComboBox()
            self.cast_choices = {}
            voice_form.addRow("Giọng nam", self.cast_male)
            voice_form.addRow("Giọng nữ", self.cast_female)
            for gender, picker in (("male", self.cast_male), ("female", self.cast_female)):
                picker.setEnabled(self.cast.isChecked())
                self.cast.toggled.connect(picker.setEnabled)
                picker.activated.connect(lambda _, role=gender, control=picker: self.cast_choices.__setitem__(
                    self.cast_key(role), control.currentData()))
            for checkbox in (self.original_captions, self.dubbed_captions, self.cover_original):
                voice_column.addWidget(checkbox)
        else:
            voice_column.addWidget(self.quotes)
        voice_column.addStretch(1)
        columns.addWidget(voice_box, 1)
        layout.addLayout(columns, 1)

        output_box = QGroupBox("Thư mục lưu kết quả", objectName="movieSpeechCard")
        output = QHBoxLayout(output_box)
        self.directory = QLineEdit((preference("review-output") if not dubbing else "") or str(directory))
        output.addWidget(self.directory, 1)
        browse = QPushButton("Chọn thư mục…")
        browse.clicked.connect(self.choose_directory)
        output.addWidget(browse)
        layout.addWidget(output_box)
        self.status = QLabel("Giữ nguyên video gốc · Thêm âm thanh vào timeline." if dubbing
                             else "Lời dẫn sẽ được thêm vào lớp Review phim trên timeline.")
        self.status.setTextFormat(Qt.TextFormat.PlainText)
        self.status.setWordWrap(True)
        footer = QHBoxLayout()
        footer.addWidget(self.status, 1)
        cancel = QPushButton("Hủy")
        cancel.clicked.connect(self.reject)
        self.confirm = QPushButton(editor_icon("voice" if dubbing else "media"), "Tạo lồng tiếng" if dubbing else "Tạo review phim")
        self.confirm.setObjectName("movieSpeechPrimary")
        self.confirm.setMinimumSize(139, 34)
        self.confirm.clicked.connect(self.accept)
        footer.addWidget(cancel)
        footer.addWidget(self.confirm)
        layout.addLayout(footer)

        self.provider.currentIndexChanged.connect(self.refresh)
        self.key.textChanged.connect(self.refresh)
        self.model.currentTextChanged.connect(self.refresh)
        self.layer.currentIndexChanged.connect(self.populate_items)
        self.items.itemChanged.connect(self.remember_items)
        self.engine.currentIndexChanged.connect(self.populate_languages)
        self.voice_language.currentIndexChanged.connect(self.populate_voices)
        self.voice.currentIndexChanged.connect(self.refresh)
        self.directory.textChanged.connect(self.refresh)
        self.manual.textChanged.connect(self.refresh)
        self.wait_lookup = QTimer(self, interval=80)
        self.wait_lookup.timeout.connect(self.collect_lookups)
        self.finished.connect(self.wait_lookup.stop)
        self.select_mode(self.mode)
        self.populate_languages()

    def select_mode(self, mode):
        self.mode = mode
        manual = mode == "manual"
        self.manual.setVisible(manual)
        self.layer.setVisible(not manual)
        self.layer_heading.setVisible(not manual)
        self.selection.setVisible(not manual)
        self.items.setVisible(not manual and self.selection.isChecked())
        self.layer_heading.setText("Âm thanh để tạo phụ đề" if mode == "audio" else "Layer phụ đề")
        self.language.setEnabled(mode == "audio" or self.dubbing)
        self.layer.blockSignals(True)
        self.layer.clear()
        available = {clip.track for clip in self.sources.get(mode, ())}
        for track in self.tracks:
            if track.id in available:
                self.layer.addItem(track.name, track.id)
        if self.selected:
            selected = self.layer.findData(self.selected.track)
            if selected >= 0:
                self.layer.setCurrentIndex(selected)
        self.layer.blockSignals(False)
        self.populate_items()

    def populate_items(self):
        self.items.blockSignals(True)
        self.items.clear()
        for clip in sorted(self.sources.get(self.mode, ()), key=lambda item: item.start):
            if clip.track == self.layer.currentData():
                label = clip.text if self.mode == "subtitles" else Path(clip.path).name
                text = " ".join(label.split())
                item = QListWidgetItem(f"{clock(clip.start)}    {text[:140]}")
                item.setToolTip(text)
                item.setData(Qt.ItemDataRole.UserRole, clip.id)
                item.setCheckState(self.choices.get(clip.id, Qt.CheckState.Checked))
                self.items.addItem(item)
        self.items.blockSignals(False)
        self.refresh()

    def remember_items(self, item):
        self.choices[item.data(Qt.ItemDataRole.UserRole)] = item.checkState()
        self.refresh()

    def checked_ids(self):
        return {self.items.item(index).data(Qt.ItemDataRole.UserRole) for index in range(self.items.count())
                if self.items.item(index).checkState() == Qt.CheckState.Checked}

    def saved_dubbing_voices(self, source):
        if source == "capcut" and (preference("voiceover-capcut-catalog-url") != self.capcut_url.text().strip().rstrip("/")):
            return []
        try:
            metadata = json.loads(preference("voiceover-online-records-" + source) or "[]")
            if isinstance(metadata, list) and metadata:
                return metadata
            records = json.loads(preference("voiceover-online-catalog-" + source) or "{}")
            genders = {"vi-VN-NamMinhNeural": "male", "vi-VN-HoaiMyNeural": "female"} if source == "edge" else {}
            return [{"id": key, "name": title, "language": locale, "gender": genders.get(key, "")}
                    for key, value in records.items() if " · " in value for title, locale in [value.rsplit(" · ", 1)]]
        except (ValueError, AttributeError, TypeError):
            return []

    def available_voices(self):
        engine = self.engine.currentData()
        if engine in LOCAL_ENGINES:
            return local_voice_choices(engine)
        if engine == "edge":
            if self.dubbing:
                loaded = self.saved_dubbing_voices("edge")
                if loaded:
                    return loaded
            defaults = [{"name": "Nữ · Hoài My", "id": "vi-VN-HoaiMyNeural", "language": "vi-VN", "gender": "female"},
                        {"name": "Nam · Nam Minh", "id": "vi-VN-NamMinhNeural", "language": "vi-VN", "gender": "male"}]
            saved = preference("review-voice-id").split("\t", 1)[0]
            if not self.dubbing and saved.endswith("Neural") and len(saved.split("-"))>=3 and all(saved != item["id"] for item in defaults):
                defaults.append(dict(name=saved,id=saved,language="-".join(saved.split("-")[:2])))
            return defaults
        if engine == "capcut":
            if not self.capcut_url.text().strip():
                from capcut_voice_catalog import direct_voices
                return [dict(item, language=item["locale"]) for item in direct_voices()]
            return self.capcut_catalog
        if engine == "capcut-web":
            if self.dubbing:
                return [{"name": "Chọn giọng trong CapCut", "id": "capcut-web", "language": "vi-VN"}]
            from capcut_voice_catalog import direct_voices
            return [dict(item,language=item["locale"]) for item in direct_voices()]
        if engine == "google":
            if self.dubbing or not preference("review-voice-id").startswith("vi-VN-Standard"):
                return [{"name": name, "id": locale, "language": locale} for locale,name in (
                    ("vi", "Google · Tiếng Việt"), ("en", "Google · Tiếng Anh"), ("zh-CN", "Google · Tiếng Trung"))]
            return [{"name": "Nữ A · vi-VN", "id": "vi-VN-Standard-A", "language": "vi-VN", "gender": "female"},
                    {"name": "Nam B · vi-VN", "id": "vi-VN-Standard-B", "language": "vi-VN", "gender": "male"}]
        return [dict(item, id=item.get("id") or item["name"]) for item in self.voices]

    def populate_languages(self):
        self.voice_language.blockSignals(True)
        self.voice_language.clear()
        languages = dict.fromkeys(item["language"] for item in self.available_voices())
        for language in languages:
            name = {"vi": "Tiếng Việt", "en": "Tiếng Anh"}.get(language.split("-")[0], language)
            self.voice_language.addItem(f"{name} · {language}", language)
        self.voice_language.blockSignals(False)
        source = self.engine.currentData()
        selected_voice = (preference("voiceover-online-voice-"+source) if self.dubbing and source in ("capcut", "edge", "google")
                          else preference("review-voice-id").split("\t", 1)[0])
        preferred = next((item["language"] for item in self.available_voices()
                          if item.get("id", item["name"]) == selected_voice), "")
        if self.engine.currentData() in LOCAL_ENGINES:
            preferred = preference("voiceover-local-language" if self.dubbing else "review-local-language") or preferred
        elif self.dubbing and source in ("capcut", "edge", "google"):
            base = preference("voiceover-online-language") or "vi"
            preferred = preferred or next((lang for lang in languages if lang.split("-")[0] == base), "")
        if preferred and self.voice_language.findData(preferred)>=0:
            self.voice_language.blockSignals(True)
            self.voice_language.setCurrentIndex(self.voice_language.findData(preferred))
            self.voice_language.blockSignals(False)
        self.populate_voices()

    def populate_voices(self):
        self.voice.blockSignals(True)
        self.voice.clear()
        for item in self.available_voices():
            if item["language"] == self.voice_language.currentData():
                self.voice.addItem(item["name"], item.get("id", item["name"]))
        source = self.engine.currentData()
        selected_voice = (preference("voiceover-local-voice" if self.dubbing else "review-local-voice") if source in LOCAL_ENGINES else
                          preference("voiceover-online-voice-"+source) if self.dubbing and source in ("capcut", "edge", "google")
                          else preference("review-voice-id").split("\t", 1)[0])
        index = self.voice.findData(selected_voice)
        if index < 0 and source == "vieneu" and selected_voice and not selected_voice.startswith("__vieneu_"):
            index = self.voice.findData("__vieneu_preset__:" + selected_voice)
        if index >= 0:
            self.voice.setCurrentIndex(index)
        self.voice.blockSignals(False)
        if self.dubbing:
            from dubbing_cast import preferred_voice, role_voices

            engine = self.engine.currentData()
            language = self.voice_language.currentData() or ""
            for gender, picker in (("male", self.cast_male), ("female", self.cast_female)):
                draft = self.cast_choices.get(self.cast_key(gender))
                picker.clear()
                compatible = role_voices(self.available_voices(), engine, language, gender)
                if not compatible:
                    picker.addItem("Nguồn này chưa có giọng " + ("nam" if gender == "male" else "nữ"), "")
                for item in compatible:
                    picker.addItem(item["name"], item["id"])
                selected = preferred_voice(compatible, engine, language, self.capcut_url.text(), gender, draft)
                picker.setCurrentIndex(max(0, picker.findData(selected)))
                picker.setEnabled(bool(compatible))
        self.refresh()

    def cast_key(self, role):
        from dubbing_cast import scope

        return scope(self.engine.currentData(), self.voice_language.currentData() or "", self.capcut_url.text()), role

    def refresh(self):
        source = self.provider.currentData()
        remote = source is True
        engine = self.engine.currentData()
        self.provider_summary.setText(self.provider.currentText())
        if self.dubbing:
            self.rate.setEnabled(engine == "windows" and self.dub_speed.value() == 100)
        self.capcut_setup.setVisible(engine == "capcut")
        self.remote.setVisible(remote)
        self.remote_notice.setText({
            "online": "Lời thoại được gửi tới các nguồn trực tuyến đã chọn trong Cấu hình AI.",
            "local": "Dùng nguồn cục bộ đã cài. Với M2M100, hãy chọn ngôn ngữ nguồn."
        }.get(source, "Lời thoại sẽ được gửi đến Gemini để dịch." if self.dubbing else
              "Phụ đề hoặc bản chép lời và ngữ cảnh sẽ được gửi đến Gemini để viết lời dẫn."))
        self.remote_notice.setVisible(remote or source in ("online", "local"))
        self.get_models.setEnabled(bool(self.key.text().strip()) and "gemini" not in self.lookups)
        address = self.capcut_url.text().strip()
        valid_address = False
        if address:
            try:
                capcut_service_url(address)
                valid_address = True
            except ValueError:
                pass
        self.get_voices.setEnabled((not address or valid_address) and "capcut" not in self.lookups)
        selected = len(self.checked_ids())
        self.selection.setText(f"Tùy chỉnh chọn · {selected}/{self.items.count()} đối tượng")
        if self.mode == "manual":
            selected = bool(self.manual.toPlainText().strip())
        if engine == "edge":
            hint = "Lời dẫn sẽ được gửi đến Microsoft Edge TTS để tạo giọng đọc."
        elif engine == "capcut":
            if valid_address:
                hint = "Tải danh sách giọng từ dịch vụ. Văn bản sẽ được gửi đến URL đã chọn."
            elif address:
                hint = "URL dịch vụ CapCut TTS không hợp lệ. Nhập địa chỉ HTTP hoặc HTTPS."
            else:
                hint = "21 giọng có sẵn. Tạo âm thanh cần kết nối được cấp quyền cho ứng dụng."
        elif engine == "capcut-web":
            hint = "Tạo lời dẫn, mở CapCut để chọn giọng tiếng Việt, rồi nhập tệp đọc về timeline."
        elif engine == "google" and (self.dubbing or self.voice.currentData() in ("vi","en","zh-CN")):
            hint = "Lời thoại được gửi đến Google TTS để tạo giọng."
        elif engine == "google":
            hint = "Google Cloud TTS dùng GOOGLE_TTS_ACCESS_TOKEN và GOOGLE_TTS_PROJECT. Lời dẫn sẽ gửi đến Google."
        elif engine in LOCAL_ENGINES:
            hint = ("Tạo giọng trên máy từ tài nguyên của clone." if model_directory(engine).is_dir() else
                    "Thiếu tài nguyên giọng cục bộ. Kiểm tra Trung tâm tài nguyên.")
        elif not self.voice.count():
            hint = "Chưa tìm thấy giọng đọc trên máy."
        elif not any(item["language"].startswith("vi") for item in self.voices):
            hint = "Máy chưa có giọng Windows tiếng Việt."
        else:
            hint = "Tạo giọng đọc trên máy."
        self.voice_notice.setText(hint)
        cloud_ready = self.dubbing or engine != "google" or self.voice.currentData() in ("vi","en","zh-CN") or bool(
            os.environ.get("GOOGLE_TTS_ACCESS_TOKEN") and os.environ.get("GOOGLE_TTS_PROJECT"))
        voice_ready = self.voice.count() and (engine != "capcut" or not address or valid_address)
        self.confirm.setEnabled(bool(cloud_ready and selected and voice_ready and self.directory.text().strip() and
                                     (not remote or (self.key.text().strip() and self.model.currentText().strip()))))

    def begin_lookup(self, label, fn, value):
        with_executor = ThreadPoolExecutor(max_workers=1)
        self.lookups[label] = value, with_executor.submit(fn, value)
        with_executor.shutdown(wait=False)
        self.status.setText("Đang tải thông tin từ dịch vụ…")
        self.wait_lookup.start()
        self.refresh()

    def load_models(self):
        self.begin_lookup("gemini", gemini_models, self.key.text().strip())

    def load_voices(self):
        if not self.capcut_url.text().strip():
            self.populate_languages()
            self.status.setText("Đã nạp 21 giọng CapCut.")
            return
        self.begin_lookup("capcut", partial(capcut_voices, include_english=self.dubbing), self.capcut_url.text().strip())

    def capcut_url_changed(self):
        self.capcut_catalog = [tag_capcut_voice(item) for item in self.saved_dubbing_voices("capcut")] if self.dubbing else []
        self.populate_languages()

    def collect_lookups(self):
        for label, (value, result) in list(self.lookups.items()):
            if not result.done():
                continue
            del self.lookups[label]
            current = self.key.text().strip() if label == "gemini" else self.capcut_url.text().strip()
            if value != current:
                continue
            try:
                entries = result.result()
            except (OSError, ValueError, RuntimeError) as error:
                self.status.setText(str(error))
                continue
            if label == "gemini":
                previous = self.model.currentText()
                self.model.clear()
                self.model.addItems(entries)
                if previous in entries:
                    self.model.setCurrentText(previous)
                self.status.setText(f"Gemini trả về {len(entries)} model viết lời dẫn.")
            else:
                self.capcut_catalog = entries
                self.populate_languages()
                self.status.setText(f"Đã tải {len(entries)} giọng CapCut.")
        if not self.lookups:
            self.wait_lookup.stop()
        self.refresh()

    def choose_directory(self):
        name = QFileDialog.getExistingDirectory(self, "Chọn thư mục lưu Review phim", self.directory.text())
        if name:
            self.directory.setText(name)

    def import_context(self):
        filename, _ = QFileDialog.getOpenFileName(self, "Mở ngữ cảnh cốt truyện", "", "Word hoặc TXT (*.docx *.txt)")
        if filename:
            try:
                self.context.setPlainText(read_context(Path(filename)))
            except (OSError, ValueError, BadZipFile, KeyError, ElementTree.ParseError):
                self.status.setText("Không đọc được ngữ cảnh. Hãy chọn Word DOCX hoặc TXT mã hóa UTF-8.")

    def job(self):
        selected = self.checked_ids()
        clips = [clip for clip in self.sources.get(self.mode, ()) if clip.id in selected]
        source = self.provider.currentData()
        remote = source is True
        options = ReviewOptions(self.mode, self.language.currentData(), self.character.text().strip(),
                                self.context.toPlainText().strip(), self.voice.currentData(),
                                self.voice_language.currentData(), self.engine.currentData(), self.quotes.isChecked(),
                                Path(self.directory.text().strip()).expanduser(), self.model.currentText().strip() if remote else "",
                                self.key.text().strip() if remote else "", self.capcut_url.text().strip(),
                                preference("review-pace") or "normal", preference("review-style") or "natural",
                                preference("review-genre"))
        if self.dubbing:
            options = replace(options, voice_speed=self.dub_speed.value(), dubbing_gap_ms=self.dub_gap.value(),
                              dubbing_translation=source if source in ("online", "local") else "",
                              dubbing_male=self.cast_male.currentData() if self.cast.isChecked() else "",
                              dubbing_female=self.cast_female.currentData() if self.cast.isChecked() else "",
                              dubbing_target=preference("voiceover-target-language"))
        else:
            mode, preferred = review_defaults()
            if source is False:
                mode, preferred = "local", "extract"
            options = replace(options, **review_timing(), writer_mode=mode if not remote else "", configured_pacing=True,
                              writer_provider=preferred, reference_audio=preference("review-reference")
                              if preference("review-reference-enabled")=="1" else "")
        return clips, options
class CapCutWebDialog(QDialog):
    def __init__(self, parent, words):
        super().__init__(parent)
        self.path = None
        self.setWindowTitle("CapCut Web · Giọng đọc tiếng Việt")
        self.resize(640, 350)
        layout = QVBoxLayout(self)
        instructions = QLabel("Sao chép lời dẫn vào CapCut, chọn giọng tiếng Việt và tải audio về. "
                              "Sau đó chọn tệp đã tải để thêm vào timeline.")
        instructions.setWordWrap(True)
        layout.addWidget(instructions)
        self.text = QPlainTextEdit(words)
        self.text.setReadOnly(True)
        layout.addWidget(self.text)
        row = QHBoxLayout()
        for label, action in (("Sao chép lời dẫn", self.copy_words), ("Mở CapCut Web", self.open_capcut),
                              ("Chọn tệp audio…", self.select_audio)):
            button = QPushButton(label)
            button.clicked.connect(action)
            row.addWidget(button)
        layout.addLayout(row)
        self.status = QLabel()
        self.status.setTextFormat(Qt.TextFormat.PlainText)
        layout.addWidget(self.status)
        buttons = QDialogButtonBox(QDialogButtonBox.StandardButton.Ok | QDialogButtonBox.StandardButton.Cancel)
        self.confirm = buttons.button(QDialogButtonBox.StandardButton.Ok)
        self.confirm.setText("Thêm vào timeline")
        self.confirm.setEnabled(False)
        buttons.accepted.connect(self.accept)
        buttons.rejected.connect(self.reject)
        layout.addWidget(buttons)

    def copy_words(self):
        QApplication.clipboard().setText(self.text.toPlainText())
        self.status.setText("Đã sao chép lời dẫn.")

    def open_capcut(self):
        if not QDesktopServices.openUrl(QUrl("https://www.capcut.com/magic-tools/text-to-speech")):
            self.status.setText("Không mở được CapCut trong trình duyệt.")

    def select_audio(self):
        filename, _ = QFileDialog.getOpenFileName(self, "Chọn audio đã tải từ CapCut", "", "Audio (*.wav *.mp3 *.m4a *.aac *.flac)")
        if filename:
            self.path = Path(filename)
            self.status.setText(self.path.name)
            self.confirm.setEnabled(True)
