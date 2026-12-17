from copy import deepcopy
from pathlib import Path
from subprocess import SubprocessError

from PySide6.QtCore import Qt, QUrl
from PySide6.QtGui import QColor, QDesktopServices
from PySide6.QtWidgets import (QCheckBox, QColorDialog, QDialog, QDialogButtonBox, QDoubleSpinBox, QFormLayout,
                               QGridLayout, QHBoxLayout, QInputDialog, QLabel, QMenu, QPushButton, QSlider)

from timeline_project import MAX_TIME, Motion, new_id, probe, property_value


class TimelineActions:
    def selection_members(self):
        return [clip for clip in self.project.clips if clip.id in self.selected_ids or clip.id == self.selected]

    def set_timeline_selection(self, clips, primary=None):
        self.selected_ids = {clip.id for clip in clips}
        self.selected = primary.id if primary else clips[0].id if clips else ""
        if self.selected:
            self.track_id = (primary or clips[0]).track
        self.refresh()

    def select_timeline_clip(self, clip_id, toggle=False):
        clip = next((item for item in self.project.clips if item.id == clip_id), None)
        if clip is None:
            return
        self.pause()
        members = self.project.linked_clips(clip)
        if toggle:
            selected = {item.id for item in self.selection_members()}
            selected.symmetric_difference_update(item.id for item in members)
            self.set_timeline_selection([item for item in self.project.clips if item.id in selected],
                                        clip if clip.id in selected else None)
        elif clip.id in self.selected_ids:
            self.set_timeline_selection(self.selection_members(), clip)
        else:
            self.set_timeline_selection(members, clip)

    def select_all_track_items(self):
        clips = [clip for clip in self.project.clips if clip.track == self.track_id]
        selected = {clip.id for clip in self.selection_members()}
        self.set_timeline_selection([] if selected == {clip.id for clip in clips} else clips)

    def can_join(self, clips):
        return (len(clips) >= 2 and len({clip.track for clip in clips}) == 1
                and not self.project.find_track(clips[0].track).locked
                and (not clips[0].link_group or any(clip.link_group != clips[0].link_group for clip in clips)))

    def join_selected_items(self):
        clips = self.selection_members()
        if not self.can_join(clips):
            self.status.setText("Chọn ít nhất hai đối tượng trên cùng một layer không bị khóa.")
            return
        self.snapshot()
        group = next((clip.link_group for clip in clips if clip.link_group), "") or new_id()
        for clip in clips:
            clip.link_group = group
        self.selected = ""
        self.selected_ids.clear()
        self.changed()

    def unlink_selected_items(self):
        groups = {clip.link_group for clip in self.selection_members()
                  if clip.link_group and not self.project.find_track(clip.track).locked}
        if not groups:
            return
        self.snapshot()
        for clip in self.project.clips:
            if clip.link_group in groups:
                clip.link_group = ""
        self.selected = ""
        self.selected_ids.clear()
        self.changed()

    def group_action_menu(self, clips):
        menu = QMenu(self)
        unlocked = all(not self.project.find_track(clip.track).locked for clip in clips)
        if self.can_join(clips):
            menu.addAction("Nối các đối tượng đã chọn · Ctrl+J", self.join_selected_items)
        if any(clip.link_group for clip in clips):
            menu.addAction("Tách nhóm · Ctrl+Shift+J", self.unlink_selected_items).setEnabled(unlocked)
        menu.addAction("Sao chép · Ctrl+C", self.copy_clip)
        menu.addAction("Cắt · Ctrl+X", self.cut_to_clipboard).setEnabled(unlocked)
        menu.addAction("Dán tại đầu phát · Ctrl+V", self.paste_clip).setEnabled(self.clipboard_clip is not None)
        menu.addAction("Xóa các đối tượng đã chọn · Delete", self.remove_clip).setEnabled(unlocked)
        return menu

    def move_clip_group(self, anchor, clips, track, start):
        ids = {clip.id for clip in clips}
        single_lane = all(clip.track == anchor.track for clip in clips)
        delta = max(start - anchor.start, -min(clip.start for clip in clips))
        placements = [(clip, (track if single_lane or clip.id == anchor.id else clip.track), clip.start + delta)
                      for clip in clips]
        if all(clip.track == lane and clip.start == at for clip, lane, at in placements):
            return
        # A persistent group always moves to the same target layer, even as part of a larger selection.
        if not single_lane and anchor.link_group:
            placements = [(clip, track if clip.link_group == anchor.link_group else lane, at)
                          for clip, lane, at in placements]
        if (any(self.project.find_track(clip.track).locked or self.project.find_track(lane).locked
                or at + clip.duration > MAX_TIME
                or any(other.track == lane and other.id not in ids and at < other.end and at + clip.duration > other.start
                       for other in self.project.clips) for clip, lane, at in placements)
                or any(lane == other_lane and at < other_at + other.duration and at + clip.duration > other_at
                       for index, (clip, lane, at) in enumerate(placements)
                       for other, other_lane, other_at in placements[index + 1:])):
            self.status.setText("Không đủ chỗ để di chuyển các đối tượng đã chọn.")
            return
        self.pause()
        self.snapshot()
        lanes = {clip.id: lane for clip, lane, _ in placements}
        self.project.transitions = [edge for edge in self.project.transitions
                                    if (edge.outgoing not in ids and edge.incoming not in ids)
                                    or (edge.outgoing in ids and edge.incoming in ids
                                        and lanes[edge.outgoing] == lanes[edge.incoming])]
        for clip, lane, at in placements:
            clip.track, clip.start = lane, at
        self.track_id = anchor.track
        self.changed(seek=True)

    def paste_clip_group(self, sources, edges):
        first = min(clip.start for clip in sources)
        if self.position + max(clip.end for clip in sources) - first > MAX_TIME:
            self.status.setText("Nhóm vượt quá giới hạn timeline.")
            return
        self.pause()
        self.snapshot()
        source_tracks = dict.fromkeys(clip.track for clip in sources)
        lanes = {}
        for source_track in source_tracks:
            lane = self.track() if len(source_tracks) == 1 else self.project.find_track(source_track)
            if lane is None or any(not self.project.fits(lane.id, self.position + clip.start - first, clip.duration)
                                   for clip in sources if clip.track == source_track):
                lane = self.project.add_track()
            lanes[source_track] = lane.id
        clones = {clip.id: deepcopy(clip) for clip in sources}
        groups = {}
        for clip in clones.values():
            clip.id, clip.track, clip.start = new_id(), lanes[clip.track], self.position + clip.start - first
            if clip.link_group:
                if clip.link_group not in groups:
                    groups[clip.link_group] = new_id()
                clip.link_group = groups[clip.link_group]
        for clip in clones.values():
            if clip.waveform and clip.waveform.audio_id in clones:
                clip.waveform.audio_id = clones[clip.waveform.audio_id].id
        self.project.clips.extend(clones.values())
        for edge in deepcopy(edges):
            edge.outgoing, edge.incoming = clones[edge.outgoing].id, clones[edge.incoming].id
            self.project.transitions.append(edge)
        self.set_timeline_selection(list(clones.values()))
        self.changed(seek=True)

    def timeline_clip_menu(self, clip_id, point):
        self.select_timeline_clip(clip_id)
        clips = self.selection_members()
        menu = self.group_action_menu(clips) if len(clips) > 1 else self.clip_action_menu(self.clip())
        menu.exec(point)

    def clip_action_menu(self, clip):
        menu = QMenu(self)
        track = self.project.find_track(clip.track)
        unlocked = not track.locked
        inside = clip.start < self.position < clip.end
        linked = self.project.transition_into(clip) is not None or self.project.transition_from(clip) is not None

        def add(label, callback, enabled=True, parent=menu):
            action = parent.addAction(label, callback)
            action.setEnabled(enabled)
            return action

        add("Đến đầu mục", lambda: self.seek(clip.start))
        add("Đến cuối mục", lambda: self.seek(clip.end))
        menu.addSeparator()
        add("Keyframe tự do…", self.open_keyframes)
        quick = menu.addMenu("Đặt nhanh keyframe")
        for key, label in (("x", "Vị trí ngang"), ("y", "Vị trí dọc"), ("scale", "Kích thước"),
                           ("rotation", "Xoay"), ("opacity", "Độ mờ"), ("volume", "Âm lượng")):
            if key in clip.properties:
                add(f"Đặt keyframe · {label}", lambda checked=False, prop=key: self.set_quick_keyframe(prop),
                    unlocked and clip.start <= self.position <= clip.end, quick)
        quick.addSeparator()
        previous, following = self.neighbor_keyframes(clip)
        add("Đến keyframe trước", lambda: self.seek(previous), previous is not None, quick)
        add("Đến keyframe sau", lambda: self.seek(following), following is not None, quick)
        menu.addSeparator()
        add("Tách · Ctrl+B", self.split_clip, unlocked and inside)
        if clip.kind in ("image", "video"):
            add("Tách nền…", self.edit_chroma, unlocked)
        add("Nhân đôi layer · Ctrl+D", self.duplicate_selected_layer, unlocked)
        add("Sao chép · Ctrl+C", self.copy_clip)
        add("Cắt · Ctrl+X", self.cut_to_clipboard, unlocked)
        add("Dán tại đầu phát · Ctrl+V", self.paste_clip, unlocked and self.clipboard_clip is not None)
        add("Cắt mép trái tới đầu phát · Ctrl+[", lambda: self.trim_clip("before"), unlocked and inside)
        add("Cắt mép phải tới đầu phát · Ctrl+]", lambda: self.trim_clip("after"), unlocked and inside)
        add("Nhập độ dài…", self.edit_clip_length, unlocked and not linked)
        moves = menu.addMenu("Chuyển sang layer")
        for lane in reversed(self.project.tracks):
            if lane.id != track.id:
                add(lane.name, lambda checked=False, target=lane.id: self.move_clip(clip.id, target, clip.start),
                    unlocked and self.project.fits(lane.id, clip.start, clip.duration), moves)
        moves.setEnabled(bool(moves.actions()))
        if clip.kind == "video" and clip.has_audio:
            add("Tách âm thanh · Ctrl+Shift+D", self.extract_audio, unlocked)
        if clip.has_audio:
            add("Bật tiếng · Ctrl+M" if clip.muted else "Tắt tiếng · Ctrl+M", self.toggle_clip_mute, unlocked)
        if clip.kind in ("video", "image"):
            add("Xoay 90° · Ctrl+R", self.rotate_selected_clip, unlocked)
        if clip.kind == "text":
            add("Sửa văn bản…", lambda: self.edit_text(existing=True), unlocked)
        fade = menu.addMenu("Fade đầu/cuối")
        for edge, label in (("in", "Fade đầu…"), ("out", "Fade cuối…")):
            add(label, lambda checked=False, end=edge: self.edit_clip_fade(end), unlocked, fade)
        if clip.filters:
            tuning = menu.addMenu("Tinh chỉnh hiệu ứng")
            for key in clip.filters:
                add(self.effect.itemText(self.effect.findData(key)), lambda checked=False, name=key: self.open_visual_effect(name),
                    unlocked, tuning)
        if clip.path and Path(clip.path).is_file():
            add("Mở thư mục nguồn", lambda: QDesktopServices.openUrl(QUrl.fromLocalFile(str(Path(clip.path).parent))))
        menu.addSeparator()
        add("Xóa khép khoảng · Shift+Delete", self.delete_clip_and_close_gap, unlocked)
        add("Xóa mục · Delete", self.remove_clip, unlocked)
        return menu

    def toggle_clip_mute(self):
        clip = self.editable_clip()
        if clip is not None and clip.has_audio:
            self.snapshot()
            clip.muted = not clip.muted
            self.changed()

    def edit_chroma(self):
        clip = self.editable_clip()
        if clip is None or clip.kind not in ("image", "video"):
            return
        self.pause()
        current = clip.chroma or dict(color="#00ff00", threshold=.20, softness=.08)
        dialog = QDialog(self)
        dialog.setWindowTitle("Tách nền")
        dialog.setMinimumWidth(410)
        layout = QFormLayout(dialog)
        enabled = QCheckBox("Bật tách nền theo màu")
        enabled.setChecked(clip.chroma is not None)
        layout.addRow("Tách nền", enabled)
        color = QColor(current["color"])
        swatch = QPushButton("Bảng màu…")
        swatch.setAccessibleName("Màu cần xóa")
        code = QLabel(color.name().upper())

        def select_color(chosen):
            nonlocal color
            if chosen.isValid():
                color = chosen
                code.setText(color.name().upper())
                code.setStyleSheet(f"border-left: 14px solid {color.name()}; padding-left: 8px;")

        select_color(color)
        swatch.clicked.connect(lambda: select_color(QColorDialog.getColor(color, dialog)))
        colors = QHBoxLayout()
        colors.addWidget(code, 1)
        colors.addWidget(swatch)
        layout.addRow("Màu cần xóa", colors)
        palette = QGridLayout()
        for index, hex_color in enumerate(("#ffffff", "#e3e8f6", "#151821", "#c2a5fb", "#8068ef", "#53c9e7",
                                           "#64d1b4", "#d6ec71", "#ffcf75", "#fc9b80", "#ff7b9c", "#eaaeeb")):
            button = QPushButton()
            button.setAccessibleName(hex_color)
            button.setFixedSize(30, 30)
            button.setStyleSheet(f"background-color: {hex_color}; border-radius: 7px;")
            button.clicked.connect(lambda checked=False, value=hex_color: select_color(QColor(value)))
            palette.addWidget(button, index // 6, index % 6)
        layout.addRow("", palette)
        fields = {}
        for name, title in (("threshold", "Ngưỡng màu"), ("softness", "Mềm viền")):
            row = QHBoxLayout()
            slider = QSlider(Qt.Orientation.Horizontal)
            slider.setRange(0, 100)
            slider.setValue(round(current[name] * 100))
            field = fields[name] = QDoubleSpinBox()
            field.setRange(0, 1)
            field.setSingleStep(.01)
            field.setValue(current[name])
            slider.valueChanged.connect(lambda value, control=field: control.setValue(value / 100))
            field.valueChanged.connect(lambda value, control=slider: control.setValue(round(value * 100)))
            row.addWidget(slider, 1)
            row.addWidget(field)
            layout.addRow(title, row)
        layout.addRow(QLabel("Phù hợp nhất với phông xanh hoặc nền có màu đồng nhất."))
        buttons = QDialogButtonBox(QDialogButtonBox.StandardButton.Apply | QDialogButtonBox.StandardButton.Cancel)
        buttons.button(QDialogButtonBox.StandardButton.Apply).setText("Áp dụng")
        buttons.button(QDialogButtonBox.StandardButton.Apply).clicked.connect(dialog.accept)
        buttons.button(QDialogButtonBox.StandardButton.Cancel).setText("Hủy")
        buttons.rejected.connect(dialog.reject)
        layout.addRow(buttons)
        if dialog.exec() != QDialog.DialogCode.Accepted:
            return
        chosen = (dict(color=color.name(), **{key: field.value() for key, field in fields.items()})
                  if enabled.isChecked() else None)
        if chosen != clip.chroma:
            self.snapshot()
            clip.chroma = chosen
            self.changed()

    def set_quick_keyframe(self, key):
        clip = self.editable_clip()
        if clip is None or key not in clip.properties or not clip.start <= self.position <= clip.end:
            return
        self.pause()
        local = self.position - clip.start
        if any(round(frame["time"] * 1000) == local for frame in clip.keys.get(key, ())):
            return
        value = property_value(clip, key, local)
        self.snapshot()
        clip.set_key(key, local, value, "linear")
        self.changed()

    def neighbor_keyframes(self, clip):
        moments = {clip.start + round(frame["time"] * 1000)
                   for points in clip.keys.values() for frame in points}
        return (max((time for time in moments if time < self.position), default=None),
                min((time for time in moments if time > self.position), default=None))

    def timeline_layer_menu(self, track_id, point):
        self.select_track(track_id)
        track = self.track()
        if track is None:
            return
        menu = QMenu(self)
        menu.addAction("Đổi tên layer · F2", self.prompt_layer_name).setEnabled(not track.locked)
        menu.addAction("Chọn tất cả đối tượng trong layer", self.select_all_track_items)
        menu.addAction("Mở khóa" if track.locked else "Khóa · Ctrl+Shift+L", lambda: self.toggle_track("locked"))
        menu.addAction("Ẩn layer" if track.visible else "Hiện layer", lambda: self.toggle_track("visible"))
        menu.addAction("Bật tiếng" if track.muted else "Tắt tiếng layer", lambda: self.toggle_track("muted"))
        menu.addAction("Nhân đôi layer · Ctrl+D", self.duplicate_selected_layer).setEnabled(not track.locked)
        menu.addAction("Dán đối tượng tại đầu phát · Ctrl+V", self.paste_clip).setEnabled(not track.locked and self.clipboard_clip is not None)
        menu.addSeparator()
        menu.addAction("Thêm layer · Ctrl+L", self.add_track)
        menu.addAction("Xóa layer", self.remove_layer).setEnabled(not track.locked)
        menu.exec(point)

    def prompt_layer_name(self):
        track = self.track()
        if track is None or track.locked:
            return
        name, accepted = QInputDialog.getText(self, "Đổi tên layer", "Tên layer:", text=track.name)
        if accepted and name.strip() and name.strip() != track.name:
            self.layer_name.setText(name.strip()[:40])
            self.rename_layer()

    def rename_timeline_layer(self, track_id):
        self.select_track(track_id)
        self.prompt_layer_name()

    def rotate_selected_clip(self):
        clip = self.editable_clip()
        if clip is not None and clip.kind in ("video", "image"):
            local = min(max(0, self.position - clip.start), clip.duration)
            self.commit_inspector("rotation", (property_value(clip, "rotation", local) + 90) % 360)

    def duplicate_selected_layer(self):
        track = self.track()
        if track is None or track.locked:
            return
        self.pause()
        self.snapshot()
        names = {item.name for item in self.project.tracks}
        name = track.name + " (bản sao)"
        number = 2
        while name in names:
            name = f"{track.name} (bản sao {number})"
            number += 1
        duplicate = self.project.add_track(index=self.project.tracks.index(track))
        duplicate.name = name
        duplicate.gain, duplicate.visible, duplicate.muted = track.gain, track.visible, track.muted
        clones = {item.id: deepcopy(item) for item in self.project.clips if item.track == track.id}
        groups = {}
        for item in clones.values():
            item.id, item.track = new_id(), duplicate.id
            if item.link_group:
                if item.link_group not in groups:
                    groups[item.link_group] = new_id()
                item.link_group = groups[item.link_group]
        for item in clones.values():
            if item.waveform and item.waveform.audio_id in clones:
                item.waveform.audio_id = clones[item.waveform.audio_id].id
        for edge in list(self.project.transitions):
            if edge.incoming in clones and edge.outgoing in clones:
                copied = deepcopy(edge)
                copied.incoming, copied.outgoing = clones[edge.incoming].id, clones[edge.outgoing].id
                self.project.transitions.append(copied)
        self.project.clips.extend(clones.values())
        self.selected = clones[self.selected].id if self.selected in clones else ""
        self.selected_ids.clear()
        self.track_id = duplicate.id
        self.changed(seek=True)

    def edit_clip_fade(self, edge):
        clip = self.editable_clip()
        if clip is None:
            return
        limit = min(30., clip.duration / 1000)
        duration, accepted = QInputDialog.getDouble(self, "Fade đầu/cuối", "Thời lượng (giây)",
                                                    min(.35, limit), .001, limit, 3)
        if not accepted:
            return
        self.snapshot()
        if clip.has_audio:
            clip.audio_tuning["fade_" + edge] = duration
        if clip.kind != "audio":
            length = min(clip.duration, round(duration * 1000))
            start = 0 if edge == "in" else clip.duration - length
            clip.motions[:] = [motion for motion in clip.motions if motion.effect != "fade_" + edge]
            clip.motions.append(Motion("fade_" + edge, start, length))
        self.changed()

    def clip_duration_limit(self, clip):
        maximum = min((item.start - clip.start for item in self.project.clips if item.track == clip.track
                       and item.start > clip.start), default=MAX_TIME - clip.start)
        if clip.kind in ("audio", "video"):
            _, length, *_ = probe(Path(clip.path))
            maximum = min(maximum, max(1, int((length - clip.trim) / clip.speed)))
        return maximum

    def edit_clip_length(self):
        clip = self.editable_clip()
        if clip is None or self.project.transition_into(clip) or self.project.transition_from(clip):
            return
        try:
            limit = self.clip_duration_limit(clip)
        except (OSError, SubprocessError, ValueError) as error:
            self.status.setText(str(error))
            return
        seconds, accepted = QInputDialog.getDouble(self, "Độ dài mục", "Giây:", clip.duration / 1000, .001, limit / 1000, 3)
        if not accepted:
            return
        duration = min(limit, round(seconds * 1000))
        if duration == clip.duration:
            return
        self.pause()
        self.snapshot()
        if duration < clip.duration:
            tail = self.project.split(clip, clip.start + duration)
            self.project.clips.remove(tail)
        else:
            clip.duration = duration
        self.changed(seek=True)

    def delete_clip_and_close_gap(self):
        clip = self.editable_clip()
        if clip is None:
            return
        self.pause()
        before = self.project.previous_clip(clip)
        following = sorted((item for item in self.project.clips if item.track == clip.track and item.start > clip.start),
                           key=lambda item: item.start)
        gap = min(clip.duration, following[0].start - (before.end if before else clip.start)) if following else 0
        self.snapshot()
        self.project.discard_linked_transitions(clip)
        self.project.clips.remove(clip)
        for item in following:
            item.start -= max(0, gap)
        self.selected = ""
        self.changed(seek=True)
