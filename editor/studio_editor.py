from concurrent.futures import ThreadPoolExecutor
from copy import deepcopy
from dataclasses import replace
from pathlib import Path
import subprocess
import sys
from threading import Event
from time import monotonic
import wave

from PySide6.QtCore import QItemSelectionModel, QMimeData, QPointF, QRectF, QSize, Qt, QTimer, Signal
from PySide6.QtGui import QColor, QFont, QIcon, QImage, QKeySequence, QPainter, QPen, QPixmap, QPolygonF, QShortcut, QTransform
from PySide6.QtWidgets import (
    QAbstractItemView, QApplication, QButtonGroup, QCheckBox, QColorDialog, QComboBox, QDialog, QDialogButtonBox, QDoubleSpinBox, QFileDialog, QFontComboBox, QFormLayout, QFrame,
    QHBoxLayout, QInputDialog, QLabel, QLineEdit, QListWidget, QListWidgetItem, QMenu, QMessageBox, QPlainTextEdit, QProgressDialog, QPushButton,
    QScrollArea, QSizePolicy, QSlider, QSpinBox, QSplitter, QStackedWidget, QTabWidget, QTextBrowser, QVBoxLayout, QWidget,
)

from animation_curves import EASINGS, PROPERTIES, controls, rescale
from auto_subtitles import SubtitleDialog, generate_subtitles
from editor_catalog import CLIP_FILTERS, DETAIL_EFFECTS, EFFECT_GROUPS, PROJECT_COLOR_CONTROLS, PROJECT_COLOR_PRESETS, TEXTURE_EFFECTS, TITLE_TEMPLATES
from editor_dialogs import AudioEffectDialog, BezierDialog, EffectDialog, TextDialog
from editor_icons import editor_icon
from editor_inspector import InspectorValue
from effects_engine import VIDEO_EFFECTS
from export_dialog import ExportDialog, suggested_video_path
from export_options import QUALITY, RESOLUTIONS
from export_progress import ExportProgress
from overlay_dialogs import CoverDialog, WatermarkDialog
from review_dialog import CapCutWebDialog, ReviewDialog
from subtitle_tracks import export_srt, parse_srt
from timeline_preview import TimelinePreview
from timeline_actions import TimelineActions
from timeline_project import Clip, MAX_TIME, Motion, TRANSITION_IDS, TRANSITION_NAMES, TimelineProject, new_id, probe, property_value
from timeline_recording import RecordingDialog
from timeline_render import clip_transform, crop_rectangles, export_layer_mp3, export_timeline, source_video_frame, text_style, title_layout
from timeline_review import ReviewScript, create_review, finish_review
from timeline_dubbing import DubbingResult, create_dubbing
from timeline_widget import CLIP_EFFECT_MIME, EDGE_MOTION_MIME, HEADER, MEDIA_MIME, TEXT_PRESET_MIME, TRANSITION_MIME, Timeline, clock
from timeline_voice import installed_voices
from video_overlays import SubtitleCover
from transition_ui import TransitionCard, TransitionDialog
from visual_effects_ui import VisualEffectCard, VisualEffectDialog, effect_page
from waveform_presets import PRESETS, Waveform, waveform_image
from waveform_ui import PresetButton, WaveformCard, WaveformSourceDialog


RUN_ERRORS = (OSError, ValueError, RuntimeError, subprocess.SubprocessError)


class MediaGallery(QListWidget):
    def mimeTypes(self):
        return [MEDIA_MIME]

    def mimeData(self, items):
        mime = QMimeData()
        if items:
            mime.setData(MEDIA_MIME, items[0].data(Qt.ItemDataRole.UserRole + 2).encode("utf-8"))
        return mime


class TitleCard(PresetButton):
    def __init__(self, preset, parent=None):
        super().__init__(preset["id"], TEXT_PRESET_MIME, parent)
        self.setObjectName("titleCard")
        title = preset["name"].capitalize()
        self.setAccessibleName(title)
        self.setToolTip(f'{title} · {preset["font_family"]} · {preset["font_size"]} px\nNhấp để thêm hoặc kéo vào timeline')
        self.setFixedHeight(42)
        self.setSizePolicy(QSizePolicy.Policy.Ignored, QSizePolicy.Policy.Fixed)
        row = QHBoxLayout(self)
        row.setContentsMargins(10, 2, 9, 2)
        labels = QVBoxLayout()
        labels.setSpacing(0)
        name = QLabel(title)
        name.setStyleSheet(f'color: {preset["color"]}; font: {preset["font_weight"]} 16px "{preset["font_family"]}";')
        font = QLabel(preset["font_family"])
        font.setObjectName("titleFont")
        labels.addWidget(name)
        labels.addWidget(font)
        row.addLayout(labels, 1)
        size = QLabel(str(preset["font_size"]))
        size.setObjectName("titleSize")
        row.addWidget(size)
        for label in (name, font, size):
            label.setAttribute(Qt.WidgetAttribute.WA_TransparentForMouseEvents)

class InspectorTitleText(QPlainTextEdit):
    editing_finished = Signal()

    def focusOutEvent(self, event):
        super().focusOutEvent(event)
        self.editing_finished.emit()


class InlineTitleEditor(QPlainTextEdit):
    finished = Signal(object)

    def finish(self, text):
        if not self.isHidden():
            self.hide()
            self.finished.emit(text)

    def focusOutEvent(self, event):
        super().focusOutEvent(event)
        self.finish(self.toPlainText())

    def keyPressEvent(self, event):
        if event.key() == Qt.Key.Key_Escape:
            self.finish(None)
        elif event.key() in (Qt.Key.Key_Return, Qt.Key.Key_Enter) and event.modifiers() & Qt.KeyboardModifier.ControlModifier:
            self.finish(self.toPlainText())
        else:
            super().keyPressEvent(event)


class PreviewLabel(QLabel):
    text_double_clicked = Signal(QPointF, QRectF)

    def __init__(self, editor):
        super().__init__()
        self.editor = editor
        self.object_drag = None
        self.crop_drag = None
        self.setObjectName("preview")
        self.setAlignment(Qt.AlignmentFlag.AlignCenter)
        self.setSizePolicy(QSizePolicy.Policy.Ignored, QSizePolicy.Policy.Expanding)
        self.setMinimumSize(350, 190)
        self.frame = None

    def show_frame(self, frame):
        self.frame = QPixmap.fromImage(frame)
        self.fit()

    def fit(self):
        if self.frame is not None:
            self.setPixmap(self.frame.scaled(self.size(), Qt.AspectRatioMode.KeepAspectRatio,
                                             Qt.TransformationMode.SmoothTransformation))

    def frame_rect(self):
        pixmap = self.pixmap()
        if pixmap is None or pixmap.isNull():
            return QRectF()
        shown = pixmap.deviceIndependentSize()
        return QRectF((self.width() - shown.width()) / 2, (self.height() - shown.height()) / 2,
                      shown.width(), shown.height())

    def paintEvent(self, event):
        super().paintEvent(event)
        crop = self.editor.crop_selection()
        corners = crop[0] if crop is not None else self.editor.title_corners()
        if corners:
            painter = QPainter(self)
            frame = self.frame_rect()
            painter.setClipRect(frame)
            painter.setPen(QPen(QColor("#60D9FF"), 1.5))
            painter.drawPolygon(QPolygonF(corners))
            painter.setBrush(QColor("#FFB152" if crop is not None else "#FFF1D3"))
            for point in corners:
                if crop is not None and frame.adjusted(-1, -1, 1, 1).contains(point):
                    point = QPointF(min(frame.right() - 5, max(frame.left() + 5, point.x())),
                                    min(frame.bottom() - 5, max(frame.top() + 5, point.y())))
                painter.drawRect(QRectF(point.x() - 5, point.y() - 5, 10, 10))
            painter.end()

    def mousePressEvent(self, event):
        if event.button() == Qt.MouseButton.LeftButton and self.frame_rect().contains(event.position()):
            self.crop_drag = self.editor.begin_crop_drag(event.position())
            if self.crop_drag is not None:
                event.accept()
                return
            self.object_drag = self.editor.begin_object_drag(event.position())
            event.accept()
            return
        super().mousePressEvent(event)

    def mouseMoveEvent(self, event):
        if self.crop_drag is not None:
            self.editor.move_crop_drag(self.crop_drag, event.position(), event.modifiers())
            event.accept()
            return
        if self.object_drag is not None:
            self.editor.move_object_drag(self.object_drag, event.position(), event.modifiers())
            event.accept()
            return
        super().mouseMoveEvent(event)

    def mouseReleaseEvent(self, event):
        if self.crop_drag is not None and event.button() == Qt.MouseButton.LeftButton:
            self.crop_drag = None
            event.accept()
            return
        if self.object_drag is not None and event.button() == Qt.MouseButton.LeftButton:
            self.object_drag = None
            event.accept()
            return
        super().mouseReleaseEvent(event)

    def mouseDoubleClickEvent(self, event):
        rect = self.frame_rect()
        if event.button() == Qt.MouseButton.LeftButton and rect.contains(event.position()):
            self.object_drag = None
            self.text_double_clicked.emit(event.position(), rect)
            return
        super().mouseDoubleClickEvent(event)

    def resizeEvent(self, event):
        super().resizeEvent(event)
        self.fit()


class Editor(QWidget, TimelineActions):
    review_progress = Signal(str)
    media_thumbnail = Signal(str, QImage)
    video_stage = Signal(int, int, str)

    def __init__(self, path, project):
        super().__init__()
        self.path, self.project = path, project
        self.host = None
        self.selected = ""
        self.selected_ids = set()
        self.track_id = project.tracks[-1].id if project.tracks else ""
        self.position = 0
        self.playing = False
        self.dirty = False
        self.undo_history = []
        self.redo_history = []
        self.clipboard_clip = None
        self.executor = ThreadPoolExecutor(max_workers=1)
        self.media_thumbnails = {}
        self.thumbnail_pool = ThreadPoolExecutor(max_workers=2)
        self.media_thumbnail.connect(self.apply_media_thumbnail)
        self.pending = None
        self.mp3_progress = None
        self.video_progress = None
        self.video_stage.connect(self.update_video_progress)
        self.voice_job = None
        self.subtitle_job = None
        self.review_options = None
        self.setWindowTitle(f"Rinachi Studio · {project.name}")
        self.resize(1320, 810)
        self.setMinimumSize(990, 690)
        self.create_layout()
        self.review_progress.connect(self.status.setText, Qt.ConnectionType.QueuedConnection)
        self.preview = TimelinePreview(project, self)
        self.preview.image_changed.connect(self.show_preview)
        self.preview.error.connect(self.status.setText)
        self.tick = QTimer(self, interval=33)
        self.tick.timeout.connect(self.play_tick)
        self.poll_export = QTimer(self, interval=150)
        self.poll_export.timeout.connect(self.finish_export)
        self.poll_voice = QTimer(self, interval=120)
        self.poll_voice.timeout.connect(self.finish_voiceover)
        self.poll_subtitles = QTimer(self, interval=120)
        self.poll_subtitles.timeout.connect(self.finish_subtitles)
        self.autosave_timer = QTimer(self, interval=30_000)
        self.autosave_timer.timeout.connect(self.autosave)
        self.autosave_timer.start()
        QShortcut(QKeySequence.StandardKey.Save, self, activated=self.save)
        QShortcut(QKeySequence.StandardKey.Undo, self, activated=self.undo)
        QShortcut(QKeySequence.StandardKey.Redo, self, activated=self.redo)
        QShortcut(QKeySequence("Ctrl+B"), self, activated=self.split_clip)
        QShortcut(QKeySequence("Ctrl+E"), self, activated=self.export)
        QShortcut(QKeySequence("Ctrl+I"), self, activated=self.import_media)
        QShortcut(QKeySequence("Ctrl+T"), self, activated=self.add_free_title)
        QShortcut(QKeySequence("F4"), self, activated=self.toggle_inspector)
        QShortcut(QKeySequence("F1"), self, activated=self.show_help)
        for shortcut, action in (("F2", self.prompt_layer_name), ("Ctrl+L", self.add_track), ("Ctrl+D", self.duplicate_selected_layer),
                                 ("Ctrl+[", lambda: self.trim_clip("before")), ("Ctrl+]", lambda: self.trim_clip("after")),
                                 ("Ctrl+R", self.rotate_selected_clip), ("Ctrl+Shift+D", self.extract_audio),
                                 ("Ctrl+Shift+L", lambda: self.toggle_track("locked")), ("Ctrl+M", self.toggle_clip_mute),
                                 ("Space", self.toggle_play), ("Home", lambda: self.seek(0)),
                                 ("End", lambda: self.seek(self.project.duration)),
                                 ("Left", lambda: self.seek(self.position - 10_000)),
                                 ("Right", lambda: self.seek(self.position + 10_000)),
                                 ("A", lambda: self.seek(self.position - 10_000)),
                                 ("D", lambda: self.seek(self.position + 10_000)),
                                 ("Ctrl+J", self.join_selected_items), ("Ctrl+Shift+J", self.unlink_selected_items),
                                 ("Shift+A", self.select_all_track_items),
                                 ("Ctrl+G", lambda: self.snap_button.toggle()),
                                 ("Ctrl+Shift+M", lambda: self.toggle_track("muted")),
                                 ("Ctrl+Shift+H", lambda: self.toggle_track("visible")),
                                 ("Delete", self.remove_clip), ("Shift+Delete", self.delete_clip_and_close_gap)):
            QShortcut(QKeySequence(shortcut), self.timeline, activated=action,
                      context=Qt.ShortcutContext.WidgetWithChildrenShortcut)
        if project.clips:
            self.select_clip(project.clips[0].id)
        self.refresh()
        self.preview.render_at(0)

    def button(self, row, text, action, icon=None, compact=False):
        button = QPushButton("" if compact else text)
        if icon:
            button.setIcon(editor_icon(icon))
            button.setIconSize(QSize(16, 16))
            button.setAccessibleName(text)
            button.setToolTip(text)
        if compact:
            button.setObjectName("compactButton")
            button.setFixedWidth(30)
        button.clicked.connect(action)
        row.addWidget(button)
        return button

    def show_preview(self, frame):
        self.picture.show_frame(frame)
        for _, clip in self.project.active(self.position):
            if clip.kind == "video":
                node = self.preview.nodes.get(clip.id)
                if node is not None:
                    self.timeline.add_thumbnail(clip, node.raw)
            elif clip.waveform is not None and clip.id not in self.timeline.thumbnails:
                self.timeline.add_thumbnail(clip, waveform_image(clip.waveform, card=True))
            elif clip.kind == "image":
                item = self.preview.stills.get(clip.id)
                if item:
                    self.timeline.add_thumbnail(clip, item[1])

    def create_layout(self):
        layout = QVBoxLayout(self)
        layout.setContentsMargins(16, 14, 16, 12)
        header = QHBoxLayout()
        self.back_button = self.button(header, "Quay về", self.close, "back")
        self.back_button.setObjectName("editorBack")
        self.back_button.setIconSize(QSize(14, 14))
        self.back_button.setMinimumHeight(30)
        self.back_button.setToolTip("Quay về danh sách dự án")
        title = QLabel(self.project.name)
        self.project_heading = title
        title.setToolTip(self.project.name)
        title.setSizePolicy(QSizePolicy.Policy.Preferred, QSizePolicy.Policy.Preferred)
        title.setTextFormat(Qt.TextFormat.PlainText)
        title.setObjectName("title")
        header.addWidget(title)
        self.save_state = QLabel("●  Đã lưu")
        self.save_state.setObjectName("saveState")
        self.save_state.setToolTip("Tự động lưu thay đổi mỗi 30 giây.")
        header.addWidget(self.save_state)
        header.addStretch()
        self.profile = QComboBox()
        self.profile.setObjectName("projectProfile")
        self.profile.setAccessibleName("Khung hình dự án")
        self.profile.setSizeAdjustPolicy(QComboBox.SizeAdjustPolicy.AdjustToMinimumContentsLengthWithIcon)
        self.profile.setMinimumContentsLength(20)
        self.profile_sizes = {}
        for ratio, axes in (("16:9", (16, 9)), ("9:16", (9, 16)), ("1:1", (1, 1)), ("4:5", (4, 5))):
            for short, name in RESOLUTIONS.items():
                factor = min(short / min(axes), 3840 / max(axes))
                size = tuple(round(axis * factor / 2) * 2 for axis in axes)
                self.profile_sizes.setdefault(size, self.profile.count())
                self.profile.addItem(f"{ratio} · {name}", size)
        self.custom_profile = self.profile.count()
        self.profile.addItem("Tùy chỉnh…", None)
        self.profile.activated.connect(self.select_profile)
        header.addWidget(self.profile)
        self.undo_button = self.button(header, "Hoàn tác", self.undo, "undo", True)
        self.redo_button = self.button(header, "Làm lại", self.redo, "redo", True)
        self.button(header, "Lưu", self.save, "save")
        self.button(header, "Help", self.show_help, "help")
        self.export_button = self.button(header, "Xuất video", self.export, "export")
        self.export_button.setObjectName("primary")
        layout.addLayout(header)

        self.library, library_toolbar = self.create_library()
        layout.addLayout(library_toolbar)
        split = self.workspace_split = QSplitter(Qt.Orientation.Vertical)
        split.setChildrenCollapsible(False)
        layout.addWidget(split, 1)
        upper = self.editor_columns = QSplitter(Qt.Orientation.Horizontal)
        self.user_pane_widths = False
        upper.setChildrenCollapsible(False)
        upper.setHandleWidth(5)
        upper.addWidget(self.library)
        stage = QWidget()
        stage_layout = QVBoxLayout(stage)
        stage_layout.setContentsMargins(0, 0, 0, 0)
        stage_title = QLabel("Trình phát")
        stage_title.setObjectName("playerHeading")
        stage_title.setSizePolicy(QSizePolicy.Policy.Fixed, QSizePolicy.Policy.Preferred)
        stage_header = QHBoxLayout()
        stage_header.addWidget(stage_title)
        stage_header.addStretch()
        tools = (
            ("Vừa khung", self.fit_selected_media, "settings"),
            ("Cắt khung", lambda: self.library_buttons["Cắt khung"].click(), "crop"),
            ("Logo", self.add_logo, "image"),
            ("Biến đổi", self.configure_export, "transform"),
        )
        self.stage_buttons = [self.button(stage_header, label, action, icon) for label, action, icon in tools]
        for button in self.stage_buttons:
            button.setObjectName("stageTool")
        stage_header.setSpacing(4)
        self.compact_tools = QPushButton("Công cụ")
        self.compact_tools.setAccessibleName("Công cụ trình phát")
        self.compact_tools.setIcon(editor_icon("transform"))
        menu = QMenu(self.compact_tools)
        for label, action, icon in tools:
            menu.addAction(editor_icon(icon), label, action)
        self.compact_tools.setMenu(menu)
        stage_header.addWidget(self.compact_tools)
        self.compact_tools.hide()
        self.button(stage_header, "Watermark", self.edit_watermark, "shield").setObjectName("stageTool")
        self.button(stage_header, "Che Sub", self.edit_subtitle_cover, "mask-sub").setObjectName("stageTool")
        stage_layout.addLayout(stage_header)
        self.picture = PreviewLabel(self)
        self.picture.text_double_clicked.connect(self.begin_inline_title)
        stage_layout.addWidget(self.picture, 1)
        self.preview_scrub = QSlider(Qt.Orientation.Horizontal)
        self.preview_scrub.setAccessibleName("Vị trí phát")
        self.preview_scrub.valueChanged.connect(self.seek)
        transport = QHBoxLayout()
        transport.setSpacing(4)
        self.time = QLabel()
        transport.addWidget(self.time)
        transport.addStretch()
        self.first_frame_button = self.button(transport, "Về đầu", lambda: self.seek(0), "start", True)
        self.button(transport, "−10s", lambda: self.seek(self.position - 10_000), "start")
        self.play_button = self.button(transport, "Phát", self.toggle_play, "play", True)
        self.play_button.setObjectName("editorPlay")
        self.set_play_icon(False)
        self.button(transport, "+10s", lambda: self.seek(self.position + 10_000), "end")
        self.last_frame_button = self.button(transport, "Đến cuối", lambda: self.seek(self.project.duration), "end", True)
        transport.addStretch()
        self.inspector_toggle = self.button(transport, "Ẩn Chi tiết", self.toggle_inspector, "panel-hide", True)
        self.inspector_toggle.setToolTip("Hiện hoặc ẩn bảng chi tiết (F4)")
        stage_layout.addLayout(transport)
        stage_layout.addWidget(self.preview_scrub)
        upper.addWidget(stage)
        self.inspector = QFrame()
        self.inspector.setObjectName("inspector")
        self.inspector.setMinimumWidth(222)
        upper.addWidget(self.inspector)
        self.create_inspector()
        upper.setSizes([300, 830, 300])
        upper.setStretchFactor(0, 0)
        upper.setStretchFactor(1, 1)
        upper.setStretchFactor(2, 0)
        upper.splitterMoved.connect(self.remember_pane_widths)
        split.addWidget(upper)
        lower = self.timeline_area = QWidget()
        lower_layout = QVBoxLayout(lower)
        lower_layout.setContentsMargins(0, 5, 0, 0)
        playback = QHBoxLayout()
        playback.setSpacing(4)
        section = QLabel("TIMELINE")
        section.setObjectName("timelineHeading")
        playback.addWidget(section)
        self.button(playback, "Thêm layer", self.add_track, "overlay", True)
        self.button(playback, "Tách clip", self.split_clip, "split", True)
        self.button(playback, "Sao chép đối tượng", self.copy_clip, "duplicate", True)
        cut = self.button(playback, "Cắt clip", self.cut_to_clipboard)
        cut.setText("Cắt")
        cut.setAccessibleName("Cắt clip")
        cut.setToolTip("Cắt clip (Ctrl+X)")
        self.paste_button = self.button(playback, "Dán clip", self.paste_clip, "paste", True)
        self.paste_button.setMaximumWidth(44)
        self.paste_button.setIcon(QIcon())
        self.paste_button.setText("Dán")
        self.button(playback, "Thu âm", self.record_audio, "mic", True)
        self.button(playback, "Tách âm", self.extract_audio, "audio")
        self.button(playback, "Xóa mục", self.remove_clip, "trash", True)
        self.button(playback, "Keyframe", self.open_keyframes, "key")
        playback.addStretch()
        self.button(playback, "Lồng tiếng", self.voiceover, "voice").setObjectName("editorVoice")
        self.button(playback, "Review phim", self.review_movie, "review").setObjectName("editorReview")
        self.snap_button = self.button(playback, "Bắt dính", lambda: None, "snap")
        self.snap_button.setObjectName("editorSnap")
        self.snap_button.setCheckable(True)
        self.snap_button.setChecked(True)
        self.snap_button.toggled.connect(self.toggle_snap)
        playback.addWidget(QLabel("Zoom"))
        self.zoom = QSlider(Qt.Orientation.Horizontal)
        self.zoom.setRange(6, 300)
        self.zoom.setValue(100)
        self.zoom.setFixedWidth(94)
        self.zoom.setAccessibleName("Thu phóng timeline")
        self.zoom.valueChanged.connect(self.zoom_changed)
        playback.addWidget(self.zoom)
        self.button(playback, "Toàn bộ", self.fit_timeline, "fit")
        lower_layout.addLayout(playback)
        self.scroll = QScrollArea()
        self.scroll.setWidgetResizable(True)
        self.timeline = Timeline(self.project)
        self.timeline.snap = self.snap_button.isChecked()
        self.timeline.seek.connect(self.seek)
        self.timeline.track_chosen.connect(self.select_track)
        self.timeline.clip_chosen.connect(self.select_clip)
        self.timeline.clip_pressed.connect(self.select_timeline_clip)
        self.timeline.moved.connect(self.move_clip)
        self.timeline.trimmed.connect(self.trim_from_timeline)
        self.timeline.track_action.connect(self.track_action)
        self.timeline.add_track.connect(self.add_track)
        self.timeline.text_preset_dropped.connect(self.drop_title)
        self.timeline.waveform_preset_dropped.connect(self.add_waveform)
        self.timeline.transition_dropped.connect(self.open_linked_transition)
        self.timeline.transition_chosen.connect(self.edit_linked_transition)
        self.timeline.transition_removed.connect(self.remove_linked_transition)
        self.timeline.edge_motion_dropped.connect(self.drop_edge_motion)
        self.timeline.visual_effect_dropped.connect(self.drop_visual_effect)
        self.timeline.audio_effect_dropped.connect(self.drop_audio_effect)
        self.timeline.clip_context_requested.connect(self.timeline_clip_menu)
        self.timeline.layer_context_requested.connect(self.timeline_layer_menu)
        self.timeline.layer_rename_requested.connect(self.rename_timeline_layer)
        self.timeline.media_dropped.connect(self.drop_media)
        for shortcut, action in (("Ctrl+C", self.copy_clip), ("Ctrl+X", self.cut_to_clipboard), ("Ctrl+V", self.paste_clip)):
            QShortcut(QKeySequence(shortcut), self.timeline, activated=action,
                      context=Qt.ShortcutContext.WidgetWithChildrenShortcut)
        self.scroll.setWidget(self.timeline)
        lower_layout.addWidget(self.scroll, 1)
        split.addWidget(lower)
        split.setSizes([530, 340])
        split.setStretchFactor(0, 1)
        split.setStretchFactor(1, 0)
        self.status = QLabel()
        self.status.setTextFormat(Qt.TextFormat.PlainText)
        self.status.setWordWrap(True)
        layout.addWidget(self.status)

    def set_embedded_layout(self):
        self.setProperty("embedded", True)
        self.layout().setSpacing(4)
        self.layout().setContentsMargins(8, 5, 8, 5)
        self.setMinimumSize(745, 500)
        self.picture.setMinimumSize(210, 120)
        self.timeline_area.setMinimumHeight(218)
        self.workspace_split.setSizes([650, 220])
        self.selected = ""
        self.selected_ids.clear()
        self.track_id = self.project.tracks[-1].id if self.project.tracks else ""
        self.refresh()
        self.apply_workspace_width()
        self.inspector_toggle.setToolTip("Hiện hoặc ẩn bảng chi tiết")
        self.update_stage_tools()

    def resizeEvent(self, event):
        super().resizeEvent(event)
        if hasattr(self, "compact_tools"):
            self.apply_workspace_width()
            self.update_stage_tools()

    def apply_workspace_width(self):
        if self.host is None:
            return
        width = self.width()
        if not self.user_pane_widths and not self.inspector.isHidden():
            library = max(203, min(300, round(width * .246)))
            inspector = max(222, min(300, round(width * .235)))
            self.editor_columns.setSizes([library, max(210, width - library - inspector - 20), inspector])
        metrics = self.project_heading.fontMetrics()
        name_width = min(metrics.horizontalAdvance(self.project.name) + 8, max(160, min(300, width // 4)))
        self.project_heading.setMinimumWidth(name_width)
        self.project_heading.setMaximumWidth(name_width)
        self.project_heading.setText(metrics.elidedText(self.project.name, Qt.TextElideMode.ElideRight, name_width))

    def remember_pane_widths(self, _position, _index):
        self.user_pane_widths = True
        self.update_stage_tools()

    def fit_embedded_workspace(self):
        usable = self.workspace_split.height()
        if usable > 365:
            preview_height = round(self.picture.width() * self.project.height / self.project.width)
            upper = min(usable - 218, max(round(usable * .55), preview_height + 61))
            self.workspace_split.setSizes([upper, usable - upper])
        self.fit_timeline()

    def update_stage_tools(self):
        available = self.width() - self.library.width() - (0 if self.inspector.isHidden() else self.inspector.width())
        margins = self.layout().contentsMargins()
        available -= margins.left() + margins.right() + (7 if self.inspector.isHidden() else 14)
        compact = available < 420
        icon_only = available < 560
        for button, title in zip(self.stage_buttons, ("Vừa khung", "Cắt khung", "Logo", "Biến đổi")):
            text = "" if icon_only else title
            if button.text() != text:
                button.setText(text)
            button.setVisible(not compact)
        self.compact_tools.setVisible(compact)

    def create_library(self):
        library = QFrame()
        library.setObjectName("library")
        library.setMinimumWidth(203)
        layout = QVBoxLayout(library)
        layout.setContentsMargins(7, 7, 7, 7)
        tools = QHBoxLayout()
        tools.setSpacing(4)
        stack = QStackedWidget()
        layout.addWidget(stack, 1)
        group = QButtonGroup(library)
        self.library_buttons = {}

        def add_page(title, page):
            index = stack.addWidget(page)
            button = QPushButton(title)
            icons = {"Media": "media", "Văn bản": "text", "Phụ đề": "subtitle", "Cắt khung": "crop",
                     "Âm thanh": "audio", "Chuyển cảnh": "transition", "Hiệu ứng": "effect", "Bộ lọc màu": "filter"}
            button.setIcon(editor_icon(icons[title]))
            button.setIconSize(QSize(16, 16))
            button.setCheckable(True)
            button.setObjectName("libraryTab")
            group.addButton(button, index)
            tools.addWidget(button)
            self.library_buttons[title] = button
            if index == 0:
                button.setChecked(True)

        group.idClicked.connect(stack.setCurrentIndex)
        group.idClicked.connect(lambda _: self.update_effect_inspector_layout())
        self.library_media = MediaGallery()
        self.library_media.setDragEnabled(True)
        self.library_media.setSelectionMode(QAbstractItemView.SelectionMode.ExtendedSelection)
        self.library_media.itemDoubleClicked.connect(self.goto_library_clip)
        self.library_media.itemChanged.connect(self.remember_media_check)
        self.media_custom = False
        self.media_checked = set()
        media = QWidget()
        media_layout = QVBoxLayout(media)
        media_layout.setContentsMargins(1, 1, 1, 1)
        self.button(media_layout, "Nhập phương tiện", self.import_media, "import").setObjectName("mediaImport")
        self.library_media.setObjectName("mediaGallery")
        self.library_media.setIconSize(QSize(90, 50))
        self.library_media.setSpacing(2)
        media_layout.addWidget(self.library_media, 1)
        filters = QHBoxLayout()
        filters.setSpacing(4)
        filters.setContentsMargins(4, 3, 4, 3)
        self.media_search = QLineEdit(placeholderText="Tìm…")
        self.media_search.setMinimumWidth(60)
        self.media_search.setFixedHeight(30)
        self.media_search.addAction(editor_icon("search"), QLineEdit.ActionPosition.LeadingPosition)
        self.media_search.setAccessibleName("Tìm phương tiện")
        self.media_search.textChanged.connect(self.filter_media)
        filters.addWidget(self.media_search, 1)
        self.media_kind = QComboBox()
        self.media_kind.setFixedSize(88, 30)
        self.media_kind.setAccessibleName("Lọc phương tiện")
        for label, key in (("Tất cả", ""), ("Video", "video"), ("Ảnh", "image"), ("Âm thanh", "audio")):
            self.media_kind.addItem(label, key)
        self.media_kind.currentIndexChanged.connect(self.filter_media)
        filters.addWidget(self.media_kind)
        self.library_add = self.button(filters, "Đưa Media vào layer", lambda: None, "plus", True)
        self.library_add.setObjectName("mediaAddButton")
        self.library_add.setFixedHeight(30)
        self.media_add_menu = QMenu(self.library_add)
        self.media_add_actions = {}
        for key, label in (("selected", "Đưa mục đã chọn vào layer"), ("all", "Đưa tất cả vào layer"),
                           ("video", "Đưa video vào layer"), ("audio", "Đưa âm thanh vào layer"),
                           ("custom", "Đưa tùy chỉnh…")):
            self.media_add_actions[key] = self.media_add_menu.addAction(
                label, lambda _checked=False, mode=key: self.dispatch_media_add(mode))
        self.library_add.setMenu(self.media_add_menu)
        self.media_add_menu.aboutToShow.connect(self.update_gallery_add)
        self.library_media.itemSelectionChanged.connect(self.update_gallery_add)
        self.button(filters, "Xóa mục Media đã chọn", self.delete_gallery_clip, "trash", True).setFixedHeight(30)
        media_layout.addLayout(filters)
        self.media_custom_bar = QWidget()
        custom_row = QHBoxLayout(self.media_custom_bar)
        custom_row.setContentsMargins(0, 0, 0, 0)
        self.media_toggle_all = self.button(custom_row, "Tất cả", self.toggle_all_media)
        kind_menu = QMenu(self.media_custom_bar)
        for key, label in (("video", "Video"), ("audio", "Âm thanh"), ("image", "Hình ảnh")):
            kind_menu.addAction(label, lambda _checked=False, kind=key: self.toggle_media_group(kind))
        kind_selector = QPushButton("Nhóm")
        kind_selector.setMenu(kind_menu)
        custom_row.addWidget(kind_selector)
        self.media_commit = self.button(custom_row, "Đưa vào layer", lambda: self.dispatch_media_add("checked"))
        media_layout.addWidget(self.media_custom_bar)
        self.media_custom_bar.hide()
        add_page("Media", media)
        text_page = QScrollArea()
        text_page.setFrameShape(QFrame.Shape.NoFrame)
        text_page.setWidgetResizable(True)
        text_page.setHorizontalScrollBarPolicy(Qt.ScrollBarPolicy.ScrollBarAlwaysOff)
        text = QWidget()
        text_page.setWidget(text)
        text_layout = QVBoxLayout(text)
        text_layout.setContentsMargins(2, 2, 6, 4)
        text_layout.setSpacing(6)
        heading = QLabel("Văn bản")
        heading.setObjectName("section")
        text_layout.addWidget(heading)
        hint = QLabel("Thêm tiêu đề, nhãn và lời dẫn lên timeline.")
        hint.setObjectName("layerCount")
        hint.setWordWrap(True)
        text_layout.addWidget(hint)
        self.button(text_layout, "+ Văn bản tự do", self.add_free_title, "text")
        self.title_cards = {}
        for key, template in TITLE_TEMPLATES.items():
            card = TitleCard(template)
            card.clicked.connect(lambda _checked=False, preset=key: self.insert_title(preset))
            self.title_cards[key] = card
            text_layout.addWidget(card)
        text_layout.addStretch()
        add_page("Văn bản", text_page)
        transition_tabs = QTabWidget()
        self.transition_cards = {}
        self.edge_motion_cards = {}
        ordered = sorted(EFFECT_GROUPS["transition"].values(), key=lambda effect: effect.id.startswith("wipe_"))
        transition_tabs.addTab(self.transition_library(ordered, self.transition_cards, TRANSITION_MIME,
                                                       self.open_linked_transition,
                                                       "Kéo mẫu vào điểm nối hai clip. Mặc định 1,5 giây."), "Giữa hai cảnh")
        transition_tabs.addTab(self.transition_library(EFFECT_GROUPS["object"].values(), self.edge_motion_cards,
                                                       EDGE_MOTION_MIME,
                                                       lambda key: self.edit_catalog_effect("object", key, edge=True),
                                                       "Kéo mẫu vào đầu hoặc cuối clip."), "Vào / ra")
        subtitles = QWidget()
        column = QVBoxLayout(subtitles)
        column.addWidget(QLabel("Phụ đề", objectName="section"))
        hint = QLabel("Tạo từ lời thoại, nhập hoặc xuất tệp SRT.")
        hint.setWordWrap(True)
        column.addWidget(hint)
        self.button(column, "Tạo phụ đề tự động", self.start_subtitles, "subtitle").setObjectName("mediaImport")
        self.button(column, "Nhập tệp SRT", self.import_subtitles)
        self.button(column, "Xuất lớp chữ ra SRT", self.save_subtitles)
        self.button(column, "Xuất lớp lồng tiếng ra MP3", self.save_voice_layer)
        column.addStretch()
        add_page("Phụ đề", subtitles)
        crop = QScrollArea()
        crop.setWidgetResizable(True)
        crop.setFrameShape(QFrame.Shape.NoFrame)
        self.crop_page = QWidget()
        crop.setWidget(self.crop_page)
        column = QVBoxLayout(self.crop_page)
        column.setContentsMargins(3, 3, 7, 3)
        column.addWidget(QLabel("Cắt khung hình", objectName="section"))
        crop_hint = QLabel("Chọn video hoặc ảnh rồi kéo góc màu cam. Giữ Ctrl để cắt đều hai phía.")
        crop_hint.setWordWrap(True)
        column.addWidget(crop_hint)
        self.crop_inputs = []
        self.crop_sliders = []
        for label in ("Cắt trái", "Cắt phải", "Cắt trên", "Cắt dưới"):
            column.addWidget(QLabel(f"{label} (%)"))
            row = QHBoxLayout()
            slider = QSlider(Qt.Orientation.Horizontal)
            slider.setAccessibleName(label + " · thanh trượt")
            slider.setRange(0, 950)
            slider.setTracking(False)
            field = QDoubleSpinBox()
            field.setDecimals(1)
            field.setAccessibleName(label)
            field.setRange(0, 99)
            field.setFixedWidth(74)
            field.setButtonSymbols(QDoubleSpinBox.ButtonSymbols.NoButtons)
            field.setSingleStep(.1)
            field.setKeyboardTracking(False)
            field.valueChanged.connect(self.set_crop_edges)
            slider.valueChanged.connect(lambda value, target=field: target.setValue(value / 10))
            self.crop_inputs.append(field)
            self.crop_sliders.append(slider)
            row.addWidget(slider, 1)
            row.addWidget(field)
            column.addLayout(row)
        for label, aspect in (("Cắt giữa 1:1", "1:1"), ("Cắt dọc 9:16", "9:16"), ("Cắt ngang 16:9", "16:9"),
                              ("Khôi phục toàn khung", "")):
            self.button(column, label, lambda _checked=False, ratio=aspect: self.set_crop(ratio))
        column.addStretch()
        add_page("Cắt khung", crop)
        stack.currentChanged.connect(lambda _: self.picture.update())
        audio_page, self.audio_tabs, waveform_layout, audio_effects = effect_page(
            "Hiệu ứng âm thanh", "Tạo sóng nhạc động hoặc tinh chỉnh hiệu ứng âm thanh riêng.",
            ("Sóng nhạc", "MẪU SÓNG HIỂN THỊ", "Nhấp hoặc kéo mẫu vào timeline để chọn nguồn âm thanh."),
            ("Hiệu ứng", "THƯ VIỆN ÂM THANH", "Nhấp để chỉnh hoặc kéo hiệu ứng vào clip có tiếng trên timeline."),
        )
        self.waveform_cards = {}
        for key, preset in PRESETS.items():
            card = WaveformCard(preset)
            card.clicked.connect(lambda _checked=False, name=key: self.add_waveform(name))
            waveform_layout.addWidget(card)
            self.waveform_cards[key] = card
        waveform_layout.addStretch()
        self.audio_effect_cards = {}
        for key, effect in EFFECT_GROUPS["audio"].items():
            card = TransitionCard(effect, CLIP_EFFECT_MIME)
            card.clicked.connect(lambda _checked=False, name=key: self.edit_catalog_effect("audio", name))
            audio_effects.addWidget(card)
            self.audio_effect_cards[key] = card
        self.button(audio_effects, "Gỡ hiệu ứng âm thanh cuối", self.remove_last_audio_effect, "undo")
        audio_effects.addStretch()
        add_page("Âm thanh", audio_page)
        add_page("Chuyển cảnh", transition_tabs)
        effects, self.visual_effect_tabs, light, texture = effect_page(
            "Hiệu ứng", "Hiệu ứng hình ảnh áp dụng suốt video hoặc ảnh.",
            ("Ánh sáng & nét", "ÁNH SÁNG & CHI TIẾT", "Kéo vào video hoặc ảnh để làm nổi bật khung hình."),
            ("Chất liệu", "CHẤT LIỆU HÌNH ẢNH", "Thêm sắc thái và kết cấu cho khung hình."),
        )
        self.visual_effect_cards = {}
        self.populate_visual_cards(light, DETAIL_EFFECTS, self.visual_effect_cards, "VISUAL FX")
        self.populate_visual_cards(texture, TEXTURE_EFFECTS, self.visual_effect_cards, "VISUAL FX")
        add_page("Hiệu ứng", effects)
        filters, self.color_filter_tabs, per_clip, project_color = effect_page(
            "Bộ lọc màu", "Chọn bộ lọc cho clip hoặc phối màu toàn dự án.",
            ("Bộ lọc clip", "BỘ LỌC CHO CLIP", "Nhấp để chỉnh hoặc kéo bộ lọc vào video, ảnh trên timeline."),
            ("Toàn dự án", "PHỐI MÀU TOÀN DỰ ÁN", "Áp dụng một màu chung cho toàn bộ dự án."),
        )
        self.color_filter_cards = {}
        self.populate_visual_cards(per_clip, CLIP_FILTERS, self.color_filter_cards, "VISUAL FX")
        self.create_project_color_controls(project_color)
        add_page("Bộ lọc màu", filters)
        tools.addStretch()
        return library, tools

    def set_crop(self, aspect):
        clip = self.editable_clip()
        if not clip or clip.kind not in ("image", "video"):
            self.status.setText("Chọn video hoặc ảnh trên timeline để cắt khung.")
            return
        self.snapshot()
        clip.crop = aspect
        clip.crop_edges = (0, 0, 0, 0)
        self.changed()

    def set_crop_edges(self):
        clip = self.editable_clip()
        if not clip or clip.kind not in ("image", "video"):
            return
        edges = tuple(field.value() for field in self.crop_inputs)
        if sum(edges[:2]) >= 100 or sum(edges[2:]) >= 100:
            self.refresh()
            self.status.setText("Giữ lại ít nhất 1% chiều rộng và chiều cao.")
            return
        if not clip.crop and tuple(clip.crop_edges) == edges:
            return
        self.snapshot()
        clip.crop = ""
        clip.crop_edges = edges
        self.changed()

    def fit_selected_media(self):
        self.picture.fit()
        clip = self.clip()
        track = self.track()
        if clip is None or clip.kind not in ("image", "video") or track is None or track.locked:
            return
        self.pause()
        local = self.position - clip.start
        if any(clip.keys.get(key) for key in ("x", "y", "scale")) and not 0 <= local <= clip.duration:
            self.status.setText("Đặt đầu phát trong clip để vừa khung tại keyframe.")
            return
        if clip.waveform:
            width, height = PRESETS[clip.waveform.preset]["size"]
        else:
            try:
                _, _, _, width, height, _ = probe(Path(clip.path))
            except RUN_ERRORS as error:
                self.status.setText(f"Không đọc được kích thước media nguồn: {error}")
                return
        w, h = self.project.width, self.project.height
        _, visible = crop_rectangles(clip, width, height, w, h)
        vw, vh = visible.width(), visible.height()
        if abs(property_value(clip, "rotation", local) % 180 - 90) < .01:
            vw, vh = vh, vw
        values = {"x": .5, "y": .5, "scale": min(5, max(w / vw, h / vh))}
        if any(abs(property_value(clip, key, local) - value) > 1e-7 for key, value in values.items()):
            self.snapshot()
            for key, value in values.items():
                self.set_clip_property(clip, key, local, value)
            self.changed()

    def import_subtitles(self):
        self.pause()
        filename, _ = QFileDialog.getOpenFileName(self, "Nhập phụ đề vào timeline", "", "Phụ đề SRT (*.srt)")
        if not filename:
            return
        try:
            cues = parse_srt(Path(filename))
            if self.position + max(end for _, end, _ in cues) > MAX_TIME:
                raise ValueError("Phụ đề vượt quá giới hạn timeline.")
        except (OSError, ValueError) as error:
            self.status.setText(str(error))
            return
        self.add_subtitle_cues(cues, "Phụ đề SRT", self.position)

    def add_subtitle_cues(self, cues, label, offset=0, *, checkpoint=True):
        if checkpoint:
            self.snapshot()
        track = self.project.add_track()
        track.name = label
        new_tracks = [track]
        for start, end, text in cues:
            length = end - start
            start += offset
            lane = next((lane for lane in new_tracks if self.project.fits(lane.id, start, length)), None)
            if lane is None:
                lane = self.project.add_track()
                lane.name = label
                new_tracks.append(lane)
            clip = self.project.add_text(text, "Segoe UI", "#ffffff", length, lane, start)
            clip.style = "plain"
        self.track_id = track.id
        self.changed()

    def start_subtitles(self):
        if self.subtitle_job is not None or self.voice_job is not None or self.pending is not None:
            self.status.setText("Đợi tác vụ hiện tại hoàn tất rồi tạo phụ đề.")
            return
        self.pause()
        dialog = SubtitleDialog(self)
        if dialog.exec() != QDialog.DialogCode.Accepted:
            return
        audio = dialog.kind.currentData() == "audio"
        clips = deepcopy(dialog.clips(dialog.layer.currentData()))
        self.subtitle_into_timeline = dialog.timeline.isChecked()
        self.subtitle_job = self.executor.submit(generate_subtitles, clips, audio,
                                                 dialog.source_language.currentData(),
                                                 dialog.target.currentData(), dialog.destination,
                                                 dialog.mode.currentData(), self.project.width)
        self.poll_subtitles.start()
        self.status.setText("Đang tạo phụ đề…")
        self.refresh()

    def finish_subtitles(self):
        if not self.subtitle_job.done():
            return
        job, self.subtitle_job = self.subtitle_job, None
        self.poll_subtitles.stop()
        try:
            cues = job.result()
            if self.subtitle_into_timeline:
                self.add_subtitle_cues(cues, "Phụ đề tự động")
            self.status.setText(f"Đã tạo {len(cues)} đoạn phụ đề.")
        except RUN_ERRORS as error:
            self.status.setText(str(error))
        self.refresh()

    def save_subtitles(self):
        filename, _ = QFileDialog.getSaveFileName(self, "Xuất lớp chữ ra SRT", str(self.path.with_suffix(".srt")),
                                                 "Phụ đề SRT (*.srt)",
                                                 options=QFileDialog.Option.DontConfirmOverwrite)
        if filename:
            try:
                export_srt(Path(filename).with_suffix(".srt"), self.project.clips)
                self.status.setText("Đã xuất lớp chữ ra SRT.")
            except (OSError, ValueError) as error:
                self.status.setText(str(error))

    def save_voice_layer(self):
        if self.pending is not None or self.voice_job is not None or self.subtitle_job is not None:
            self.status.setText("Hãy đợi tác vụ hiện tại hoàn tất trước khi xuất MP3.")
            return
        layer_ids = {clip.track for clip in self.project.clips if clip.kind == "audio" and clip.has_audio}
        tracks = [track for track in reversed(self.project.tracks)
                  if track.id in layer_ids and track.visible and not track.muted and track.gain > 0]
        if not tracks:
            self.status.setText("Dự án chưa có layer âm thanh đang bật.")
            return
        self.pause()
        title = "Xuất lớp lồng tiếng ra MP3"
        choices = [f"{index + 1}. {track.name}" for index, track in enumerate(tracks)]
        name, accepted = QInputDialog.getItem(self, title, "Chọn lớp âm thanh để giữ vị trí trên timeline.",
                                              choices, 0, False)
        if not accepted:
            return
        path, _ = QFileDialog.getSaveFileName(self, title, str(self.path.with_name("long-tieng.mp3")),
                                              "Âm thanh MP3 (*.mp3)")
        if not path:
            return
        destination = Path(path).with_suffix(".mp3")
        if destination.exists():
            self.status.setText("Tệp MP3 đã tồn tại. Chọn tên khác.")
            return
        cancelled = Event()
        progress = QProgressDialog("Đang xuất lớp lồng tiếng…", "Hủy", 0, 0, self)
        progress.setWindowTitle("Xuất MP3 · Rinachi Studio")
        progress.setWindowModality(Qt.WindowModality.WindowModal)
        progress.setMinimumDuration(0)
        progress.canceled.connect(cancelled.set)
        self.mp3_progress = progress
        self.export_button.setEnabled(False)
        self.pending = self.executor.submit(export_layer_mp3, deepcopy(self.project),
                                            tracks[choices.index(name)].id, destination, cancelled)
        self.poll_export.start()
        progress.show()

    def drop_audio_effect(self, key, clip_id):
        self.select_clip(clip_id)
        self.edit_catalog_effect("audio", key)

    def remove_last_audio_effect(self):
        clip = self.editable_clip()
        if clip is not None and clip.audio_effects:
            self.snapshot()
            clip.audio_effects.popitem()
            self.changed()

    def populate_visual_cards(self, rows, keys, cards, kind):
        for key in keys:
            card = VisualEffectCard(key, kind)
            card.clicked.connect(lambda _checked=False, effect=key: self.open_visual_effect(effect))
            cards[key] = card
            rows.addWidget(card)
        rows.addStretch()

    def create_project_color_controls(self, rows):
        self.project_color_presets = {}
        for name, values in PROJECT_COLOR_PRESETS.items():
            button = self.button(rows, name, lambda _checked=False, color=values: self.set_project_colors(*color), "editor-color")
            button.setCheckable(True)
            self.project_color_presets[name] = button
        self.project_color_fields = {}
        for key, (label, low, high, step, _) in PROJECT_COLOR_CONTROLS.items():
            field = InspectorValue(label, low, high, step)
            field.committed.connect(lambda value, name=key: self.set_project_color(name, value))
            field.slider.sliderMoved.connect(lambda position, name=key, control=field:
                                             self.preview_project_color(name, min(control.high, control.low + position * control.step)))
            field.slider.sliderReleased.connect(self.finish_project_color_preview)
            self.project_color_fields[key] = field
            rows.addWidget(field)
        self.button(rows, "Đặt lại màu toàn dự án", lambda: self.set_project_colors(0., 1., 1.), "settings")
        rows.addStretch()

    def refresh_project_colors(self):
        for key, field in self.project_color_fields.items():
            field.set_value(getattr(self.project, key))
        for name, button in self.project_color_presets.items():
            button.setChecked(self.project.color_settings == PROJECT_COLOR_PRESETS[name])

    def set_project_colors(self, brightness, contrast, saturation):
        if self.project.color_settings != (brightness, contrast, saturation):
            self.snapshot()
            self.project.brightness, self.project.contrast, self.project.saturation = brightness, contrast, saturation
            self.preview.project = self.project
            self.changed()
        else:
            self.refresh_project_colors()

    def set_project_color(self, key, value):
        values = dict(zip(PROJECT_COLOR_CONTROLS, self.project.color_settings))
        values[key] = value
        self.set_project_colors(**values)

    def preview_project_color(self, key, value):
        self.preview.project = replace(self.project, **{key: value})
        self.preview.render_at(self.position, playing=self.playing)

    def finish_project_color_preview(self):
        self.preview.project = self.project
        self.preview.render_at(self.position, playing=self.playing)

    def transition_library(self, effects, cards, mime, choose, hint):
        scroll = QScrollArea()
        scroll.setFrameShape(QFrame.Shape.NoFrame)
        scroll.setWidgetResizable(True)
        scroll.setHorizontalScrollBarPolicy(Qt.ScrollBarPolicy.ScrollBarAlwaysOff)
        page = QWidget()
        scroll.setWidget(page)
        rows = QVBoxLayout(page)
        rows.setContentsMargins(4, 5, 7, 5)
        label = QLabel(hint)
        label.setWordWrap(True)
        rows.addWidget(label)
        for effect in effects:
            card = TransitionCard(effect, mime)
            card.clicked.connect(lambda _checked=False, key=effect.id: choose(key))
            rows.addWidget(card)
            cards[effect.id] = card
        rows.addStretch()
        return scroll

    def goto_library_clip(self, entry):
        if not self.media_custom:
            self.add_media(Path(entry.data(Qt.ItemDataRole.UserRole + 2)))

    def refresh_library(self):
        selected = self.library_media.currentItem()
        active = self.clip()
        selected_path = selected.data(Qt.ItemDataRole.UserRole + 2) if selected else active.path if active else ""
        selected_paths = {item.data(Qt.ItemDataRole.UserRole + 2) for item in self.library_media.selectedItems()}
        self.library_media.blockSignals(True)
        self.library_media.clear()
        kinds = {"audio": "AUDIO", "image": "ẢNH", "video": "VIDEO"}
        media = dict(self.project.media)
        for clip in self.project.clips:
            if clip.kind != "text" and clip.waveform is None:
                media.setdefault(clip.path, [clip.kind, clip.duration])
        for path, (kind, duration) in media.items():
            name = Path(path).name
            item = QListWidgetItem(f"{kinds[kind]} · {name}\n{clock(duration).split('.')[0]}")
            item.setData(Qt.ItemDataRole.UserRole + 1, kind)
            item.setData(Qt.ItemDataRole.UserRole + 2, path)
            item.setSizeHint(QSize(0, 62 if kind in ("video", "image") else 43))
            item.setToolTip(name)
            self.library_media.addItem(item)
            if path == selected_path:
                self.library_media.setCurrentItem(item, QItemSelectionModel.SelectionFlag.NoUpdate)
            if path in selected_paths or not selected_paths and path == selected_path:
                item.setSelected(True)
            if kind in ("video", "image"):
                cached = self.media_thumbnails.get(path)
                if cached is not None and not cached.isNull():
                    item.setIcon(QIcon(QPixmap.fromImage(cached)))
                if path not in self.media_thumbnails:
                    self.media_thumbnails[path] = None
                    self.thumbnail_pool.submit(self.load_media_thumbnail, path)
        self.media_checked.intersection_update(media)
        self.library_media.blockSignals(False)
        self.sync_media_checks()
        self.filter_media()

    def filter_media(self, *_):
        term = self.media_search.text().strip().casefold()
        kind = self.media_kind.currentData()
        for index in range(self.library_media.count()):
            item = self.library_media.item(index)
            item.setHidden(term not in item.text().casefold() or bool(kind and item.data(Qt.ItemDataRole.UserRole + 1) != kind))
        self.update_gallery_add()

    def update_gallery_add(self, *_):
        items = list(self.gallery_items())
        track = self.track()
        allowed = bool(items) and track is not None and not track.locked
        self.library_add.setEnabled(bool(items))
        for key, action in self.media_add_actions.items():
            action.setEnabled(key == "custom" or allowed and bool(self.media_paths_for(key)))
        self.media_add_actions["custom"].setText("Đóng chọn tùy chỉnh" if self.media_custom else "Đưa tùy chỉnh…")
        count = len(self.media_checked)
        self.media_commit.setText(f"Đưa {count} tệp" if count else "Đưa vào layer")
        self.media_commit.setEnabled(allowed and bool(count))

    def gallery_items(self):
        return (self.library_media.item(index) for index in range(self.library_media.count()))

    def media_paths_for(self, mode):
        return [item.data(Qt.ItemDataRole.UserRole + 2) for item in self.gallery_items()
                if mode == "all" or (mode == "selected" and item.isSelected() and not item.isHidden())
                or (mode == "checked" and item.data(Qt.ItemDataRole.UserRole + 2) in self.media_checked)
                or (mode in ("video", "audio", "image") and item.data(Qt.ItemDataRole.UserRole + 1) == mode)]

    def sync_media_checks(self):
        self.library_media.blockSignals(True)
        for item in self.gallery_items():
            flags = item.flags()
            if self.media_custom:
                item.setFlags(flags | Qt.ItemFlag.ItemIsUserCheckable)
                checked = item.data(Qt.ItemDataRole.UserRole + 2) in self.media_checked
                item.setCheckState(Qt.CheckState.Checked if checked else Qt.CheckState.Unchecked)
            else:
                item.setData(Qt.ItemDataRole.CheckStateRole, None)
                item.setFlags(flags & ~Qt.ItemFlag.ItemIsUserCheckable)
        self.library_media.blockSignals(False)

    def remember_media_check(self, item):
        if self.media_custom:
            path = item.data(Qt.ItemDataRole.UserRole + 2)
            if item.checkState() == Qt.CheckState.Checked:
                self.media_checked.add(path)
            else:
                self.media_checked.discard(path)
            self.update_gallery_add()

    def toggle_all_media(self):
        self.toggle_media_group("all")

    def toggle_media_group(self, group):
        paths = set(self.media_paths_for(group))
        if paths <= self.media_checked:
            self.media_checked.difference_update(paths)
        else:
            self.media_checked.update(paths)
        self.sync_media_checks()
        self.update_gallery_add()

    def dispatch_media_add(self, mode):
        if mode == "custom":
            self.media_custom = not self.media_custom
            self.media_custom_bar.setVisible(self.media_custom)
            self.sync_media_checks()
            self.update_gallery_add()
            return
        track = self.track()
        if track is None or track.locked:
            self.status.setText("Hãy chọn một layer không bị khóa để thêm Media.")
            return
        paths = self.media_paths_for(mode)
        if not paths:
            return
        prepared = []
        position = self.position
        occupied = sorted((clip for clip in self.project.clips if clip.track == track.id), key=lambda clip: clip.start)
        try:
            for path in paths:
                kind, length, audio, *_ = probe(Path(path))
                for existing in occupied:
                    if position < existing.end and position + length > existing.start:
                        position = existing.end
                if position + length > MAX_TIME:
                    raise ValueError("Các mục Media vượt quá giới hạn timeline.")
                clip = Clip(new_id(), track.id, path, kind, length, position, has_audio=audio,
                            cover=self.project.subtitle_cover if kind == "video" else None)
                prepared.append(clip)
                position = clip.end
        except RUN_ERRORS as error:
            self.status.setText(str(error))
            return
        self.pause()
        self.snapshot()
        self.project.clips.extend(prepared)
        self.select_clip(prepared[-1].id)
        self.changed(seek=True)

    def load_media_thumbnail(self, path):
        try:
            result = subprocess.run(["ffmpeg", "-nostdin", "-v", "error", "-i", path, "-frames:v", "1", "-vf",
                                     "scale=96:54:force_original_aspect_ratio=decrease", "-c:v", "png", "-f", "image2pipe", "-"],
                                    capture_output=True, timeout=8, check=True, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
            image = QImage.fromData(result.stdout)
        except (OSError, subprocess.SubprocessError):
            image = QImage()
        try:
            self.media_thumbnail.emit(path, image)
        except RuntimeError:
            pass

    def apply_media_thumbnail(self, path, image):
        self.media_thumbnails[path] = image
        if image.isNull():
            return
        icon = QIcon(QPixmap.fromImage(image))
        for index in range(self.library_media.count()):
            item = self.library_media.item(index)
            if item.data(Qt.ItemDataRole.UserRole + 2) == path:
                item.setIcon(icon)

    def delete_gallery_clip(self):
        item = self.library_media.currentItem()
        if item is None:
            return
        path = item.data(Qt.ItemDataRole.UserRole + 2)
        if any(clip.path == path for clip in self.project.clips):
            self.status.setText("Gỡ các clip dùng tệp này khỏi timeline trước khi xóa mục Media.")
            return
        if path in self.project.media and QMessageBox.question(
                self, "Xóa mục Media", "Xóa mục đã chọn khỏi thư viện dự án?") == QMessageBox.StandardButton.Yes:
            self.snapshot()
            del self.project.media[path]
            self.changed()

    def create_inspector(self):
        root = QVBoxLayout(self.inspector)
        root.setContentsMargins(9, 9, 9, 9)
        self.inspector_title = QLabel("CHI TIẾT")
        self.inspector_title.setObjectName("section")
        root.addWidget(self.inspector_title)
        self.clip_name = QLabel()
        self.clip_name.setTextFormat(Qt.TextFormat.PlainText)
        root.addWidget(self.clip_name)
        self.clip_range = QLabel()
        root.addWidget(self.clip_range)
        self.layer_panel = QScrollArea()
        self.layer_panel.setWidgetResizable(True)
        self.layer_panel.setFrameShape(QFrame.Shape.NoFrame)
        layer = QWidget()
        self.layer_panel.setWidget(layer)
        wrapper = QVBoxLayout(layer)
        wrapper.setContentsMargins(0, 0, 0, 0)
        card = QFrame(objectName="layerCard")
        layer_layout = QVBoxLayout(card)
        layer_layout.setContentsMargins(8, 8, 8, 8)
        layer_layout.setSpacing(5)
        wrapper.addWidget(card)
        self.layer_title = QLabel(objectName="layerTitle")
        self.layer_title.setTextFormat(Qt.TextFormat.PlainText)
        layer_top = QHBoxLayout()
        layer_badge = QLabel()
        layer_badge.setPixmap(editor_icon("duplicate").pixmap(QSize(20, 20)))
        layer_top.addWidget(layer_badge)
        layer_top.addWidget(self.layer_title, 1)
        layer_layout.addLayout(layer_top)
        meta = QHBoxLayout()
        self.layer_status = QLabel(objectName="layerStatus")
        self.layer_count = QLabel(objectName="layerCount")
        meta.addWidget(self.layer_status)
        meta.addStretch()
        meta.addWidget(self.layer_count)
        layer_layout.addLayout(meta)
        layer_layout.addWidget(QLabel("TÊN LAYER"))
        self.layer_name = QLineEdit()
        self.layer_name.setAccessibleName("Tên layer")
        self.layer_name.editingFinished.connect(self.rename_layer)
        layer_layout.addWidget(self.layer_name)
        actions = QHBoxLayout()
        self.layer_lock = self.button(actions, "Khóa", lambda: self.toggle_track("locked"), "lock")
        self.layer_show = self.button(actions, "Ẩn", lambda: self.toggle_track("visible"), "eye")
        self.layer_sound = self.button(actions, "Âm", lambda: self.toggle_track("muted"), "volume")
        for i in range(actions.count()):
            actions.setStretch(i, 1)
        layer_layout.addLayout(actions)
        layer_layout.addWidget(QLabel("TĂNG ÂM TOÀN LAYER"))
        self.layer_volume = QLineEdit()
        self.layer_volume.setObjectName("layerVolume")
        self.layer_volume.setAccessibleName("Tăng âm toàn layer")
        self.layer_volume.editingFinished.connect(self.set_layer_gain)
        layer_layout.addWidget(self.layer_volume)
        layer_layout.addWidget(QLabel("THỨ TỰ TRÊN TIMELINE"))
        order = QHBoxLayout()
        self.layer_up = self.button(order, "Đưa lên", lambda: self.reorder_track(1), "up")
        self.layer_down = self.button(order, "Đưa xuống", lambda: self.reorder_track(-1), "down")
        order.setStretch(0, 1)
        order.setStretch(1, 1)
        layer_layout.addLayout(order)
        self.layer_remove = self.button(layer_layout, "Xóa layer", self.remove_layer, "trash")
        self.layer_remove.setObjectName("removeLayer")
        hint = QLabel("Kéo video, ảnh, âm thanh hoặc văn bản vào layer này.")
        hint.setObjectName("layerCount")
        hint.setWordWrap(True)
        wrapper.addWidget(hint)
        wrapper.addStretch()
        root.addWidget(self.layer_panel, 1)
        self.inspector_tabs = QTabWidget()
        self.inspector_tabs.setObjectName("clipInspectorTabs")
        root.addWidget(self.inspector_tabs, 1)
        form = self.inspector_form("Cấu hình")
        self.audio_file_label = QLabel("Tệp")
        self.audio_file_name = QLabel()
        self.audio_file_name.setTextFormat(Qt.TextFormat.PlainText)
        self.audio_file_name.setWordWrap(True)
        self.audio_file_name.setSizePolicy(QSizePolicy.Policy.Ignored, QSizePolicy.Policy.Preferred)
        form.addRow(self.audio_file_label)
        form.addRow(self.audio_file_name)
        self.text_controls = QWidget()
        title_form = QFormLayout(self.text_controls)
        title_form.setContentsMargins(0, 0, 0, 0)
        self.text_content = InspectorTitleText()
        self.text_content.setAccessibleName("Nội dung văn bản")
        self.text_content.setFixedHeight(92)
        self.text_content.textChanged.connect(self.update_text_content)
        self.text_content.editing_finished.connect(self.finish_text_content)
        title_form.addRow("Nội dung", self.text_content)
        self.text_content_clip = ""
        self.text_content_undo = False
        alignment = QHBoxLayout()
        self.text_align_buttons = {}
        alignment_group = QButtonGroup(self.text_controls)
        for label, value in (("Căn trái", "left"), ("Căn giữa", "center"), ("Căn phải", "right")):
            button = self.button(alignment, label, lambda _checked=False, mode=value: self.set_text_alignment(mode),
                                 "align_" + value, True)
            button.setCheckable(True)
            alignment_group.addButton(button)
            self.text_align_buttons[value] = button
        alignment.addStretch(1)
        title_form.addRow("Căn chữ", alignment)
        self.title_font_field = QFontComboBox()
        self.title_font_field.setAccessibleName("Phông chữ")
        self.title_font_field.setSizeAdjustPolicy(QComboBox.SizeAdjustPolicy.AdjustToMinimumContentsLengthWithIcon)
        self.title_font_field.setMinimumContentsLength(10)
        self.title_font_field.currentFontChanged.connect(self.update_title_font)
        title_form.addRow("Phông chữ", self.title_font_field)
        self.title_color = QPushButton()
        self.title_color.setAccessibleName("Màu chữ")
        self.title_color.clicked.connect(self.select_title_color)
        title_form.addRow("Màu chữ", self.title_color)
        form.addRow(self.text_controls)
        self.create_waveform_inspector(form)
        self.speed_field = InspectorValue("Tốc độ (×)", .25, 4., .05)
        self.speed_field.committed.connect(self.set_clip_speed)
        form.addRow(self.speed_field)
        self.inspector_values = {}
        for property_name in ("volume", "opacity", "scale", "rotation", "x", "y", "font_size", "font_weight"):
            label, low, high, step = PROPERTIES[property_name]
            field = InspectorValue(label, low, high, step)
            field.committed.connect(lambda value, key=property_name: self.commit_inspector(key, value))
            self.inspector_values[property_name] = field
            form.addRow(field)
        self.audio_heading = QLabel("THIẾT LẬP ÂM THANH CƠ BẢN")
        self.audio_heading.setObjectName("audioInspectorHeading")
        self.audio_heading.setWordWrap(True)
        form.addRow(self.audio_heading)
        self.audio_hint = QLabel("Các thông số cơ bản của clip. Hiệu ứng riêng được thêm từ thư viện.")
        self.audio_hint.setObjectName("layerCount")
        self.audio_hint.setWordWrap(True)
        form.addRow(self.audio_hint)
        self.tuning_inputs = {}
        for key, label, low, high in (("pitch", "Cao độ · bán cung", -8, 8),
                                      ("bass_db", "Độ ấm · bass", -12, 12), ("treble_db", "Độ sáng · treble", -12, 12),
                                      ("fade_in", "Fade vào · giây", 0, 30), ("fade_out", "Fade ra · giây", 0, 30)):
            field = InspectorValue(label, low, high, .1)
            field.committed.connect(lambda value, name=key: self.commit_tuning(name, value))
            self.tuning_inputs[key] = field
            form.addRow(field)
        trim = QHBoxLayout()
        first = self.button(trim, "Cắt đầu", lambda: self.trim_clip("before"))
        last = self.button(trim, "Cắt cuối", lambda: self.trim_clip("after"))
        first.setToolTip("Bỏ phần clip trước đầu phát")
        last.setToolTip("Bỏ phần clip sau đầu phát")
        for button in (first, last):
            button.setSizePolicy(QSizePolicy.Policy.Ignored, QSizePolicy.Policy.Fixed)
        form.addRow(trim)
        row = QHBoxLayout()
        self.edit_text_button = self.button(row, "Chỉnh nội dung chữ", lambda: self.edit_text(existing=True))
        form.addRow(row)
        self.property = QComboBox()
        self.property.setSizeAdjustPolicy(QComboBox.SizeAdjustPolicy.AdjustToMinimumContentsLengthWithIcon)
        self.property.currentIndexChanged.connect(self.refresh_property)
        self.value = QDoubleSpinBox()
        self.value.setDecimals(3)
        self.easing = QComboBox()
        self.easing.setSizeAdjustPolicy(QComboBox.SizeAdjustPolicy.AdjustToMinimumContentsLengthWithIcon)
        for key, label in EASINGS.items():
            self.easing.addItem(label, key)
        form.addRow(QLabel("Thuộc tính"))
        form.addRow(self.property)
        form.addRow(QLabel("Giá trị"))
        form.addRow(self.value)
        easing_row = QHBoxLayout()
        easing_row.addWidget(self.easing, 1)
        self.button(easing_row, "Bézier…", self.edit_bezier).setToolTip("Chỉnh đường cong Bézier")
        form.addRow(QLabel("Nội suy"))
        form.addRow(easing_row)
        row = QHBoxLayout()
        for label, action in (("Đặt mặc định", self.apply_base), ("Đặt keyframe", self.apply_key)):
            self.button(row, label, action).setSizePolicy(QSizePolicy.Policy.Ignored, QSizePolicy.Policy.Fixed)
        form.addRow(row)
        self.keyframes = QListWidget()
        self.keyframes.setMinimumHeight(58)
        self.keyframes.itemClicked.connect(self.goto_key)
        form.addRow(self.keyframes)
        end = QHBoxLayout()
        self.button(end, "Bỏ keyframe", self.delete_key)
        form.addRow(end)
        form = self.inspector_form("Hiệu ứng")
        effect_form = form
        self.effect_legacy_controls = QWidget()
        form = QFormLayout(self.effect_legacy_controls)
        form.setContentsMargins(0, 4, 0, 0)
        self.effect = QComboBox()
        self.effect.setSizeAdjustPolicy(QComboBox.SizeAdjustPolicy.AdjustToMinimumContentsLengthWithIcon)
        self.effect.addItem("Không áp dụng", "")
        for effect in VIDEO_EFFECTS:
            self.effect.addItem(effect.name, effect.id)
        form.addRow(QLabel("Bộ lọc"))
        form.addRow(self.effect)
        self.effect.activated.connect(self.set_effect)
        self.transition = QComboBox()
        self.transition.setSizeAdjustPolicy(QComboBox.SizeAdjustPolicy.AdjustToMinimumContentsLengthWithIcon)
        self.transition.addItem("Không áp dụng", "")
        for key in TRANSITION_IDS:
            self.transition.addItem(TRANSITION_NAMES[key], key)
        self.transition_duration = QDoubleSpinBox()
        self.transition_duration.setRange(.001, 86400)
        self.transition_duration.setDecimals(3)
        self.transition_duration.setSuffix(" s")
        self.transition_duration.setValue(1.5)
        form.addRow(QLabel("Chuyển cảnh vào"))
        form.addRow(self.transition)
        form.addRow(QLabel("Thời lượng"))
        form.addRow(self.transition_duration)
        row = QHBoxLayout()
        self.transition_apply = self.button(row, "Áp dụng", self.apply_transition)
        self.transition_remove = self.button(row, "Bỏ chuyển cảnh", self.remove_transition)
        for button in (self.transition_apply, self.transition_remove):
            button.setSizePolicy(QSizePolicy.Policy.Ignored, QSizePolicy.Policy.Fixed)
        form.addRow(row)
        form = effect_form
        form.addRow(QLabel("ĐÃ ÁP DỤNG", objectName="audioInspectorHeading"))
        self.applied_effects = QListWidget()
        self.applied_effects.setMaximumHeight(102)
        self.applied_effects.itemDoubleClicked.connect(self.edit_applied_visual_effect)
        form.addRow(self.applied_effects)
        effect_actions = QHBoxLayout()
        self.button_for_effect_tuning = self.button(effect_actions, "Tinh chỉnh", self.edit_selected_visual_effect, "editor-color")
        self.button_for_effect_remove = QPushButton("Gỡ hiệu ứng")
        self.button_for_effect_remove.clicked.connect(self.remove_selected_effect)
        effect_actions.addWidget(self.button_for_effect_remove)
        form.addRow(effect_actions)
        self.applied_effects.currentItemChanged.connect(self.toggle_visual_tuning)
        form.addRow(self.effect_legacy_controls)
        inspector_space = QWidget()
        inspector_space.setSizePolicy(QSizePolicy.Policy.Preferred, QSizePolicy.Policy.Expanding)
        form.addRow(inspector_space)
        form = self.inspector_form("Nâng cao")
        form.addRow(QLabel("VỊ TRÍ & HIỂN THỊ", objectName="audioInspectorHeading"))
        self.title_transform_fields = {}
        for key, label, low, high, step in (
            ("opacity", "Độ mờ", 0, 1, .05), ("scale", "Kích thước", .05, 5, .05),
            ("rotation", "Xoay", 0, 360, 1), ("x", "Ngang", -2, 3, .01), ("y", "Dọc", -2, 3, .01),
        ):
            field = InspectorValue(label, low, high, step)
            field.committed.connect(lambda value, name=key: self.commit_inspector(name, value))
            self.title_transform_fields[key] = field
            form.addRow(field)
        form.addRow(QLabel("VIỀN & PHÁT SÁNG", objectName="audioInspectorHeading"))
        self.title_outline = QCheckBox("Bật viền chữ")
        self.title_outline.clicked.connect(lambda enabled: self.update_title_effect("outline_enabled", enabled))
        form.addRow(self.title_outline)
        self.title_effect_colors = {}
        self.title_style_fields = {}
        for key, label, values in (
            ("outline", "Màu viền", ("outline_width",)),
            ("glow_color", "Màu phát sáng", ("glow_intensity", "glow_blur")),
        ):
            color = QPushButton()
            color.setAccessibleName(label)
            color.clicked.connect(lambda _checked=False, name=key, caption=label: self.pick_title_effect_color(name, caption))
            self.title_effect_colors[key] = color
            form.addRow(QLabel(label))
            form.addRow(color)
            for name in values:
                field = InspectorValue(*PROPERTIES[name])
                field.committed.connect(lambda value, name=name: self.commit_inspector(name, value))
                self.title_style_fields[name] = field
                form.addRow(field)
        self.title_line_spacing = InspectorValue("Khoảng cách dòng", .5, 3, .05)
        self.title_line_spacing.committed.connect(lambda value: self.update_title_effect("line_spacing", value))
        title_form.addRow(self.title_line_spacing)
        self.title_stroke = InspectorValue(*PROPERTIES["text_stroke"])
        self.title_stroke.committed.connect(lambda value: self.commit_inspector("text_stroke", value))
        title_form.addRow(self.title_stroke)

    def inspector_form(self, label):
        scroll = QScrollArea()
        scroll.setWidgetResizable(True)
        scroll.setFrameShape(QFrame.Shape.NoFrame)
        page = QWidget()
        scroll.setWidget(page)
        self.inspector_tabs.addTab(scroll, label)
        form = QFormLayout(page)
        form.setContentsMargins(7, 5, 7, 5)
        form.setHorizontalSpacing(5)
        form.setFieldGrowthPolicy(QFormLayout.FieldGrowthPolicy.AllNonFixedFieldsGrow)
        return form

    def refresh_effects(self, clip):
        self.applied_effects.clear()
        self.update_effect_inspector_layout()
        self.toggle_visual_tuning(None)
        if not clip:
            return
        rows = [("video", key, key) for key in clip.filters]
        rows.extend(("audio", key, key) for key in clip.audio_effects)
        rows.extend(("object", index, motion.effect) for index, motion in enumerate(clip.motions))
        for category, token, key in rows:
            item = QListWidgetItem(EFFECT_GROUPS[category][key].name)
            item.setData(Qt.ItemDataRole.UserRole, (category, token))
            self.applied_effects.addItem(item)
        self.toggle_visual_tuning(self.applied_effects.currentItem())

    def toggle_visual_tuning(self, current, _previous=None):
        self.button_for_effect_tuning.setEnabled(current is not None and current.data(Qt.ItemDataRole.UserRole)[0] == "video")
        self.button_for_effect_remove.setEnabled(current is not None)

    def update_effect_inspector_layout(self):
        visual_library = any(self.library_buttons[name].isChecked() for name in ("Hiệu ứng", "Bộ lọc màu"))
        self.effect_legacy_controls.setVisible(not visual_library)

    def edit_selected_visual_effect(self):
        item = self.applied_effects.currentItem()
        if item is not None:
            self.edit_applied_visual_effect(item)

    def edit_applied_visual_effect(self, item):
        category, key = item.data(Qt.ItemDataRole.UserRole)
        if category == "video":
            self.open_visual_effect(key)

    def drop_visual_effect(self, key, clip_id):
        self.select_clip(clip_id)
        self.open_visual_effect(key)

    def open_visual_effect(self, key):
        clip = self.editable_clip()
        if clip is None or clip.kind not in ("video", "image") or key not in EFFECT_GROUPS["video"]:
            self.status.setText("Chọn clip video hoặc ảnh trên timeline để áp dụng.")
            return
        self.pause()
        position = min(clip.end - 1, max(clip.start, self.position))
        original = clip.filters.get(key, {})
        dialog = VisualEffectDialog(self, key, original)
        draft = deepcopy(self.project)
        temporary = next(item for item in draft.clips if item.id == clip.id)

        def preview_settings():
            temporary.visual_effects[key] = dialog.values()
            self.preview.project = draft
            self.preview.render_at(position)

        dialog.updated.connect(preview_settings)
        preview_settings()
        accepted = dialog.exec() == QDialog.DialogCode.Accepted
        values = dialog.values()
        self.preview.project = self.project
        if accepted and (key not in clip.filters or original != values):
            self.snapshot()
            clip.visual_effects[key] = values
            self.changed()
            self.seek(position)
            self.inspector_tabs.setCurrentIndex(1)
        else:
            self.preview.render_at(self.position, seek=position != self.position)
        dialog.deleteLater()

    def clip(self):
        return next((clip for clip in self.project.clips if clip.id == self.selected), None)

    def track(self):
        return next((track for track in self.project.tracks if track.id == self.track_id), None)

    def current_state(self):
        return deepcopy(self.project), self.selected, self.track_id, self.selected_ids.copy()

    def snapshot(self):
        self.undo_history.append(self.current_state())
        self.redo_history.clear()
        if len(self.undo_history) > 30:
            self.undo_history.pop(0)

    def undo(self):
        if not self.undo_history:
            return
        self.redo_history.append(self.current_state())
        self.restore_state(self.undo_history.pop())

    def redo(self):
        if not self.redo_history:
            return
        self.undo_history.append(self.current_state())
        self.restore_state(self.redo_history.pop())

    def restore_state(self, state):
        self.pause()
        self.preview.close()
        project, self.selected, self.track_id, self.selected_ids = state
        self.project = self.preview.project = self.timeline.project = project
        self.update_preview_size()
        self.changed()

    def changed(self, seek=False):
        self.project.clean_link_groups()
        length = max((clip.end for clip in self.project.clips if clip.logo is None
                      and not (clip.watermark and clip.watermark.entire_project)), default=0)
        for clip in self.project.clips:
            if ((clip.logo is not None or (clip.watermark and clip.watermark.entire_project))
                    and clip.start == 0 and length and not clip.keys and not clip.motions and not clip.link_group
                    and not any(item.id != clip.id and item.track == clip.track and item.start < length
                                for item in self.project.clips)):
                clip.duration = length
        self.dirty = True
        self.save_state.setText("●  Chưa lưu")
        self.refresh()
        self.preview.render_at(self.position, self.playing, seek)
        self.status.setText("Chưa lưu thay đổi.")

    def refresh(self):
        self.position = min(self.position, self.project.duration)
        self.timeline.position, self.timeline.selected, self.timeline.track = self.position, self.selected, self.track_id
        self.timeline.selected_ids = {clip.id for clip in self.selection_members()}
        self.timeline.resize_canvas()
        self.sync_transport()
        self.refresh_project_colors()
        size = (self.project.width, self.project.height)
        self.profile.setItemText(self.custom_profile, f"Tùy chỉnh · {size[0]} × {size[1]}")
        self.profile.setCurrentIndex(self.profile_sizes.get(size, self.custom_profile))
        self.profile.setToolTip(f"{self.project.fps} fps")
        self.undo_button.setEnabled(bool(self.undo_history))
        self.redo_button.setEnabled(bool(self.redo_history))
        track = self.track()
        self.paste_button.setEnabled(self.clipboard_clip is not None)
        self.play_button.setEnabled(bool(self.project.clips))
        self.export_button.setEnabled(bool(self.project.clips) and not (self.pending or self.voice_job or self.subtitle_job))
        clip = self.clip()
        image_selected = clip is not None and clip.kind in ("video", "image")
        for index, (field, slider) in enumerate(zip(self.crop_inputs, self.crop_sliders)):
            value = clip.crop_edges[index] if image_selected else 0
            enabled = image_selected and track is not None and not track.locked
            field.blockSignals(True)
            field.setValue(value)
            field.setEnabled(enabled)
            field.blockSignals(False)
            slider.blockSignals(True)
            slider.setValue(round(value * 10))
            slider.setEnabled(enabled)
            slider.blockSignals(False)
        labels = {"video": "VIDEO", "audio": "AUDIO", "image": "ẢNH", "text": "TEXT"}
        self.inspector_title.setText(f"CHI TIẾT / {labels[clip.kind]}" if clip else "CHI TIẾT / LAYER")
        self.refresh_library()
        self.inspector.setEnabled(clip is not None or track is not None)
        audio = clip is not None and clip.kind == "audio"
        self.clip_name.setVisible(clip is not None and not audio)
        self.clip_range.setVisible(clip is not None and not audio)
        self.audio_file_label.setVisible(audio)
        self.audio_file_name.setVisible(audio)
        self.audio_file_name.setText(clip.label if audio else "")
        self.audio_file_name.setToolTip(clip.label if audio else "")
        self.inspector_tabs.setVisible(clip is not None)
        is_text = clip is not None and clip.kind == "text"
        self.inspector_tabs.setTabVisible(1, clip is not None and
                                          (not audio and not is_text or bool(clip.audio_effects or clip.motions)))
        self.inspector_tabs.setTabVisible(2, is_text)
        self.inspector_tabs.setEnabled(track is None or not track.locked)
        self.layer_panel.setVisible(clip is None)
        if track:
            self.layer_name.setText(track.name)
            number = sum(item.track == track.id for item in self.project.clips)
            self.layer_title.setText(track.name)
            self.layer_status.setText("Đã khóa" if track.locked else "Đang mở")
            self.layer_count.setText(f"{number} đối tượng")
            self.layer_lock.setText("Mở khóa" if track.locked else "Khóa")
            self.layer_lock.setIcon(editor_icon("lock" if track.locked else "unlock"))
            self.layer_show.setText("Ẩn" if track.visible else "Hiện")
            self.layer_show.setIcon(editor_icon("eye" if track.visible else "hidden"))
            self.layer_sound.setText("Bật" if track.muted else "Âm")
            self.layer_sound.setIcon(editor_icon("mute" if track.muted else "volume"))
            self.layer_volume.setText(f"{track.gain * 100:g}%")
            self.layer_volume.setEnabled(not track.locked)
            self.layer_name.setReadOnly(track.locked)
            self.layer_remove.setEnabled(not track.locked)
            row = self.project.tracks.index(track)
            self.layer_up.setEnabled(not track.locked and row < len(self.project.tracks) - 1)
            self.layer_down.setEnabled(not track.locked and row > 0)
        name = clip.label if clip else "Chọn một clip"
        self.clip_name.setText(self.clip_name.fontMetrics().elidedText(name, Qt.TextElideMode.ElideRight,
                                                                     self.inspector.width() - 22))
        self.clip_name.setToolTip(name)
        self.clip_range.setText(f"{clock(clip.start)} – {clock(clip.end)}" if clip else "")
        visual = clip is not None and clip.kind in ("image", "video")
        self.effect.setEnabled(visual)
        self.edit_text_button.setVisible(clip is not None and clip.kind == "text")
        self.refresh_text_controls(clip)
        self.refresh_waveform_controls(clip)
        self.picture.update()

        self.effect.setCurrentIndex(self.effect.findData(clip.effect) if clip else 0)
        self.refresh_effects(clip)
        transition = self.project.transition_into(clip) if visual else None
        self.transition.setEnabled(visual)
        self.transition_apply.setEnabled(visual)
        self.transition_remove.setEnabled(transition is not None)
        self.transition.setCurrentIndex(self.transition.findData(transition.effect) if transition else 0)
        previous = self.project.previous_clip(clip) if visual else None
        limit = self.project.transition_limit(previous, clip) / 1000 if previous else 1.5
        self.transition_duration.setValue(transition.duration / 1000 if transition else min(1.5, limit))
        key = self.property.currentData()
        self.property.blockSignals(True)
        self.property.clear()
        if clip:
            for name in clip.properties:
                self.property.addItem(PROPERTIES[name][0], name)
        self.property.setCurrentIndex(max(0, self.property.findData(key)))
        self.property.blockSignals(False)
        self.refresh_property()

    def refresh_property(self):
        clip, key = self.clip(), self.property.currentData()
        self.keyframes.clear()
        can_change_speed = clip is not None and clip.kind in ("audio", "video")
        self.speed_field.setVisible(can_change_speed)
        if can_change_speed:
            self.speed_field.set_value(clip.speed)
        for name, field in self.inspector_values.items():
            available = clip is not None and name in clip.properties
            if available and clip.kind == "text" and name in self.title_transform_fields:
                available = False
            field.setVisible(available)
            if available:
                local = max(0, min(clip.duration, self.position - clip.start))
                field.set_value(property_value(clip, name, local))
        if clip and clip.kind == "text":
            local = max(0, min(clip.duration, self.position - clip.start))
            for name, field in (self.title_transform_fields | self.title_style_fields | {"text_stroke": self.title_stroke}).items():
                value = property_value(clip, name, local)
                field.set_value(value % 360 if name == "rotation" and not 0 <= value <= 360 else value)
        if clip and clip.waveform is not None:
            self.waveform_width.set_value(100 * property_value(clip, "scale", self.position - clip.start))
        self.audio_heading.setVisible(bool(clip and clip.has_audio))
        self.audio_hint.setVisible(bool(clip and clip.has_audio))
        for name, field in self.tuning_inputs.items():
            field.setVisible(bool(clip and clip.has_audio))
            if clip and clip.has_audio:
                field.set_value(clip.audio_tuning.get(name, 0.0))
        if clip is None or key is None:
            return
        _, low, high, step = PROPERTIES[key]
        self.value.setRange(low, high)
        self.value.setSingleStep(step)
        self.sync_value()
        for point in clip.keys.get(key, []):
            ms = round(point["time"] * 1000)
            item = QListWidgetItem(f"◆  {clock(clip.start + ms)}    {point['value']:.3f}    {EASINGS[point.get('easing', 'linear')]}")
            item.setData(Qt.ItemDataRole.UserRole, ms)
            self.keyframes.addItem(item)
            if clip.start + ms == self.position:
                self.keyframes.setCurrentItem(item)

    def sync_value(self):
        clip, key = self.clip(), self.property.currentData()
        if clip is None or key is None:
            return
        local = max(0, min(clip.duration, self.position - clip.start))
        point = next((point for point in clip.keys.get(key, []) if round(point["time"] * 1000) == local), {})
        self.value.setValue(property_value(clip, key, local))
        self.easing.setCurrentIndex(self.easing.findData(point.get("easing", "linear")))
        self.bezier = controls(point)

    def goto_key(self, item):
        clip = self.clip()
        if clip:
            self.seek(clip.start + item.data(Qt.ItemDataRole.UserRole))

    def apply_base(self):
        clip, key = self.editable_clip(), self.property.currentData()
        if clip and key:
            if clip.keys.get(key):
                self.status.setText("Thuộc tính đang có keyframe. Dùng Đặt keyframe để chỉnh tại đầu phát.")
                return
            self.snapshot()
            clip.base[key] = self.value.value()
            self.changed()

    def apply_key(self):
        clip, key = self.editable_clip(), self.property.currentData()
        if clip and key:
            local = self.position - clip.start
            if not 0 <= local <= clip.duration:
                self.status.setText("Đặt đầu phát trong clip để thêm keyframe.")
                return
            self.snapshot()
            clip.set_key(key, local, self.value.value(), self.easing.currentData(), self.bezier)
            self.changed()

    def edit_bezier(self):
        clip, key = self.editable_clip(), self.property.currentData()
        if not clip or not key or not 0 <= self.position - clip.start < clip.duration:
            self.status.setText("Đặt đầu phát vào đoạn cần chỉnh Bézier.")
            return
        self.pause()
        dialog = BezierDialog(self, self.bezier)
        if dialog.exec() == QDialog.DialogCode.Accepted:
            self.bezier = dialog.values()
            self.easing.setCurrentIndex(self.easing.findData("bezier"))
            self.apply_key()

    def delete_key(self):
        clip, key = self.editable_clip(), self.property.currentData()
        item = self.keyframes.currentItem()
        if clip and key and item:
            self.snapshot()
            ms = item.data(Qt.ItemDataRole.UserRole)
            clip.keys[key] = [point for point in clip.keys[key] if round(point["time"] * 1000) != ms]
            self.changed()

    def select_track(self, track_id):
        self.track_id = track_id
        self.selected = ""
        self.selected_ids.clear()
        self.refresh()

    def editable_clip(self):
        clip = self.clip()
        if clip and len(self.selection_members()) > 1:
            self.status.setText("Chọn riêng một đối tượng để chỉnh thông số.")
            return None
        if clip and self.project.find_track(clip.track).locked:
            self.status.setText("Mở khóa layer để sửa clip.")
            return None
        return clip

    def commit_inspector(self, key, value):
        clip = self.editable_clip()
        if not clip:
            return
        self.pause()
        local = self.position - clip.start
        if clip.keys.get(key) and not 0 <= local <= clip.duration:
            self.refresh_property()
            self.status.setText("Đặt đầu phát trong clip để chỉnh giá trị keyframe.")
            return
        self.snapshot()
        self.set_clip_property(clip, key, local, value)
        self.changed()

    def set_clip_property(self, clip, key, local, value):
        if clip.keys.get(key):
            previous = next((p for p in clip.keys[key] if round(p["time"] * 1000) == local), {})
            clip.set_key(key, local, value, previous.get("easing", "linear"))
        else:
            clip.base[key] = value

    def commit_tuning(self, key, value):
        clip = self.editable_clip()
        if not clip or not clip.has_audio:
            return
        self.snapshot()
        if value:
            clip.audio_tuning[key] = value
        else:
            clip.audio_tuning.pop(key, None)
        self.changed()

    def set_clip_speed(self, speed):
        clip = self.editable_clip()
        if not clip or clip.kind not in ("audio", "video"):
            return
        new_duration = max(1, round(clip.source_length / speed))
        if self.project.transition_into(clip) or self.project.transition_from(clip):
            self.refresh_property()
            self.status.setText("Bỏ chuyển cảnh liên kết trước khi thay đổi tốc độ.")
            return
        if not self.project.fits(clip.track, clip.start, new_duration, clip.id):
            self.refresh_property()
            self.status.setText("Không đủ khoảng trống cho độ dài clip ở tốc độ mới.")
            return
        self.pause()
        self.snapshot()
        ratio = new_duration / clip.duration
        clip.keys = rescale(clip.keys, clip.duration, new_duration)
        for motion in clip.motions:
            motion.start, motion.duration = round(motion.start * ratio), max(1, round(motion.duration * ratio))
        clip.speed = speed
        clip.duration = new_duration
        self.changed(seek=True)

    def track_action(self, track_id, operation):
        self.select_track(track_id)
        if operation == "remove":
            self.remove_layer()
        else:
            self.toggle_track(operation)

    def rename_layer(self):
        track = self.track()
        name = self.layer_name.text().strip()
        if track and not track.locked and name and name != track.name:
            self.snapshot()
            track.name = name
            self.changed()

    def set_layer_gain(self):
        track = self.track()
        if not track or track.locked:
            return
        try:
            percent = float(self.layer_volume.text().strip().removesuffix("%").strip().replace(",", "."))
        except ValueError:
            percent = -1
        if 0 <= percent <= 200 and percent / 100 != track.gain:
            self.snapshot()
            track.gain = percent / 100
            self.changed()
        self.layer_volume.setText(f"{track.gain * 100:g}%")

    def remove_layer(self):
        track = self.track()
        if not track or track.locked:
            return
        self.pause()
        self.snapshot()
        for clip in self.project.clips:
            if clip.track == track.id:
                self.project.discard_linked_transitions(clip)
        self.project.clips = [clip for clip in self.project.clips if clip.track != track.id]
        index = self.project.tracks.index(track)
        self.project.tracks.remove(track)
        self.track_id = self.project.tracks[min(index, len(self.project.tracks) - 1)].id if self.project.tracks else ""
        self.selected = ""
        self.selected_ids.clear()
        self.changed()

    def select_clip(self, clip_id):
        self.pause()
        clip = next((item for item in self.project.clips if item.id == clip_id), None)
        self.set_timeline_selection(self.project.linked_clips(clip) if clip else [], clip)

    def add_track(self):
        self.snapshot()
        track = self.project.add_track(index=0)
        self.select_track(track.id)
        self.changed()

    def toggle_track(self, field):
        track = self.track()
        if track:
            self.snapshot()
            setattr(track, field, not getattr(track, field))
            self.changed()

    def reorder_track(self, delta):
        track = self.track()
        if track and not track.locked:
            index = self.project.tracks.index(track)
            target = index + delta
            if 0 <= target < len(self.project.tracks):
                self.snapshot()
                self.project.tracks.insert(target, self.project.tracks.pop(index))
                self.changed()

    def zoom_changed(self, value):
        self.timeline.zoom = value
        self.timeline.resize_canvas()

    def fit_timeline(self):
        seconds = max(self.project.duration / 1000, 1)
        self.zoom.setValue(max(6, min(300, int((self.scroll.viewport().width() - HEADER - 23) / seconds))))
        self.scroll.horizontalScrollBar().setValue(0)

    def toggle_inspector(self):
        visible = self.inspector.isVisible()
        self.inspector.setVisible(not visible)
        self.inspector_toggle.setIcon(editor_icon("panel-show" if visible else "panel-hide"))
        self.update_stage_tools()
        if self.host is None:
            self.inspector_toggle.setText("Hiện Chi tiết" if visible else "Ẩn Chi tiết")

    def open_keyframes(self):
        if self.clip() is None:
            self.status.setText("Chọn clip trên timeline để đặt keyframe.")
            return
        self.inspector.show()
        if self.host is None:
            self.inspector_toggle.setText("Ẩn Chi tiết")
        self.inspector_tabs.setCurrentIndex(0)
        self.property.setFocus()

    def update_preview_size(self):
        factor = min(1., 960 / max(self.project.width, self.project.height))
        self.preview.size = max(2, round(self.project.width * factor)), max(2, round(self.project.height * factor))

    def import_media(self):
        self.pause()
        dialog = QDialog(self)
        dialog.setWindowTitle("Nhập phương tiện")
        dialog.setMinimumWidth(450)
        layout = QVBoxLayout(dialog)
        title = QLabel("Nhập phương tiện")
        title.setObjectName("title")
        layout.addWidget(title)
        layout.addWidget(QLabel("Chọn nguồn video, âm thanh hoặc ảnh."))
        sources = QHBoxLayout()
        layout.addLayout(sources)
        for label, icon, result in (("Từ ổ đĩa", "import", 1), ("Từ kho", "media", 2)):
            button = self.button(sources, label, lambda _checked=False, choice=result: dialog.done(choice), icon)
            button.setMinimumHeight(72)
        self.button(layout, "Hủy", dialog.reject)
        choice = dialog.exec()
        if choice == 0:
            return
        folder = ""
        if choice == 2:
            import os
            config = Path(os.environ.get("LOCALAPPDATA", "")) / "Rinachi Studio-clone" / "media-library.txt"
            try:
                folder = config.read_text(encoding="utf-8-sig").strip()
            except OSError:
                pass
            if not folder or not Path(folder).is_dir():
                QMessageBox.information(self, "Từ kho", "Mở Kho và chọn thư mục trước khi nhập phương tiện từ kho.")
                return
        filenames, _ = QFileDialog.getOpenFileNames(self, "Chọn tệp phương tiện", folder, "Media (*.rnv *.mp4 *.mkv *.mov *.webm *.avi *.mp3 *.aac *.wav *.flac *.m4a *.ogg *.png *.jpg *.jpeg *.bmp *.webp);;Tất cả (*.*)")
        self.register_media(filenames)

    def register_media(self, filenames):
        media = {}
        for filename in filenames:
            path = Path(filename).resolve()
            try:
                if path.suffix.lower() == ".rnv":
                    from rnv import expand
                    items = {str(p): list(probe(p)[:2]) for p in expand(path)}
                    media.update({k:v for k,v in items.items() if k not in self.project.media})
                    continue
                kind, duration, *_ = probe(path)
            except RUN_ERRORS as error:
                QMessageBox.warning(self, "Không đọc được phương tiện", str(error))
                continue
            if str(path) not in self.project.media:
                media[str(path)] = [kind, duration]
        if media:
            self.snapshot()
            self.project.media.update(media)
            self.changed()

    def drop_media(self, path, track_id, position):
        if path in self.project.media or any(clip.path == path for clip in self.project.clips):
            track = self.project.find_track(track_id)
            if track is not None and not track.locked:
                self.add_media(Path(path), track, position)

    def add_media(self, path, track=None, position=None):
        self.pause()
        try:
            self.snapshot()
            clip = self.project.import_clip(path, track if track is not None else self.track(),
                                            self.position if position is None else position, adopt_canvas=False)
        except RUN_ERRORS as error:
            self.undo_history.pop()
            self.status.setText(str(error))
            return
        self.project.media.setdefault(clip.path, [clip.kind, clip.duration])
        self.update_preview_size()
        self.select_clip(clip.id)
        self.changed(seek=True)

    def move_clip(self, clip_id, track, start):
        clip = next(clip for clip in self.project.clips if clip.id == clip_id)
        members = self.selection_members() if clip_id in self.selected_ids else self.project.linked_clips(clip)
        if len(members) > 1:
            self.move_clip_group(clip, members, track, start)
            return
        if self.project.find_track(clip.track).locked:
            self.status.setText("Mở khóa layer để di chuyển clip.")
            return
        if (clip.track, clip.start) == (track, start):
            return
        if not self.project.fits(track, start, clip.duration, clip.id):
            self.status.setText("Chọn một khoảng trống đủ dài trong lớp.")
            return
        self.snapshot()
        self.project.discard_linked_transitions(clip)
        clip.start, clip.track = start, track
        self.track_id = track
        self.changed(seek=True)

    def split_clip(self):
        self.cut_clip()

    def trim_clip(self, edge):
        self.cut_clip(edge)

    def trim_from_timeline(self, clip_id, edge, position):
        if self.selected == clip_id:
            self.cut_clip(edge, position)

    def cut_clip(self, edge=None, position=None):
        clip = self.editable_clip()
        if not clip:
            return
        self.pause()
        self.snapshot()
        try:
            tail = self.project.split(clip, self.position if position is None else position)
        except ValueError as error:
            self.undo_history.pop()
            self.status.setText(str(error))
            return
        if edge == "before":
            self.project.discard_linked_transitions(clip)
            self.project.clips.remove(clip)
        elif edge == "after":
            self.project.discard_linked_transitions(tail)
            self.project.clips.remove(tail)
        self.select_clip(clip.id if edge == "after" else tail.id)
        if position is not None:
            self.seek(position)
        self.changed(seek=True)

    def remove_clip(self):
        clips = self.selection_members()
        if clips and all(not self.project.find_track(clip.track).locked for clip in clips):
            self.pause()
            self.snapshot()
            for clip in clips:
                self.project.discard_linked_transitions(clip)
                self.project.clips.remove(clip)
            self.selected = ""
            self.selected_ids.clear()
            self.changed(seek=True)

    def copy_clip(self):
        clips = self.selection_members()
        if clips:
            ids = {clip.id for clip in clips}
            edges = [edge for edge in self.project.transitions if edge.outgoing in ids and edge.incoming in ids]
            self.clipboard_clip = deepcopy((clips, edges))
            self.paste_button.setEnabled(True)
            self.status.setText(f"Đã sao chép {len(clips)} đối tượng.")

    def cut_to_clipboard(self):
        clips = self.selection_members()
        if clips and all(not self.project.find_track(clip.track).locked for clip in clips):
            self.copy_clip()
            self.remove_clip()

    def paste_clip(self):
        if self.clipboard_clip:
            clips, edges = self.clipboard_clip
            if len(clips) == 1:
                self.insert_clip_copy(clips[0], self.position, self.track())
            else:
                self.paste_clip_group(clips, edges)

    def duplicate_clip(self):
        clip = self.editable_clip()
        if clip:
            self.insert_clip_copy(clip, clip.end, self.project.find_track(clip.track))

    def insert_clip_copy(self, source, start, track):
        if start + source.duration > MAX_TIME:
            self.status.setText("Clip vượt quá giới hạn timeline.")
            return
        self.pause()
        self.snapshot()
        if track is None or not self.project.fits(track.id, start, source.duration):
            track = self.project.add_track()
        clip = deepcopy(source)
        clip.id, clip.track, clip.start, clip.link_group = new_id(), track.id, start, ""
        self.project.clips.append(clip)
        self.select_clip(clip.id)
        self.seek(start)
        self.changed()

    def extract_audio(self):
        clip = self.editable_clip()
        if not clip or clip.kind != "video" or not clip.has_audio:
            self.status.setText("Chọn clip video có tiếng để tách âm.")
            return
        self.pause()
        self.snapshot()
        source_track = self.project.find_track(clip.track)
        track = self.project.add_track(index=self.project.tracks.index(source_track))
        track.name, track.gain, track.muted = "Âm thanh tách", source_track.gain, source_track.muted
        audio = Clip(new_id(), track.id, clip.path, "audio", clip.duration, clip.start, clip.trim, has_audio=True,
                     base={"volume": clip.base.pop("volume", 1.)},
                     keys={"volume": clip.keys.pop("volume", [])},
                     audio_effects=clip.audio_effects, audio_tuning=clip.audio_tuning, speed=clip.speed)
        clip.audio_effects = {}
        clip.audio_tuning = {}
        clip.has_audio = False
        self.project.clips.append(audio)
        self.preview.close()
        self.select_clip(audio.id)
        self.changed(seek=True)

    def toggle_snap(self, enabled):
        self.timeline.snap = enabled
        self.status.setText("Đã bật bắt dính theo mép clip và đầu phát." if enabled else "Đã tắt bắt dính.")

    def show_help(self):
        dialog = QDialog(self)
        dialog.setWindowTitle("Trợ giúp Rinachi Studio · Trình chỉnh sửa")
        dialog.resize(918, 700)
        layout = QVBoxLayout(dialog)
        title = QLabel("Cẩm nang chỉnh sửa video")
        title.setObjectName("title")
        layout.addWidget(title)
        layout.addWidget(QLabel("Phím tắt và hướng dẫn thao tác dành riêng cho trình chỉnh sửa video."))
        guide = QTextBrowser()
        guide.setHtml("""
            <h3>1. Danh sách phím chức năng</h3>
            <table width="100%" cellspacing="8">
            <tr><th>Phím</th><th>Tác dụng</th></tr>
            <tr><td>Ctrl+S</td><td>Lưu dự án</td></tr>
            <tr><td>Ctrl+Z / Ctrl+Y</td><td>Hoàn tác / làm lại</td></tr>
            <tr><td>Space</td><td>Phát / tạm dừng khi focus ở timeline</td></tr>
            <tr><td>← / A · → / D</td><td>Tua lùi / tiến 10 giây trên timeline</td></tr>
            <tr><td>Home / End</td><td>Đến đầu / cuối timeline</td></tr>
            <tr><td>Ctrl+I</td><td>Nhập tệp media vào dự án</td></tr>
            <tr><td>Ctrl+E</td><td>Mở thiết lập xuất video</td></tr>
            <tr><td>Ctrl+L / Ctrl+T</td><td>Thêm layer / tạo mục văn bản</td></tr>
            <tr><td>Ctrl+C / Ctrl+X / Ctrl+V</td><td>Sao chép / cắt / dán mục tại đầu phát</td></tr>
            <tr><td>Delete / Shift+Delete</td><td>Xóa mục / xóa khép khoảng thời gian</td></tr>
            <tr><td>Ctrl+B</td><td>Tách mục tại đầu phát</td></tr>
            <tr><td>Ctrl+D / Ctrl+M</td><td>Nhân đôi layer / bật tắt tiếng clip</td></tr>
            <tr><td>Ctrl+J / Ctrl+Shift+J</td><td>Nối các đối tượng cùng layer / tách nhóm</td></tr>
            <tr><td>Shift+A</td><td>Chọn hoặc bỏ chọn toàn bộ đối tượng trên layer</td></tr>
            </table>
            <h3>2. Media và khung hình</h3>
            <p>Nhập video, ảnh hoặc âm thanh vào thư viện. Nhấp đúp hoặc kéo mục vào layer.
            Chọn tỷ lệ và kích thước dự án bằng ô trên thanh trên cùng.</p>
            <h3>3. Timeline</h3>
            <p>Giữ Ctrl và nhấp để thêm hoặc bỏ từng đối tượng khỏi vùng chọn. Nối nhóm giúp kéo, sao chép, cắt hoặc xóa các đối tượng cùng nhau.</p>
            <p><b>F4</b> hiện hoặc ẩn Chi tiết. Khóa layer để tránh chỉnh sửa nhầm.
            Chọn clip rồi mở Keyframe để thay đổi thông số theo thời gian.</p>
            <h3>4. Lưu và xuất</h3>
            <p><b>Ctrl+S</b> lưu dự án. Dùng <b>Biến đổi</b> để đặt codec, bitrate, mẫu màu và âm thanh cho dự án.
            <b>Ctrl+E</b> mở Xuất video để chọn định dạng và nơi lưu.</p>
        """)
        layout.addWidget(guide, 1)
        buttons = QDialogButtonBox(QDialogButtonBox.StandardButton.Close)
        buttons.button(QDialogButtonBox.StandardButton.Close).setText("Đóng")
        buttons.rejected.connect(dialog.reject)
        layout.addWidget(buttons)
        dialog.exec()

    def add_logo(self):
        from project_logo import ProjectLogoDialog

        self.pause()
        existing = next((clip for clip in self.project.clips if clip.logo is not None), None)
        if existing and self.project.find_track(existing.track).locked:
            self.status.setText("Mở khóa layer Logo để chỉnh sửa.")
            return
        frame = self.picture.frame
        dialog = ProjectLogoDialog(self, frame.toImage() if frame is not None else QImage(), self.project.name, existing)
        if dialog.exec() != QDialog.DialogCode.Accepted:
            return
        name, family, logo, base = dialog.values()
        self.snapshot()
        clip = existing
        if clip is None:
            track = self.project.add_track()
            track.name = "Logo"
            clip = self.project.add_text(name, family, "#ffffff", self.project.duration or 5000, track, 0)
        clip.text, clip.font_family, clip.logo = name, family, logo
        clip.base.update(base)
        self.select_clip(clip.id)
        self.changed(seek=True)

    def set_effect(self, _index):
        clip = self.editable_clip()
        if clip and clip.kind in ("image", "video"):
            self.snapshot()
            clip.effect = self.effect.currentData()
            self.changed()

    def edit_catalog_effect(self, category, key, edge=False, edge_position=""):
        if category == "video":
            self.open_visual_effect(key)
            return
        clip = self.editable_clip()
        if not clip or (category == "audio" and not clip.has_audio) or (
                category == "video" and clip.kind not in ("image", "video")) or (
                category == "object" and clip.kind == "audio"):
            self.status.setText("Chọn clip phù hợp trên timeline để áp dụng hiệu ứng.")
            return
        self.pause()
        parameters = clip.audio_effects if category == "audio" else clip.filters if category == "video" else {}
        dialog = (AudioEffectDialog(self, key, clip) if category == "audio"
                  else EffectDialog(self, category, key, parameters.get(key),
                                    clip.duration if category == "object" else None, edge))
        if edge_position:
            dialog.edge.setCurrentIndex(dialog.edge.findData(edge_position))
        if dialog.exec() != QDialog.DialogCode.Accepted:
            return
        self.snapshot()
        values = dialog.values()
        if category == "audio":
            clip.audio_effects[key] = values
        elif category == "video":
            clip.visual_effects[key] = values
        else:
            duration = round(dialog.duration.value() * 1000)
            ending = key in {"fade_out", "zoom_out"}
            at_end = dialog.edge.currentData() == "out" if edge else ending
            start = clip.duration - duration if at_end else (
                0 if edge else max(0, min(self.position - clip.start, clip.duration - duration)))
            clip.motions.append(Motion(key, start, duration, values, ending != at_end))
        self.inspector_tabs.setCurrentIndex(1)
        self.changed()

    def remove_selected_effect(self):
        clip = self.editable_clip()
        row = self.applied_effects.currentItem()
        if clip and row:
            self.snapshot()
            category, token = row.data(Qt.ItemDataRole.UserRole)
            if category == "audio":
                del clip.audio_effects[token]
            elif category == "object":
                clip.motions.pop(token)
            else:
                if clip.effect == token:
                    clip.effect = ""
                clip.visual_effects.pop(token, None)
            self.changed()

    def add_free_title(self):
        self.pause()
        text, okay = QInputDialog.getMultiLineText(self, "Thêm văn bản", "Nội dung:")
        if okay and text.strip():
            self.insert_text_clip({"text": text.strip(), "font_family": "Segoe UI", "color": "#FFFFFF",
                                   "font_size": 33, "y": .78, "text_style": ""}, self.position, self.track())

    def drop_title(self, preset, track_id, start):
        track = self.project.find_track(track_id)
        if track and track.locked:
            self.status.setText("Layer đang khóa.")
            return
        self.insert_title(preset, start=start, track=track, dropped=True)

    def insert_title(self, entry, *, start=None, track=None, dropped=False):
        key = entry if isinstance(entry, str) else entry.data(Qt.ItemDataRole.UserRole)
        title = TITLE_TEMPLATES.get(key)
        if title is not None:
            self.insert_text_clip(title, self.position if start is None else start,
                                  track if dropped else self.track(), dropped=dropped)

    def insert_text_clip(self, title, start, track, *, dropped=False):
        self.pause()
        duration = 10_000
        if track is not None and (track.locked or not self.project.fits(track.id, start, duration)):
            track = None
        if track is not None and not dropped:
            above = {lane.id for lane in self.project.tracks[self.project.tracks.index(track) + 1:] if lane.visible}
            if any(clip.kind != "audio" and clip.track in above and clip.start < start + duration and clip.end > start
                   for clip in self.project.clips):
                track = None
        self.snapshot()
        try:
            clip = self.project.add_text(title["text"], title["font_family"], title["color"], duration, track, start)
        except ValueError as error:
            self.undo_history.pop()
            self.status.setText(str(error))
            return
        clip.style = title["text_style"]
        clip.base.update({key: title[key] for key in ("font_size", "y", "font_weight") if key in title})
        clip.text_effects = dict(title.get("text_effects", {}))
        self.select_clip(clip.id)
        if dropped:
            self.seek(start)
        self.changed()

    def refresh_text_controls(self, clip):
        is_text = clip is not None and clip.kind == "text"
        self.text_controls.setVisible(is_text)
        if not is_text:
            self.text_content_clip = ""
            self.text_content_undo = False
            return
        if self.text_content_clip != clip.id or not self.text_content.hasFocus():
            self.text_content.blockSignals(True)
            self.text_content.setPlainText(clip.text)
            self.text_content.blockSignals(False)
            self.text_content_clip = clip.id
            self.text_content_undo = False
        self.title_font_field.blockSignals(True)
        self.title_font_field.setCurrentFont(QFont(clip.font_family))
        self.title_font_field.blockSignals(False)
        self.title_color.setText(clip.color)
        self.title_color.setStyleSheet(f"border-left: 12px solid {clip.color};")
        self.text_align_buttons[clip.text_align].setChecked(True)
        style = text_style(clip)
        self.title_outline.setChecked(style.get("outline_enabled", True))
        self.title_line_spacing.set_value(style.get("line_spacing", 1))
        for key, default in (("outline", "#090A0E"), ("glow_color", "#B398FF")):
            color = style.get(key, default)
            self.title_effect_colors[key].setText(f"{color}    Đổi màu")
            self.title_effect_colors[key].setStyleSheet(f"border-left: 18px solid {color};")

    def create_waveform_inspector(self, form):
        self.waveform_controls = QWidget()
        layout = QVBoxLayout(self.waveform_controls)
        layout.setContentsMargins(0, 0, 0, 0)
        layout.addWidget(QLabel("TÙY CHỈNH SÓNG NHẠC", objectName="audioInspectorHeading"))
        self.waveform_source = QLabel()
        self.waveform_source.setWordWrap(True)
        layout.addWidget(self.waveform_source)
        actions = QHBoxLayout()
        self.button(actions, "Đổi nguồn", self.choose_waveform_source, "audio")
        self.waveform_unlink = self.button(actions, "Ngắt kết nối", lambda: self.set_waveform_source(""))
        layout.addLayout(actions)
        self.waveform_width = InspectorValue("Chiều ngang (%)", 40, 200, 1)
        self.waveform_width.committed.connect(lambda value: self.commit_inspector("scale", value / 100))
        layout.addWidget(self.waveform_width)
        self.waveform_colors = {}
        for key, label in (("wave_color", "Màu sóng"), ("accent_color", "Màu phụ"),
                           ("background_color", "Màu nền"), ("border_color", "Màu viền")):
            layout.addWidget(QLabel(label))
            button = QPushButton()
            button.setAccessibleName(label)
            button.clicked.connect(lambda _checked=False, name=key, caption=label: self.pick_waveform_color(name, caption))
            self.waveform_colors[key] = button
            layout.addWidget(button)
        self.waveform_background = QCheckBox("Hiện nền phía sau sóng")
        self.waveform_background.clicked.connect(lambda checked: self.set_waveform_style("background_enabled", checked))
        layout.addWidget(self.waveform_background)
        self.waveform_style_fields = {}
        for key, label, maximum, step in (
            ("glow", "Độ phát sáng (%)", 100, 1), ("background_opacity", "Độ đục nền (%)", 100, 1),
            ("border_width", "Độ dày viền", 4, .1), ("shadow", "Đổ bóng (%)", 100, 1),
        ):
            field = InspectorValue(label, 0, maximum, step)
            multiplier = 100 if maximum == 100 else 1
            field.committed.connect(lambda value, name=key, factor=multiplier: self.set_waveform_style(name, value / factor))
            self.waveform_style_fields[key] = field, multiplier
            layout.addWidget(field)
        form.addRow(self.waveform_controls)

    def refresh_waveform_controls(self, clip):
        wave = clip.waveform if clip else None
        self.waveform_controls.setVisible(wave is not None)
        if wave is None:
            return
        source = next((item for item in self.project.clips if item.id == wave.audio_id and item.has_audio), None)
        self.waveform_source.setText(f"Nguồn âm thanh · {source.label}" if source else
                                    ("Nguồn âm thanh không còn trong dự án" if wave.audio_id else "Sóng tĩnh"))
        self.waveform_unlink.setEnabled(bool(wave.audio_id))
        settings = wave.settings()
        for key, button in self.waveform_colors.items():
            color = settings[key]
            button.setText(f"{color}    Đổi màu")
            button.setStyleSheet(f"border-left: 18px solid {color};")
        self.waveform_background.setChecked(settings["background_enabled"])
        for key, (field, multiplier) in self.waveform_style_fields.items():
            field.set_value(settings[key] * multiplier)

    def add_waveform(self, preset_id):
        if preset_id not in PRESETS:
            return
        self.pause()
        dialog = WaveformSourceDialog(self, PRESETS[preset_id], self.selected)
        accepted, source_id = dialog.exec(), dialog.source_id
        dialog.deleteLater()
        if accepted != QDialog.DialogCode.Accepted or not source_id:
            return
        source = next((item for item in self.project.clips if item.id == source_id and item.has_audio), None)
        if source is None:
            return
        self.snapshot()
        top = self.project.tracks[-1]
        if not top.visible or not self.project.fits(top.id, source.start, source.duration):
            top = self.project.add_track()
            top.name = "Sóng nhạc"
        clip = Clip(new_id(), top.id, "", "image", source.duration, source.start,
                    base={"scale": 1.35, "y": .8}, waveform=Waveform(preset_id, source.id))
        self.project.clips.append(clip)
        self.select_clip(clip.id)
        self.timeline.add_thumbnail(clip, waveform_image(clip.waveform, card=True))
        self.changed()
        self.seek(source.start)

    def choose_waveform_source(self):
        clip = self.editable_clip()
        if clip and clip.waveform:
            self.pause()
            dialog = WaveformSourceDialog(self, PRESETS[clip.waveform.preset], clip.waveform.audio_id, reconnect=True)
            accepted, source_id = dialog.exec(), dialog.source_id
            dialog.deleteLater()
            if accepted == QDialog.DialogCode.Accepted:
                self.set_waveform_source(source_id)

    def set_waveform_source(self, source_id):
        clip = self.editable_clip()
        if clip and clip.waveform and clip.waveform.audio_id != source_id:
            self.snapshot()
            clip.waveform.audio_id = source_id
            self.changed()

    def pick_waveform_color(self, key, caption):
        clip = self.editable_clip()
        if clip and clip.waveform:
            current = QColor(clip.waveform.settings()[key])
            color = QColorDialog.getColor(current, self, caption)
            if color.isValid() and color != current:
                self.set_waveform_style(key, color.name().upper())

    def set_waveform_style(self, key, value):
        clip = self.editable_clip()
        if clip and clip.waveform and clip.waveform.settings()[key] != value:
            self.snapshot()
            clip.waveform.style[key] = value
            self.timeline.thumbnails.pop(clip.id, None)
            self.changed()

    def update_title_effect(self, key, value):
        clip = self.editable_clip()
        if clip and clip.kind == "text" and clip.text_effects.get(key) != value:
            self.snapshot()
            clip.text_effects[key] = value
            self.changed()

    def pick_title_effect_color(self, key, label):
        clip = self.editable_clip()
        if clip and clip.kind == "text":
            default = "#090A0E" if key == "outline" else "#B398FF"
            initial = QColor(text_style(clip).get(key, default))
            color = QColorDialog.getColor(initial, self, label)
            if color.isValid() and color != initial:
                self.update_title_effect(key, color.name().upper())

    def update_text_content(self):
        clip = self.editable_clip()
        value = self.text_content.toPlainText()
        if clip and clip.id == self.text_content_clip and value.strip() and value != clip.text:
            if not self.text_content_undo:
                self.snapshot()
                self.text_content_undo = True
            clip.text = value
            self.changed()

    def finish_text_content(self):
        self.text_content_undo = False
        clip = self.clip()
        if clip and clip.id == self.text_content_clip and not self.text_content.toPlainText().strip():
            self.text_content.blockSignals(True)
            self.text_content.setPlainText(clip.text)
            self.text_content.blockSignals(False)

    def set_text_alignment(self, alignment):
        clip = self.editable_clip()
        if clip and clip.kind == "text" and clip.text_align != alignment:
            self.snapshot()
            clip.text_align = alignment
            self.changed()

    def update_title_font(self, font):
        clip = self.editable_clip()
        if clip and clip.kind == "text" and font.family() != clip.font_family:
            self.snapshot()
            clip.font_family = font.family()
            self.changed()

    def select_title_color(self):
        clip = self.editable_clip()
        if clip and clip.kind == "text":
            color = QColorDialog.getColor(QColor(clip.color), self, "Màu chữ")
            if color.isValid() and color.name() != clip.color.lower():
                self.snapshot()
                clip.color = color.name().upper()
                self.changed()

    def title_geometry(self, clip, area):
        local = self.position - clip.start
        frame = self.picture.frame
        width, height = frame.width(), frame.height()
        bounds = title_layout(clip, local, width, height)[1]
        return self.preview_transform(clip, local, area), bounds

    def preview_transform(self, clip, local, area):
        x, y, scale, rotation, _ = clip_transform(clip, local)
        width, height = self.picture.frame.width(), self.picture.frame.height()
        transform = QTransform().translate(area.left() + area.width() * x, area.top() + area.height() * y)
        transform.scale(area.width() / width, area.height() / height)
        transform.rotate(rotation)
        transform.scale(scale, scale)
        return transform

    def crop_selection(self):
        clip, track, area = self.clip(), self.track(), self.picture.frame_rect()
        if (clip is None or clip.kind not in ("image", "video")
                or track is None or not track.visible or area.isEmpty() or not clip.start <= self.position < clip.end):
            return None
        local = self.position - clip.start
        source, bounds, sw, sh = self.preview_media_geometry(clip, local)
        transform = self.preview_transform(clip, local, area)
        corners = tuple(transform.map(point) for point in
                        (bounds.topLeft(), bounds.topRight(), bounds.bottomRight(), bounds.bottomLeft()))
        return corners, transform, source, bounds, sw, sh

    def preview_media_geometry(self, clip, local):
        frame = self.preview.frame_at(clip, local)
        width, height = self.picture.frame.width(), self.picture.frame.height()
        estimated = frame is None or frame.isNull()
        sw, sh = (width, height) if estimated else (frame.width(), frame.height())
        source, bounds = crop_rectangles(clip, sw, sh, width, height)
        return source, bounds, sw, sh

    def begin_crop_drag(self, point):
        selection = self.crop_selection()
        if selection is None or self.track().locked or len(self.selection_members()) > 1:
            return None
        corners, transform, source, bounds, sw, sh = selection
        corner = next((i for i, target in enumerate(corners) if (target - point).manhattanLength() <= 14), None)
        inverse, invertible = transform.inverted()
        if corner is None or not invertible:
            return None
        clip = self.clip()
        local = self.position - clip.start
        area = self.picture.frame_rect()
        ratio = min(self.picture.frame.width() / sw, self.picture.frame.height() / sh)
        scale_factor = bounds.width() / (source.width() * ratio)
        return {"id": clip.id, "local": local, "start": point, "corner": corner, "inverse": inverse,
                "transform": transform, "area": area, "editing": False,
                "size": (bounds.width() * sw / source.width(), bounds.height() * sh / source.height()),
                "edges": (100 * source.left() / sw, 100 * (sw - source.right()) / sw,
                          100 * source.top() / sh, 100 * (sh - source.bottom()) / sh),
                "scale": min(10, property_value(clip, "scale", local) * scale_factor),
                "x": property_value(clip, "x", local), "y": property_value(clip, "y", local)}

    def move_crop_drag(self, drag, point, modifiers):
        clip, track = self.clip(), self.track()
        if (clip is None or clip.id != drag["id"] or track is None or track.locked
                or self.position != clip.start + drag["local"]):
            return
        if not drag["editing"] and (point - drag["start"]).manhattanLength() < QApplication.startDragDistance():
            return
        inverse = drag["inverse"]
        delta = inverse.map(point) - inverse.map(drag["start"])
        width, height = drag["size"]
        centered = bool(modifiers & Qt.KeyboardModifier.ControlModifier)

        def adjust(first, second, amount, first_side):
            if centered:
                change = max(-min(first, second), min((max(95, first + second) - first - second) / 2, amount))
                return first + change, second + change
            if first_side:
                return max(0, min(max(95, first + second) - second, first + amount)), second
            return first, max(0, min(max(95, first + second) - first, second + amount))

        left, right, top, bottom = drag["edges"]
        from_left, from_top = drag["corner"] in (0, 3), drag["corner"] in (0, 1)
        edges = (*adjust(left, right, delta.x() * 100 / width * (1 if from_left else -1), from_left),
                 *adjust(top, bottom, delta.y() * 100 / height * (1 if from_top else -1), from_top))
        edges = tuple(round(min(99, max(0, edge)), 1) for edge in edges)
        if any(sum(pair) >= 100 for pair in (edges[:2], edges[2:])):
            return
        if edges == tuple(clip.crop_edges) and not clip.crop:
            return
        if not drag["editing"]:
            self.snapshot()
            drag["editing"] = True
        local = drag["local"]
        if clip.crop:
            self.set_clip_property(clip, "scale", local, drag["scale"])
        clip.crop, clip.crop_edges = "", edges
        change = QPointF() if centered else QPointF(
            ((edges[0] - left) - (edges[1] - right)) * width / 200,
            ((edges[2] - top) - (edges[3] - bottom)) * height / 200)
        transform = drag["transform"]
        shift = transform.map(change) - transform.map(QPointF())
        area = drag["area"]
        for key, offset in (("x", shift.x() / area.width()), ("y", shift.y() / area.height())):
            value = min(3, max(-2, drag[key] + offset))
            if abs(property_value(clip, key, local) - value) > 1e-7:
                self.set_clip_property(clip, key, local, value)
        self.changed()

    def title_corners(self):
        clip, track, area = self.clip(), self.track(), self.picture.frame_rect()
        if (clip is None or clip.kind != "text" or area.isEmpty()
                or track is None or not track.visible or not clip.start <= self.position < clip.end):
            return ()
        transform, bounds = self.title_geometry(clip, area)
        bounds = bounds.adjusted(-4, -3, 4, 3)
        return tuple(transform.map(point) for point in
                     (bounds.topLeft(), bounds.topRight(), bounds.bottomRight(), bounds.bottomLeft()))

    def preview_hit(self, point, area):
        for lane, clip in reversed(list(self.project.active(self.position))):
            if clip.kind == "audio" or not lane.visible:
                continue
            local = self.position - clip.start
            if clip_transform(clip, local)[-1] <= 0:
                continue
            if clip.kind == "text":
                transform, bounds = self.title_geometry(clip, area)
                bounds = bounds.adjusted(-7, -6, 7, 6)
            else:
                _, bounds, _, _ = self.preview_media_geometry(clip, local)
                transform = self.preview_transform(clip, local, area)
            inverse, okay = transform.inverted()
            if okay and bounds.contains(inverse.map(point)):
                return clip
        return None

    def reveal_preview_clip(self, clip):
        self.select_timeline_clip(clip.id)
        tracks = [track.id for track in reversed(self.project.tracks)]
        row = self.timeline.clip_box(clip, tracks)
        self.scroll.ensureVisible(round(self.timeline.x_at(self.position)), round(row.center().y()), 28, 24)

    def begin_object_drag(self, point):
        area = self.picture.frame_rect()
        clip = self.clip()
        media = self.crop_selection()
        if media is not None and any((corner - point).manhattanLength() <= 14 for corner in media[0]):
            return None
        corners = self.title_corners()
        corner = next((i for i, target in enumerate(corners) if (target - point).manhattanLength() <= 12), None)
        if corner is None:
            clip = self.preview_hit(point, area)
        if clip is None:
            if self.selected:
                self.select_track(self.track_id)
            return None
        self.reveal_preview_clip(clip)
        if self.track().locked or len(self.selection_members()) > 1:
            return None
        local = self.position - clip.start
        transform = self.preview_transform(clip, local, area)
        return {"id": clip.id, "start": point, "local": local, "area": area,
                "center": transform.map(QPointF()), "corner": corners[corner] if corner is not None else None,
                "opposite": corners[(corner + 2) % 4] if corner is not None else None, "editing": False,
                "x": property_value(clip, "x", local), "y": property_value(clip, "y", local),
                "scale": property_value(clip, "scale", local)}

    def move_object_drag(self, drag, point, modifiers):
        clip = self.clip()
        if (clip is None or clip.id != drag["id"] or self.position != clip.start + drag["local"]
                or self.track().locked or len(self.selection_members()) > 1):
            return
        delta = point - drag["start"]
        if not drag["editing"] and delta.manhattanLength() < QApplication.startDragDistance():
            return
        values = {}
        if drag["corner"] is not None:
            anchor = drag["center"] if modifiers & Qt.KeyboardModifier.ControlModifier else drag["opposite"]
            diagonal = drag["corner"] - anchor
            length = QPointF.dotProduct(diagonal, diagonal)
            if not length:
                return
            factor = QPointF.dotProduct(diagonal + delta, diagonal) / length
            values["scale"] = min(5, max(.05, drag["scale"] * factor))
            center = anchor + (drag["center"] - anchor) * (values["scale"] / drag["scale"])
            delta = center - drag["center"]
        area = drag["area"]
        values.update(x=min(3, max(-2, drag["x"] + delta.x() / area.width())),
                      y=min(3, max(-2, drag["y"] + delta.y() / area.height())))
        if not drag["editing"]:
            self.snapshot()
            drag["editing"] = True
        for key, value in values.items():
            if abs(property_value(clip, key, drag["local"]) - value) > 1e-7:
                self.set_clip_property(clip, key, drag["local"], value)
        self.changed()

    def begin_inline_title(self, point, area):
        clip = self.preview_hit(point, area)
        if clip is None or clip.kind != "text" or self.project.find_track(clip.track).locked:
            return
        self.reveal_preview_clip(clip)
        if len(self.selection_members()) > 1:
            return
        if clip.watermark:
            self.edit_watermark()
            return
        transform, bounds = self.title_geometry(clip, area)
        box = transform.mapRect(bounds)
        edit = InlineTitleEditor(self.picture)
        edit.setAccessibleName("Sửa văn bản trên trình phát")
        edit.setToolTip("Ctrl+Enter áp dụng, Esc hủy.")
        edit.setPlainText(clip.text)
        ew = round(min(area.width(), max(150, box.width() + 28)))
        eh = min(max(54, round(box.height() + 24)), round(area.height()))
        edit.setGeometry(round(max(area.left(), min(box.center().x() - ew / 2, area.right() - ew))),
                         round(max(area.top(), min(box.center().y() - eh / 2, area.bottom() - eh))), ew, eh)
        edit.finished.connect(lambda value, key=clip.id: self.finish_inline_title(key, value))
        edit.finished.connect(edit.deleteLater)
        edit.show()
        edit.setFocus()
        edit.selectAll()

    def finish_inline_title(self, clip_id, value):
        clip = next((item for item in self.project.clips if item.id == clip_id and item.kind == "text"), None)
        if clip and isinstance(value, str) and value.strip() and value.strip() != clip.text:
            self.snapshot()
            clip.text = value.strip()
            self.changed()

    def edit_text(self, checked=False, existing=False):
        clip = self.editable_clip() if existing else None
        if existing and not clip:
            return
        self.pause()
        dialog = TextDialog(self, clip)
        if dialog.exec() != QDialog.DialogCode.Accepted:
            return
        self.snapshot()
        values = dialog.values()
        if clip:
            clip.text, clip.font_family, clip.color = values
        else:
            try:
                clip = self.project.add_text(*values, round(dialog.duration.value() * 1000), self.track(), self.position)
            except ValueError as error:
                self.undo_history.pop()
                self.status.setText(str(error))
                return
            self.select_clip(clip.id)
        if clip.style != dialog.style.currentData():
            clip.style = dialog.style.currentData()
            clip.text_effects.clear()
        self.changed()

    def edit_watermark(self):
        self.pause()
        selected = self.clip()
        clip = selected if selected and selected.watermark else next(
            (item for item in self.project.clips if item.watermark and item.watermark.entire_project), None)
        if clip is not None and (clip.link_group or self.project.find_track(clip.track).locked):
            self.status.setText("Mở khóa layer hoặc tách nhóm Watermark để chỉnh sửa.")
            return
        frame = self.picture.frame
        dialog = WatermarkDialog(self, clip, max(1000, self.project.duration), frame.toImage() if frame else QImage())
        if dialog.exec() != QDialog.DialogCode.Accepted:
            return
        self.snapshot()
        if dialog.remove_requested:
            if clip is not None:
                self.project.discard_linked_transitions(clip)
                self.project.clips.remove(clip)
                self.select_track(clip.track)
                self.changed(seek=True)
            return
        details = dialog.values()
        duration = max(1, self.project.duration or round(dialog.duration.value() * 1000))
        if clip:
            clip.text, clip.font_family, clip.color = details
            if not self.project.fits(clip.track, 0, duration, clip.id):
                track = self.project.add_track()
                track.name = "Watermark"
                clip.track = track.id
            clip.start, clip.duration = 0, duration
        else:
            try:
                clip = self.project.add_text(*details, duration, None, 0)
            except ValueError as error:
                self.undo_history.pop()
                self.status.setText(str(error))
                return
            self.project.find_track(clip.track).name = "Watermark"
        clip.style = dialog.style.currentData()
        clip.base.update(dialog.layout_values())
        clip.watermark = dialog.config()
        self.select_clip(clip.id)
        self.changed()

    def edit_subtitle_cover(self):
        clip = self.clip()
        if clip is None or clip.kind != "video":
            clip = next((item for item in self.project.clips if item.kind == "video"), None)
        if clip is None or clip.kind != "video":
            self.status.setText("Chọn clip video để che phụ đề dính vào hình.")
            return
        self.pause()
        if any(self.project.find_track(item.track).locked for item in self.project.clips if item.kind == "video"):
            self.status.setText("Mở khóa các layer video để áp dụng vùng che toàn dự án.")
            return
        node = self.preview.nodes.get(clip.id)
        image = node.raw if node is not None else None
        if image is None or image.isNull():
            try:
                position = clip.source_position(min(clip.duration - 1, max(0, self.position - clip.start)))
                image = source_video_frame(clip.path, position)
            except RUN_ERRORS:
                image = QImage()
        text_layers = {item.track for item in self.project.clips if item.kind == "text"
                       and item.logo is None and item.watermark is None}
        dialog = CoverDialog(self, self.project.subtitle_cover or clip.cover, image, clip.label,
                             (track for track in self.project.tracks if track.id in text_layers))
        if dialog.exec() != QDialog.DialogCode.Accepted:
            return
        self.snapshot()
        self.project.subtitle_cover = None if dialog.remove_requested or not dialog.enabled.isChecked() else dialog.config()
        for item in self.project.clips:
            if item.kind == "video":
                item.cover = self.project.subtitle_cover
        self.changed()

    def audio_directory(self):
        return self.path.with_name(self.path.stem + ".media")

    def record_audio(self):
        track = self.track()
        if track is None:
            QMessageBox.information(self, "Thu âm", "Hãy chọn một layer trước khi thu âm.")
            return
        self.pause()
        start = self.position
        dialog = RecordingDialog(self, self.audio_directory() / "Recordings")
        if dialog.exec() == QDialog.DialogCode.Accepted and dialog.path:
            try:
                with wave.open(str(dialog.path), "rb") as recording:
                    duration = round(recording.getnframes() * 1000 / recording.getframerate())
                if duration <= 0 or start + duration > MAX_TIME:
                    raise ValueError("Bản ghi trống hoặc vượt giới hạn timeline.")
            except (*RUN_ERRORS, wave.Error, EOFError) as error:
                self.status.setText(f"Không thể đưa bản thu vào timeline. {error}")
                return
            self.snapshot()
            if not self.project.fits(track.id, start, duration):
                track = self.project.add_track(index=self.project.tracks.index(track))
            path = str(dialog.path)
            self.project.media[path] = ["audio", duration]
            clip = Clip(new_id(), track.id, path, "audio", duration, start, has_audio=True)
            self.project.clips.append(clip)
            self.select_clip(clip.id)
            self.changed(seek=True)
            self.status.setText("Đã thêm bản thu vào timeline.")

    def voiceover(self):
        if self.voice_job is not None or self.pending is not None or self.subtitle_job is not None:
            self.status.setText("Hãy chờ tác vụ hiện tại hoàn tất.")
            return
        self.pause()
        try:
            voices = installed_voices()
        except RUN_ERRORS:
            voices = []
        dialog = ReviewDialog(self, self.project, self.clip(), voices, self.audio_directory() / "Long-tieng", dubbing=True)
        if dialog.exec() != QDialog.DialogCode.Accepted:
            return
        clips, options = dialog.job()
        self.status.setText("Đang chuẩn bị lồng tiếng…")
        self.export_button.setEnabled(False)
        self.voice_job = self.executor.submit(
            create_dubbing, deepcopy(clips), options, dialog.manual.toPlainText().strip(), self.position,
            dialog.rate.value() if dialog.rate.isEnabled() else 0,
            dialog.original_captions.isChecked(), dialog.dubbed_captions.isChecked(),
            dialog.cover_original.isChecked(), self.review_progress.emit)
        self.voice_layer_name = "Lồng tiếng"
        self.poll_voice.start()

    def review_movie(self):
        if self.voice_job is not None or self.pending is not None or self.subtitle_job is not None:
            self.status.setText("Hãy chờ tác vụ hiện tại hoàn tất.")
            return
        self.pause()
        try:
            voices = installed_voices()
        except RUN_ERRORS:
            voices = []
        dialog = ReviewDialog(self, self.project, self.clip(), voices, self.audio_directory() / "Review")
        if dialog.exec() != QDialog.DialogCode.Accepted:
            return
        clips, options = dialog.job()
        self.review_options = options
        self.status.setText("Đang chuẩn bị Review phim…")
        self.export_button.setEnabled(False)
        self.voice_layer_name = "Review phim"
        self.voice_job = self.executor.submit(create_review, deepcopy(clips), options, self.project.duration,
                                              self.review_progress.emit)
        self.poll_voice.start()

    def finish_voiceover(self):
        if not self.voice_job.done():
            return
        job, self.voice_job = self.voice_job, None
        self.poll_voice.stop()
        try:
            rows = job.result()
            if isinstance(rows, DubbingResult):
                self.add_dubbing_result(rows)
                self.export_button.setEnabled(bool(self.project.clips) and self.pending is None)
                return
            if isinstance(rows, ReviewScript):
                dialog = CapCutWebDialog(self, rows.words)
                if dialog.exec() == QDialog.DialogCode.Accepted:
                    self.voice_job = self.executor.submit(finish_review, rows, self.review_options,
                                                          self.review_progress.emit, dialog.path)
                    self.poll_voice.start()
                    return
                self.review_options = None
                self.status.setText("Đã hủy nhập giọng CapCut.")
                self.export_button.setEnabled(bool(self.project.clips))
                return
            self.add_voice_clips(rows, self.voice_layer_name)
            if self.voice_layer_name == "Review phim":
                self.seek(rows[0][0])
                self.status.setText(f"Đã thêm Review phim vào timeline. Kết quả lưu tại {rows[0][1].parent}")
        except RUN_ERRORS as error:
            self.status.setText(str(error))
        self.review_options = None
        self.export_button.setEnabled(bool(self.project.clips) and self.pending is None)

    def add_dubbing_result(self, result):
        self.add_voice_clips(result.audio, "Lồng tiếng")
        voice = self.clip()
        for cues, label in ((result.originals, "Phụ đề gốc"), (result.translations, "Phụ đề lồng tiếng")):
            if cues:
                self.add_subtitle_cues(cues, label, checkpoint=False)
        videos = [clip for clip in self.project.clips if clip.kind == "video"]
        locked = any(self.project.find_track(clip.track).locked for clip in videos)
        if result.cover and videos and not locked:
            cover = self.project.subtitle_cover or next((clip.cover for clip in videos if clip.cover), None)
            self.project.subtitle_cover = cover or SubtitleCover()
            for clip in videos:
                clip.cover = self.project.subtitle_cover
        self.select_clip(voice.id)
        self.seek(voice.start)
        self.changed()
        self.status.setText("Đã thêm bản lồng tiếng. Mở khóa layer video để áp dụng Che Sub." if result.cover and locked
                            else f"Đã thêm {len(result.audio)} đoạn lồng tiếng vào timeline.")

    def add_voice_clips(self, rows, label, preferred=None):
        prepared = []
        for start, path in rows:
            kind, duration, audio, *_ = probe(path)
            if kind != "audio" or not audio or start + duration > MAX_TIME:
                raise ValueError("Bản ghi vượt giới hạn timeline hoặc không có rãnh tiếng.")
            prepared.append((start, path, duration))
        if not prepared:
            return
        self.snapshot()
        lanes = [preferred] if preferred else []
        for start, path, duration in prepared:
            track = next((track for track in lanes if self.project.fits(track.id, start, duration)), None)
            if track is None:
                track = self.project.add_track()
                track.name = label
                lanes.append(track)
            clip = Clip(new_id(), track.id, str(path), "audio", duration, start, has_audio=True)
            self.project.clips.append(clip)
        self.select_clip(clip.id)
        self.changed()
        self.status.setText(f"Đã thêm {len(prepared)} clip âm thanh vào timeline.")

    def drop_edge_motion(self, key, clip_id, edge):
        if key in EFFECT_GROUPS["object"]:
            self.select_clip(clip_id)
            self.edit_catalog_effect("object", key, edge=True, edge_position=edge)

    def edit_linked_transition(self, incoming_id):
        clip = next((item for item in self.project.clips if item.id == incoming_id), None)
        edge = self.project.transition_into(clip) if clip else None
        if edge:
            self.open_linked_transition(edge.effect, incoming_id)

    def remove_linked_transition(self, incoming_id):
        self.select_clip(incoming_id)
        self.remove_transition()

    def open_linked_transition(self, effect, incoming_id=None):
        definition = EFFECT_GROUPS["transition"].get(effect)
        if definition is None:
            return
        project = self.project
        incoming = next((clip for clip in project.clips if clip.id == incoming_id), None)
        if incoming_id is None:
            selected = self.clip()
            if selected:
                track = sorted((clip for clip in project.clips if clip.track == selected.track), key=lambda clip: clip.start)
                choices = [right for left, right in zip(track, track[1:])
                           if selected.id in (left.id, right.id) and left.kind != "audio" and right.kind != "audio"
                           and (project.transition_into(right) or 0 <= right.start - left.end <= 1000)]
                incoming = min(choices, key=lambda clip: abs(clip.start - self.position), default=None)
        outgoing = project.previous_clip(incoming) if incoming else None
        if (not incoming or not outgoing or project.find_track(incoming.track).locked
                or incoming.kind == "audio" or outgoing.kind == "audio"):
            self.status.setText("Kéo mẫu vào điểm nối hai clip hình hoặc chữ trên cùng layer đã mở khóa.")
            return
        current = project.transition_into(incoming)
        legacy = current is not None and not current.centered
        maximum = project.transition_limit(outgoing, incoming) if legacy else project.centered_limit(outgoing, incoming)
        if maximum < 50:
            self.status.setText("Hai clip còn quá ít thời lượng để chuyển cảnh.")
            return
        self.pause()
        duration = min(maximum, current.duration if current else 1500)
        dialog = TransitionDialog(self, definition, duration, maximum,
                                  current.params if current and current.effect == effect else {})

        def apply_to(target):
            clip = next(item for item in target.clips if item.id == incoming.id)
            length, params = dialog.values()
            if legacy:
                target.set_transition(clip, effect, length)
                target.transition_into(clip).params = params
            else:
                target.set_centered_transition(clip, effect, length, params)
            return clip, target.transition_into(clip)

        def preview_settings():
            draft = deepcopy(project)
            try:
                clip, edge = apply_to(draft)
            except ValueError as error:
                self.status.setText(str(error))
                return
            start, end = edge.bounds(clip)
            position = start + round((end - start) * .43)
            self.timeline.project = draft
            self.timeline.position = position
            self.timeline.resize_canvas()
            self.preview.project = draft
            self.preview.render_at(position, seek=True)

        dialog.updated.connect(preview_settings)
        preview_settings()
        accepted = dialog.exec()
        self.timeline.project = self.preview.project = project
        if accepted == QDialog.DialogCode.Accepted:
            self.snapshot()
            try:
                clip, edge = apply_to(project)
            except ValueError as error:
                self.undo_history.pop()
                self.status.setText(str(error))
            else:
                self.select_clip(clip.id)
                self.changed(seek=True)
                self.seek(sum(edge.bounds(clip)) // 2)
        else:
            self.refresh()
            self.preview.render_at(self.position, seek=True)
        dialog.deleteLater()

    def apply_transition(self):
        clip = self.editable_clip()
        if not clip:
            return
        effect = self.transition.currentData()
        if not effect:
            return
        self.change_transition(clip, effect, round(self.transition_duration.value() * 1000))

    def remove_transition(self):
        clip = self.editable_clip()
        if clip:
            self.change_transition(clip, "", 0)

    def change_transition(self, clip, effect, duration):
        self.pause()
        self.snapshot()
        try:
            self.project.set_transition(clip, effect, duration)
        except ValueError as error:
            self.undo_history.pop()
            self.status.setText(str(error))
            return
        self.changed(seek=True)
        self.seek(clip.start + duration // 2)

    def seek(self, position):
        self.position = max(0, min(position, self.project.duration))
        if self.playing:
            self.anchor = monotonic() - self.position / 1000
        self.show_position(seek=True)
        self.refresh_property()

    def show_position(self, seek=False):
        self.timeline.position = self.position
        self.timeline.update()
        self.sync_transport()
        self.preview.render_at(self.position, self.playing, seek)

    def sync_transport(self):
        if self.host is not None:
            def at(ms):
                seconds = ms // 1000
                return f"{seconds // 3600:02}:{seconds // 60 % 60:02}:{seconds % 60:02}"
            self.time.setText(f"{at(self.position)} / {at(self.project.duration)}")
        else:
            self.time.setText(f"{clock(self.position)} / {clock(self.project.duration)}")
        self.preview_scrub.blockSignals(True)
        self.preview_scrub.setRange(0, self.project.duration)
        if not self.preview_scrub.isSliderDown():
            self.preview_scrub.setValue(self.position)
        self.preview_scrub.blockSignals(False)

    def toggle_play(self):
        if self.playing:
            self.pause()
        elif self.project.duration:
            if self.position >= self.project.duration:
                self.position = 0
            self.anchor = monotonic() - self.position / 1000
            self.playing = True
            self.set_play_icon(True)
            self.show_position(seek=True)
            self.tick.start()

    def play_tick(self):
        self.position = min(self.project.duration, round((monotonic() - self.anchor) * 1000))
        if self.position >= self.project.duration:
            self.pause()
        else:
            self.show_position()

    def pause(self):
        if self.playing:
            self.tick.stop()
            self.playing = False
            self.set_play_icon(False)
            self.show_position()
            self.refresh_property()

    def set_play_icon(self, active):
        label = "Tạm dừng" if active else "Phát"
        self.play_button.setIcon(editor_icon("pause" if active else "play", "#182337"))
        self.play_button.setAccessibleName(label)
        self.play_button.setToolTip(label)

    def autosave(self):
        if self.dirty and QApplication.activeModalWidget() is None:
            self.save(automatic=True)

    def save(self, *, automatic=False):
        try:
            self.project.save(self.path)
        except RUN_ERRORS as error:
            self.save_state.setText("●  Lưu tự động thất bại" if automatic else "●  Lưu thất bại")
            self.status.setText(f"Không lưu được dự án. {error}")
            return False
        self.dirty = False
        self.save_state.setText("●  Tự động lưu" if automatic else "●  Đã lưu")
        if not automatic or self.status.text() == "Chưa lưu thay đổi." or self.status.text().startswith("Không lưu được dự án."):
            self.status.setText("Đã tự động lưu dự án." if automatic else "Đã lưu dự án.")
        return True

    def select_profile(self, index):
        size = self.profile.itemData(index)
        if size is None:
            dialog = QDialog(self)
            dialog.setWindowTitle("Khung hình tùy chỉnh")
            form = QFormLayout(dialog)
            axes = []
            for title, value in (("Chiều rộng", self.project.width), ("Chiều cao", self.project.height)):
                field = QSpinBox()
                field.setAccessibleName(title)
                field.setRange(2, 3840)
                field.setSingleStep(2)
                field.setSuffix(" px")
                field.setValue(value)
                form.addRow(title, field)
                axes.append(field)
            buttons = QDialogButtonBox(QDialogButtonBox.StandardButton.Ok | QDialogButtonBox.StandardButton.Cancel)
            confirm = buttons.button(QDialogButtonBox.StandardButton.Ok)
            confirm.setText("Áp dụng")
            buttons.button(QDialogButtonBox.StandardButton.Cancel).setText("Hủy")
            for field in axes:
                field.valueChanged.connect(lambda: confirm.setEnabled(all(axis.value() % 2 == 0 for axis in axes)))
            buttons.accepted.connect(dialog.accept)
            buttons.rejected.connect(dialog.reject)
            form.addRow(buttons)
            if dialog.exec() != QDialog.DialogCode.Accepted:
                self.refresh()
                return
            size = tuple(field.value() for field in axes)
        if size != (self.project.width, self.project.height):
            self.pause()
            self.snapshot()
            self.project.width, self.project.height = size
            self.apply_workspace_width()
            self.changed(seek=True)
        else:
            self.refresh()

    def configure_export(self):
        self.pause()
        dialog = ExportDialog(self, self.project)
        if dialog.exec() == QDialog.DialogCode.Accepted:
            settings = dialog.project_settings()
            if self.project.export_settings != settings:
                self.snapshot()
                self.project.export_settings = settings
                self.changed()

    def export(self):
        if not self.project.clips or self.pending is not None or self.voice_job is not None or self.subtitle_job is not None:
            return
        self.pause()
        dialog = ExportDialog(self, self.project, suggested_video_path(self.path), compact=True)
        if dialog.exec() == QDialog.DialogCode.Accepted:
            path = dialog.destination()
            options = dialog.options()
            width, height = options.size(self.project.width, self.project.height)
            quality = QUALITY.get(options.crf, f"CRF {options.crf}")
            if options.rate_control == "bitrate":
                quality = f"{options.video_kbps / 1000:g} Mbps"
            settings = f"{path.suffix[1:].upper()} · {width} × {height} · {options.fps or self.project.fps} fps · {quality}"
            cancel = Event()
            progress = ExportProgress(self, path, settings, cancel)
            progress.finished.connect(progress.deleteLater)
            self.video_progress = progress
            progress.show()
            self.export_button.setEnabled(False)
            self.status.setText("Đang xuất timeline…")
            previous = None

            def update(stage, percent, message):
                nonlocal previous
                if message or previous != (stage, percent):
                    previous = stage, percent
                    self.video_stage.emit(stage, percent, message)

            self.pending = self.executor.submit(export_timeline, deepcopy(self.project), path, options,
                                                update=update, cancel=cancel)
            self.poll_export.start()

    def update_video_progress(self, stage, percent, message):
        if self.video_progress is not None:
            self.video_progress.update_state(stage, percent, message)

    def finish_export(self):
        if not self.pending.done():
            return
        self.poll_export.stop()
        error = self.pending.exception()
        self.pending = None
        detail = "Đã xuất video."
        if self.video_progress is not None:
            self.video_progress.complete(error)
            self.video_progress = None
        if self.mp3_progress is not None:
            self.mp3_progress.hide()
            self.mp3_progress.deleteLater()
            self.mp3_progress = None
            detail = "Đã xuất lớp âm thanh ra MP3."
        self.status.setText(str(error) if error else detail)
        self.export_button.setEnabled(bool(self.project.clips))

    def closeEvent(self, event):
        if self.pending or self.voice_job or self.subtitle_job:
            self.status.setText("Cửa sổ có thể đóng khi tác vụ hiện tại hoàn tất.")
            event.ignore()
            return
        self.pause()
        if self.dirty and not self.save(automatic=True):
            choice = QMessageBox.question(self, "Lưu timeline", "Tự động lưu thất bại. Bạn muốn thử lưu lại trước khi đóng?",
                                          QMessageBox.StandardButton.Save | QMessageBox.StandardButton.Discard |
                                          QMessageBox.StandardButton.Cancel, QMessageBox.StandardButton.Cancel)
            if choice == QMessageBox.StandardButton.Cancel or (choice == QMessageBox.StandardButton.Save and not self.save()):
                event.ignore()
                return
        self.autosave_timer.stop()
        self.preview.shutdown()
        self.executor.shutdown(wait=False)
        self.thumbnail_pool.shutdown(wait=False, cancel_futures=True)
        super().closeEvent(event)
        if self.host is not None:
            self.host.finish()


STYLE = """
QWidget { background: #1c222d; color: #e8edf7; font: 10pt "Segoe UI"; }
QLabel#title { font-size: 16pt; font-weight: 700; }
QPushButton#titleCard { background: #222c3a; border: 1px solid #39475a; border-radius: 7px; padding: 0; }
QPushButton#titleCard:hover, QPushButton#titleCard:focus { background: #2d3a4c; border-color: #7291b6; }
QPushButton#titleCard QLabel { background: transparent; }
QLabel#titleFont { color: #a0afc4; font-size: 10px; }
QPushButton#titleCard QLabel#titleSize { color: #d1dff2; background: #304156; border-radius: 4px; padding: 3px 7px; font-size: 10px; }
QLabel#section { color: #b8c7dd; font-weight: 700; padding: 4px 5px; }
QLabel#timelineHeading { color: #afc0dc; font-weight: 700; font-size:11px; letter-spacing:1px; padding: 4px 1px; }
QPushButton#waveformCard { background: #242c38; border: 1px solid #394354; border-radius: 8px; }
QPushButton#waveformCard:hover, QPushButton#waveformCard:focus { background: #2b3646; border-color: #8199b6; }
QPushButton#waveformCard QLabel { background: transparent; }
QPushButton#visualEffectCard { background: #242c38; border: 1px solid #3a4555; border-radius: 8px; }
QPushButton#visualEffectCard:hover, QPushButton#visualEffectCard:focus { background: #2b3444; border-color: #8299be; }
QPushButton#visualEffectCard QLabel { background: transparent; }
QLabel#effectCardKind { color: #9abbb9; font-size: 9px; font-weight: 700; }
QLabel#effectSectionTitle { color: #cfdaf0; font-size: 10px; font-weight: 700; }
QLabel#effectSectionHint { color: #99acc2; font-size: 11px; }
QTabWidget#visualEffectTabs::pane { border: 0; margin-top: 3px; }
QTabWidget#visualEffectTabs QTabBar::tab { background: transparent; border: 0; border-bottom: 2px solid transparent; padding: 7px 4px; }
QTabWidget#visualEffectTabs QTabBar::tab:selected { border-bottom-color: #a4b9e7; color: #edf3ff; }
QLabel#waveformName { color: #edf2fc; font-weight: 700; }
QLabel#waveformDescription { color: #9baabe; font-size: 11px; }
QLabel#saveState { color: #a9cca9; padding: 0 8px; }
QPushButton#editorBack {
    background: #25384d; color: #e6f1ff; border: 1px solid #5d85ac;
    border-radius: 7px; padding: 3px 10px; font-weight: 600;
}
QPushButton#editorBack:hover, QPushButton#editorBack:focus { background: #304761; border-color: #88b7e3; }
QPushButton#editorBack:pressed { background: #1e3044; border-color: #75a1cd; }
QLabel#preview { background: #0c1017; border: 1px solid #344056; border-radius: 8px; }
QFrame#inspector, QFrame#library, QTabWidget::pane { border: 1px solid #364154; border-radius: 6px; }
Editor[embedded="true"] QLabel#title { font-size: 14px; }
QLabel#projectProfile { padding: 4px 8px; background: #242e3d; border: 1px solid #36445a; border-radius: 5px; }
QLabel#playerHeading { font-size: 12px; font-weight: 700; }
QPushButton#stageTool { font-size: 11px; padding: 2px 5px; }
QPushButton#mediaImport { background: #a0b2dd; color: #192133; font-weight: 700; }
QListWidget#mediaGallery { padding: 2px; background: #151a23; }
QListWidget#mediaGallery::item { padding: 3px; border-radius: 5px; background: #232c39; }
QListWidget#mediaGallery::item:selected { background: #30415a; }
QLineEdit { background: #222b38; border: 1px solid #344157; border-radius: 5px; padding: 4px; }
QFrame#layerCard { background: #1a202a; border: 1px solid #3a4657; border-radius: 8px; }
QLabel#layerTitle { font-size: 14px; font-weight: 700; }
QLabel#layerStatus { color: #91d3bb; border: 1px solid #3c6a62; border-radius: 4px; padding: 1px 4px; }
QLabel#layerCount { color: #a0afc4; font-size: 11px; }
QLabel#audioInspectorHeading { color: #bcb8d4; font-size: 11px; font-weight: 700; }
QLineEdit#layerVolume { background: #171c24; border: 1px solid #374254; border-radius: 6px; padding: 4px 6px; }
QPushButton#removeLayer { color: #eba5a5; border-color: #80515d; }
QPushButton#libraryTab:checked { background: #394b67; border-color: #91abdf; }
QTabBar::tab { color: #b8c7dd; padding: 7px 8px; background: #222b3a; border-bottom: 2px solid transparent; }
QTabBar::tab:selected { color: #f1f5ff; background: #303c50; border-bottom-color: #a6bce8; }
QTabWidget#clipInspectorTabs::pane { border: 0; }
QTabWidget#clipInspectorTabs QTabBar::tab { padding: 4px 9px; margin-right: 3px; border-radius: 5px; }
QTabWidget#clipInspectorTabs QTabBar::tab:selected { border: 1px solid #8c8bb8; background: #30334b; }
QPushButton, QComboBox, QDoubleSpinBox, QListWidget {
    border: 1px solid #4b5b71; border-radius: 5px; padding: 5px 7px; background: #242d3c;
}
QLineEdit#inspectorNumber { color: #e8edf7; background: #242d3c; border: 1px solid #4b5b71; border-radius: 5px; padding: 1px 5px; }
QPushButton:hover { background: #343f51; }
QPushButton#primary { background: #d4abba; color: #2d202c; font-weight: 700; }
QPushButton#editorPlay { background: #9fb0db; color: #151d31; font-weight: 700; }
QPushButton#editorVoice { background:#284652; color:#e1f6ff; border-color:#69daeb; font-weight:700; }
QPushButton#editorReview { background:#3f3151; color:#efdef6; border-color:#d6a1f5; font-weight:700; padding:5px 4px; }
QPushButton#editorSnap:checked { background:#2d3b53; border-color:#819cce; }
QPushButton#compactButton, QPushButton#mediaAddButton { padding: 3px; }
QPushButton#mediaAddButton::menu-indicator { image: none; width: 0; }
QPushButton:checked { background: #374a63; border-color: #90aacd; }
QToolButton#laneTool { background: #293343; border: 1px solid #475871; border-radius: 4px; }
QToolButton#laneTool:hover { background: #394c65; }
QToolButton#laneTool:disabled { background: #222832; border-color: #333b4b; }
QPushButton:disabled, QPushButton#primary:disabled { background: #242d3c; color: #9aa8bc; }
QScrollBar:vertical { width: 9px; background: #171e29; }
QScrollBar:horizontal { height: 9px; background: #171e29; }
QScrollBar::handle { background: #465368; border-radius: 3px; min-width: 24px; min-height: 24px; }
QScrollBar::add-line, QScrollBar::sub-line { width: 0; height: 0; background: #171e29; border: 0; }
QScrollBar::add-page, QScrollBar::sub-page, QAbstractScrollArea::corner { background: #171e29; border: 0; }
QAbstractItemView { outline: 0; }
QListWidget::item:focus { border: 1px solid #526587; }
QSlider::groove:horizontal { height: 4px; background: #343e50; border-radius: 2px; }
QSlider::sub-page:horizontal { background: #a7b2d1; border-radius: 2px; }
QSlider::handle:horizontal { width: 11px; margin: -4px 0; background: #dedaf3; border-radius: 5px; }
"""


def main():
    embedded = len(sys.argv) == 4 and sys.argv[2] == "--embed"
    if len(sys.argv) != 2 and not embedded:
        return 2
    app = QApplication(["Rinachi Studio-clone", "-platform", "windows:dpiawareness=0"] if embedded else [])
    app.setStyleSheet(STYLE)
    try:
        path = Path(sys.argv[1])
        window = Editor(path, TimelineProject.load(path))
        if embedded:
            from editor_host import EditorHost
            host = EditorHost(window, int(sys.argv[3]))
    except RUN_ERRORS as error:
        if embedded:
            print(str(error), file=sys.stderr)
            return 1
        QMessageBox.critical(None, "Rinachi Studio", str(error))
        return 0
    if not embedded:
        window.show()
    return app.exec()


if __name__ == "__main__":
    raise SystemExit(main())
