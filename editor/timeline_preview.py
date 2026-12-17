from collections import OrderedDict
from time import monotonic
from copy import deepcopy

from PySide6.QtCore import QObject, Qt, QTimer, QUrl, Signal
from PySide6.QtMultimedia import QAudioOutput, QMediaPlayer, QVideoSink

from audio_preview import AudioPreviewCache
from timeline_project import property_value
from timeline_render import apply_filter, compose, load_image, source_video_frame, transition_gain, waveform_frame
from waveform_audio import SpectrumCache


class MediaNode(QObject):
    image_changed = Signal()
    error = Signal(str)

    def __init__(self, clip, parent):
        super().__init__(parent)
        self.clip = clip
        self.raw = None
        self.image = None
        self.effect = ""
        self.sound_signature = None
        self.sound_future = None
        self.sound = self.sound_audio = None
        self.sound_loaded = False
        self.sound_last_seek = 0.
        self.sound_wait = QTimer(self, interval=80)
        self.sound_wait.timeout.connect(self.prepare_sound)
        self.first_frame = None
        self.first_frame_wait = QTimer(self, interval=80)
        self.first_frame_wait.timeout.connect(self.finish_first_frame)
        self.target = clip.trim
        self.gain = 0
        self.playing = False
        self.loaded = False
        self.last_seek = 0.
        self.preroll = QTimer(self, singleShot=True, interval=450)
        self.preroll.timeout.connect(self.preroll_expired)
        self.player = QMediaPlayer(self)
        self.audio = QAudioOutput(self)
        self.player.setAudioOutput(self.audio)
        self.audio.setMuted(True)
        if clip.kind == "video":
            self.sink = QVideoSink(self)
            self.sink.videoFrameChanged.connect(self.on_frame)
            self.player.setVideoSink(self.sink)
        self.player.mediaStatusChanged.connect(self.on_status)
        self.player.errorOccurred.connect(lambda _, message: self.error.emit(message))
        self.player.setSource(QUrl.fromLocalFile(clip.path))

    def on_status(self, status):
        if status == QMediaPlayer.MediaStatus.LoadedMedia:
            self.loaded = True
            self.update(self.target, self.playing, self.gain, seek=True)

    def stop_preroll(self):
        if not self.playing:
            self.audio.setMuted(True)
            self.player.pause()

    def preroll_expired(self):
        self.stop_preroll()
        if not self.playing and self.raw is None and self.first_frame is None:
            self.first_frame_target = self.target
            self.first_frame = self.parent().audio_cache.executor.submit(source_video_frame, self.clip.path, self.target)
            self.first_frame_wait.start()

    def finish_first_frame(self):
        if not self.first_frame.done():
            return
        self.first_frame_wait.stop()
        job, self.first_frame = self.first_frame, None
        if self.raw is None and not self.playing and self.target != self.first_frame_target:
            self.preroll_expired()
            return
        if self.raw is None and not self.playing and job.exception() is None:
            image = job.result()
            if not image.isNull():
                self.raw = image
                self.refresh_filter()
                self.image_changed.emit()

    def on_frame(self, frame):
        if not frame.isValid():
            return
        if not self.playing and self.preroll.isActive():
            stamp = frame.startTime() // 1000
            if stamp >= 0 and abs(stamp - self.target) > 170:
                return
        image = frame.toImage()
        if image.isNull():
            return
        if not self.playing and self.preroll.isActive():
            self.preroll.stop()
            self.stop_preroll()
        self.raw = image
        self.refresh_filter()
        self.image_changed.emit()

    def refresh_filter(self):
        if self.raw is not None:
            self.effect = deepcopy(self.clip.visual_signature)
            self.image = apply_filter(self.clip, self.raw, not (self.clip.cover and self.clip.cover.track_id))

    def update_sound(self, seek):
        signature = (self.clip.trim, self.clip.duration, self.clip.speed, self.clip.audio_effects, self.clip.audio_tuning)
        if not self.clip.has_audio or not self.clip.processed_audio:
            if self.sound_signature is not None:
                self.clear_sound()
                self.sound_signature = None
            return
        if signature != self.sound_signature:
            self.clear_sound()
            self.sound_signature = deepcopy(signature)
            try:
                self.sound_future = self.parent().audio_cache.request(self.clip)
                self.sound_wait.start()
            except OSError as error:
                self.error.emit(str(error))
        if not self.sound_loaded:
            return
        desired = round((self.target - self.clip.trim) / self.clip.speed)
        if seek or (self.playing and abs(self.sound.position() - desired) > 220
                    and monotonic() - self.sound_last_seek > .45):
            self.sound_last_seek = monotonic()
            self.sound.setPosition(desired)
        self.sound_audio.setVolume(min(1, self.gain))
        self.sound_audio.setMuted(not self.playing or self.gain == 0)
        if self.playing and self.sound.playbackState() != QMediaPlayer.PlaybackState.PlayingState:
            self.sound.play()
        elif not self.playing and self.sound.playbackState() == QMediaPlayer.PlaybackState.PlayingState:
            self.sound.pause()

    def prepare_sound(self):
        if not self.sound_future.done():
            return
        self.sound_wait.stop()
        try:
            path = self.sound_future.result()
        except Exception as error:
            self.error.emit(str(error))
            return
        self.sound = QMediaPlayer(self)
        self.sound_audio = QAudioOutput(self)
        self.sound_audio.setMuted(True)
        self.sound.setAudioOutput(self.sound_audio)
        self.sound.mediaStatusChanged.connect(self.on_sound_status)
        self.sound.errorOccurred.connect(lambda _, message: self.error.emit(message))
        self.sound.setSource(QUrl.fromLocalFile(str(path)))

    def on_sound_status(self, status):
        if status == QMediaPlayer.MediaStatus.LoadedMedia:
            self.sound_loaded = True
            self.update_sound(seek=True)

    def clear_sound(self):
        self.sound_wait.stop()
        if self.sound is not None:
            self.sound.blockSignals(True)
            self.sound_audio.setMuted(True)
            self.sound.stop()
            self.sound.setSource(QUrl())
            self.sound.deleteLater()
            self.sound_audio.deleteLater()
        self.sound = self.sound_audio = None
        self.sound_loaded = False
        self.sound_future = None

    def update(self, target, playing, gain, seek=False):
        previously_playing = self.playing
        self.target, self.gain, self.playing = target, gain, playing
        self.update_sound(seek)
        if not self.loaded:
            return
        if self.player.playbackRate() != self.clip.speed:
            self.player.setPlaybackRate(self.clip.speed)
        self.audio.setVolume(min(1, gain))
        self.audio.setMuted(not playing or gain == 0 or self.clip.processed_audio)
        if seek or (playing and abs(self.player.position() - target) > 240 and monotonic() - self.last_seek > .4):
            self.last_seek = monotonic()
            self.player.setPosition(target)
            if not playing and self.clip.kind == "video":
                self.preroll.start()
                self.player.play()
        if playing:
            self.preroll.stop()
            if self.player.playbackState() != QMediaPlayer.PlaybackState.PlayingState:
                self.player.play()
        elif previously_playing and not self.preroll.isActive():
            self.player.pause()
        if self.effect != self.clip.visual_signature:
            self.refresh_filter()

    def stop(self):
        self.player.blockSignals(True)
        if self.clip.kind == "video":
            self.sink.blockSignals(True)
        self.clear_sound()
        self.preroll.stop()
        self.first_frame_wait.stop()
        if self.first_frame is not None:
            self.first_frame.cancel()
        self.audio.setMuted(True)
        self.player.stop()
        self.player.setSource(QUrl())
        self.deleteLater()


class TimelinePreview(QObject):
    image_changed = Signal(object)
    error = Signal(str)
    spectrum_ready = Signal()

    def __init__(self, project, parent=None):
        super().__init__(parent)
        self.project = project
        factor = min(1., 960 / max(project.width, project.height))
        self.size = max(2, round(project.width * factor)), max(2, round(project.height * factor))
        self.nodes, self.stills = {}, {}
        self.audio_cache = AudioPreviewCache()
        self.spectrum_cache = SpectrumCache(self.spectrum_ready.emit)
        self.spectrum_ready.connect(self.schedule_draw, Qt.ConnectionType.QueuedConnection)
        self.position = 0
        self.playing = False
        self.filtered_stills = OrderedDict()
        self.filtered_still_jobs = {}
        self.still_timer = QTimer(self, interval=30)
        self.still_timer.timeout.connect(self.poll_filtered_stills)
        self.draw_pending = False

    def draw(self):
        self.draw_pending = False
        self.image_changed.emit(compose(self.project, self.position, self.frame_at, self.size))

    def schedule_draw(self):
        if not self.draw_pending:
            self.draw_pending = True
            QTimer.singleShot(0, self, self.draw)

    def frame_at(self, clip, local):
        if clip.waveform is not None:
            return waveform_frame(self.project, clip, self.position, self.spectrum_cache)
        if clip.kind == "image":
            record = self.stills.get(clip.id)
            if record is None or record[0] != clip.visual_signature:
                picture = load_image(clip.path)
                if picture.isNull():
                    self.error.emit(f"Không đọc được ảnh {clip.path}")
                record = deepcopy(clip.visual_signature), apply_filter(clip, picture)
                self.stills[clip.id] = record
            return record[1]
        cover_active = clip.cover is None or clip.cover.active_at(self.project, self.position)
        if not self.playing and (clip.filters or self.project.color_settings != (0., 1., 1.)):
            key = clip.path, clip.source_position(local)
            if key in self.filtered_stills:
                self.filtered_stills.move_to_end(key)
                image = self.filtered_stills[key]
                if not image.isNull():
                    return apply_filter(clip, image, cover_active)
        node = self.nodes.get(clip.id)
        if node is not None and node.raw is not None and clip.cover and clip.cover.track_id and cover_active:
            if getattr(node, "timed_cover_key", None) != (node.raw.cacheKey(), clip.visual_signature):
                node.timed_cover_image = apply_filter(clip, node.raw, True)
                node.timed_cover_key = (node.raw.cacheKey(), deepcopy(clip.visual_signature))
            return node.timed_cover_image
        return node.image if node is not None else None

    def request_filtered_still(self, clip, local):
        key = clip.path, clip.source_position(local)
        if key in self.filtered_stills or key in self.filtered_still_jobs:
            return
        for other, future in list(self.filtered_still_jobs.items()):
            if other[0] == clip.path and future.cancel():
                self.filtered_still_jobs.pop(other)
        if len(self.filtered_still_jobs) >= 8:
            return
        self.filtered_still_jobs[key] = self.audio_cache.executor.submit(source_video_frame, *key)
        if not self.still_timer.isActive():
            self.still_timer.start()

    def poll_filtered_stills(self):
        changed = False
        for key, future in tuple(self.filtered_still_jobs.items()):
            if not future.done():
                continue
            self.filtered_still_jobs.pop(key)
            if not future.cancelled() and future.exception() is None:
                self.filtered_stills[key] = future.result()
                if len(self.filtered_stills) > 8:
                    self.filtered_stills.popitem(last=False)
                changed = True
        if not self.filtered_still_jobs:
            self.still_timer.stop()
        if changed and not self.playing:
            self.schedule_draw()

    def render_at(self, position, playing=False, seek=False):
        self.position = min(position, max(0, self.project.duration - 1))
        self.playing = playing
        active = [(track, clip) for track, clips, _ in self.project.presentation_tracks(self.position) for clip in clips]
        active_ids = {clip.id for _, clip in active}
        for removed in self.nodes.keys() - active_ids:
            self.nodes.pop(removed).stop()
        for removed in self.stills.keys() - active_ids:
            del self.stills[removed]
        for track, clip in active:
            if clip.kind in ("image", "text"):
                continue
            node = self.nodes.get(clip.id)
            if node is None:
                node = MediaNode(clip, self)
                node.image_changed.connect(self.schedule_draw)
                node.error.connect(self.error)
                self.nodes[clip.id] = node
            else:
                node.clip = clip
            local = min(clip.duration - 1, max(0, self.position - clip.start))
            if (not playing and track.visible and clip.kind == "video"
                    and (clip.filters or self.project.color_settings != (0., 1., 1.))):
                self.request_filtered_still(clip, local)
            inside = clip.start <= self.position < clip.end
            gain = property_value(clip, "volume", local) * track.gain if clip.has_audio and not clip.muted and not track.muted and inside else 0
            node.update(clip.source_position(local), playing and inside,
                        gain * transition_gain(self.project, clip, local), seek)
        self.schedule_draw()

    def close(self):
        for node in self.nodes.values():
            node.stop()
        self.nodes.clear()
        self.stills.clear()
        self.still_timer.stop()
        for future in self.filtered_still_jobs.values():
            future.cancel()
        self.filtered_still_jobs.clear()
        self.filtered_stills.clear()

    def shutdown(self):
        self.close()
        self.audio_cache.close()
        self.spectrum_cache.close()
