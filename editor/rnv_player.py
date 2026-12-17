"""Play virtual episodes using one global seek bar, without transcoding."""
import os
os.environ["QT_MEDIA_BACKEND"] = "ffmpeg"

from PySide6.QtCore import Qt, QUrl, QTimer
from PySide6.QtGui import QShortcut
from PySide6.QtWidgets import QApplication, QWidget, QVBoxLayout, QHBoxLayout, QPushButton, QLabel, QSlider
from PySide6.QtMultimedia import QMediaPlayer, QAudioOutput
from PySide6.QtMultimediaWidgets import QVideoWidget
from rnv import source_at, verify


def clock(ms):
    return f"{ms//3600000:02}:{ms//60000%60:02}:{ms//1000%60:02}"


class Player(QWidget):
    def __init__(self, data):
        super().__init__()
        self.data = data
        self.total = round(data["duration"] * 1000)
        self.scale = max(1, (self.total + 1999999999) // 2000000000)
        self.index = -1
        self.pending = None
        self.running = True
        self.position = 0
        self.video = QVideoWidget()
        self.audio = QAudioOutput(self)
        self.player = QMediaPlayer(self)
        self.player.setAudioOutput(self.audio)
        self.player.setVideoOutput(self.video)
        self.freeze = None
        self.video.videoSink().videoFrameChanged.connect(self.frame_ready)
        self.slider = QSlider(Qt.Horizontal)
        self.slider.setRange(0, self.total // self.scale)
        self.slider.sliderReleased.connect(lambda: self.seek(self.slider.value() * self.scale))
        self.slider.actionTriggered.connect(self.step)
        self.label = QLabel()
        self.toggle = QPushButton("Tạm dừng")
        self.toggle.clicked.connect(self.pause_resume)
        QShortcut("Space", self, activated=self.pause_resume)
        bar = QHBoxLayout()
        bar.addWidget(self.toggle)
        for offset, text in ((-10000, "−10 s"), (10000, "+10 s")):
            button = QPushButton(text)
            button.clicked.connect(lambda _, n=offset: self.seek(self.position + n))
            bar.addWidget(button)
        bar.addWidget(self.label, 1)
        layout = QVBoxLayout(self)
        layout.addWidget(self.video, 1)
        layout.addWidget(self.slider)
        layout.addLayout(bar)
        self.player.mediaStatusChanged.connect(self.status)
        self.player.positionChanged.connect(self.tick)
        self.player.errorOccurred.connect(lambda _, message: self.fail(message))
        self.resize(880, 540)
        self.setStyleSheet("QWidget{background:#181e27;color:#edf3ff} QPushButton{background:#304055;border-radius:6px;padding:8px}")
        self.seek(0)

    def fail(self, message):
        self.unfreeze()
        self.running = False
        self.pending = None
        self.index = -1
        self.player.stop()
        self.toggle.setText("Thử lại")
        self.label.setText(message)

    def step(self, action):
        if not self.slider.isSliderDown() and action != QSlider.SliderAction.SliderMove.value:
            self.seek(self.slider.sliderPosition() * self.scale)

    def pause_resume(self):
        self.unfreeze()
        self.running = not self.running
        self.toggle.setText("Tạm dừng" if self.running else "Phát")
        if not self.running:
            self.player.pause()
        elif self.position >= self.total or self.index < 0:
            self.seek(0)
        elif self.pending is None:
            self.player.play()

    def seek(self, ms):
        self.unfreeze()
        ms = max(0, min(self.total - 1, ms))
        index, local = source_at(self.data, ms / 1000)
        if index != self.index:
            try:
                path = verify(self.data["sources"][index])
            except (OSError, ValueError) as e:
                self.fail(str(e))
                return
            self.pending = None
            self.player.stop()
            self.pending = round(local * 1000)
            self.index = index
            url = QUrl.fromLocalFile(str(path))
            if self.player.source() != url:
                self.player.setSource(url)
                return
        self.pending = round(local * 1000)
        if self.player.mediaStatus() != QMediaPlayer.LoadingMedia:
            self.apply_seek()

    def apply_seek(self):
        target, self.pending = self.pending, None
        if not self.running:
            self.was_muted = self.audio.isMuted()
            self.freeze = target
            self.audio.setMuted(True)
        if not self.running and self.player.playbackState() == QMediaPlayer.PausedState:
            self.player.setPosition(target)
            self.unfreeze()
            self.tick(target)
            return
        self.player.play()
        self.player.setPosition(target)
        self.tick(target)

    def frame_ready(self, frame):
        if self.freeze is not None and frame.isValid() and (frame.startTime() < 0 or frame.startTime() // 1000 >= self.freeze - 60):
            QTimer.singleShot(0, self.freeze_now)

    def freeze_now(self):
        if self.freeze is not None and not self.running:
            target = self.freeze
            self.player.pause()
            self.unfreeze()
            self.player.setPosition(target)
            self.tick(target)

    def unfreeze(self):
        if self.freeze is not None:
            self.freeze = None
            self.audio.setMuted(self.was_muted)

    def loaded(self):
        if self.pending is not None and self.player.mediaStatus() == QMediaPlayer.LoadedMedia:
            self.apply_seek()

    def status(self, state):
        if state == QMediaPlayer.LoadedMedia and self.pending is not None:
            QTimer.singleShot(0, self.loaded)
        elif state == QMediaPlayer.EndOfMedia and self.freeze is not None:
            self.freeze_now()
        elif state == QMediaPlayer.EndOfMedia and self.running and self.pending is None:
            if self.index + 1 < len(self.data["sources"]):
                import math
                self.seek(math.ceil(self.data["starts"][self.index+1] * 1000))
            else:
                self.position = self.total
                self.running = False
                self.toggle.setText("Phát lại")

    def tick(self, ms):
        if self.index < 0 or self.pending is not None:
            return
        self.position = min(self.total, round(self.data["starts"][self.index] * 1000) + ms)
        if not self.slider.isSliderDown():
            self.slider.setValue(self.position // self.scale)
        self.label.setText(f"Tập {self.index+1}/{len(self.data['sources'])}    {clock(self.position)} / {clock(self.total)}")

    def closeEvent(self, event):
        self.running = False
        self.player.stop()
        super().closeEvent(event)


def show(path, data):
    app = QApplication([])
    window = Player(data)
    window.setWindowTitle(path.stem + " · Ghép ảo")
    window.show()
    app.exec()
