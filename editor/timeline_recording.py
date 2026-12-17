from collections import deque
from os import environ
from pathlib import Path
from tempfile import NamedTemporaryFile
from uuid import uuid4
import wave

import numpy as np
from PySide6.QtCore import QRectF, QSettings, Qt, QTimer
from PySide6.QtGui import QColor, QIcon, QPainter
from PySide6.QtMultimedia import QAudioFormat, QAudioSource, QMediaDevices, QtAudio
from PySide6.QtWidgets import (
    QComboBox, QDialog, QFileDialog, QHBoxLayout, QLabel, QLineEdit, QProgressBar, QPushButton, QVBoxLayout, QWidget,
)

SAMPLE_FORMATS = {
    QAudioFormat.SampleFormat.UInt8: "u1",
    QAudioFormat.SampleFormat.Int16: "<i2",
    QAudioFormat.SampleFormat.Int32: "<i4",
    QAudioFormat.SampleFormat.Float: "<f4",
}


class WaveCapture:
    def __init__(self, target, channels, rate, sample_format=QAudioFormat.SampleFormat.Int16):
        self.target = target
        self.channels = channels
        self.sample_dtype = np.dtype(SAMPLE_FORMATS[sample_format])
        with NamedTemporaryFile(dir=target.parent, suffix=".partial", delete=False) as file:
            self.temp = Path(file.name)
        try:
            self.file = wave.open(str(self.temp), "wb")
            self.file.setnchannels(1)
            self.file.setsampwidth(2)
            self.file.setframerate(rate)
        except BaseException:
            if hasattr(self, "file"):
                self.file.close()
            self.temp.unlink(missing_ok=True)
            raise
        self.frame_width = channels * self.sample_dtype.itemsize
        self.rate = rate
        self.remaining = b""
        self.frames = 0

    def append(self, block):
        data = self.remaining + block
        end = len(data) - len(data) % self.frame_width
        self.remaining = data[end:]
        if not end:
            return 0
        samples = np.frombuffer(data[:end], self.sample_dtype).reshape(-1, self.channels)
        if self.channels == 1 and self.sample_dtype == np.dtype("<i2"):
            mono = samples[:, 0]
        else:
            mono = samples.mean(axis=1, dtype=np.float64)
            if self.sample_dtype.kind == "u":
                mono = (mono - 128) * 256
            elif self.sample_dtype.kind == "f":
                mono = np.nan_to_num(np.clip(mono, -1, 1)) * 32767
            elif self.sample_dtype.itemsize == 4:
                mono /= 65536
            mono = np.clip(mono, -32768, 32767).astype("<i2")
        self.file.writeframesraw(mono.tobytes())
        self.frames += end // self.frame_width
        return min(100, round(np.max(np.abs(mono.astype(np.int32))) * 100 / 32768))

    def finish(self):
        try:
            self.file.close()
            if not self.frames:
                raise RuntimeError("Không nhận được âm thanh từ micro.")
            self.temp.rename(self.target)
            return self.target
        finally:
            self.temp.unlink(missing_ok=True)

    def discard(self):
        try:
            self.file.close()
        finally:
            self.temp.unlink(missing_ok=True)


def recording_format(device):
    preferred = device.preferredFormat()
    if preferred.isValid() and preferred.sampleFormat() in SAMPLE_FORMATS and device.isFormatSupported(preferred):
        return preferred
    for sample_rate, channels in dict.fromkeys((
        (preferred.sampleRate(), preferred.channelCount()), (48000, 1), (44100, 1),
        (48000, 2), (44100, 2), (16000, 1),
    )):
        if not 1 <= channels <= 2 or not sample_rate:
            continue
        config = QAudioFormat()
        config.setSampleRate(sample_rate)
        config.setChannelCount(channels)
        config.setSampleFormat(QAudioFormat.SampleFormat.Int16)
        if device.isFormatSupported(config):
            return config
    raise RuntimeError("Micro này không có chế độ PCM 16-bit tương thích.")


class RecordingWaveform(QWidget):
    def __init__(self):
        super().__init__()
        self.levels = deque([0] * 42, maxlen=42)
        self.setFixedHeight(62)
        self.setAccessibleName("Dạng sóng thu âm")

    def paintEvent(self, event):
        painter = QPainter(self)
        painter.fillRect(self.rect(), QColor("#12151e"))
        painter.setRenderHint(QPainter.RenderHint.Antialiasing)
        painter.setPen(Qt.PenStyle.NoPen)
        painter.setBrush(QColor("#b196ff"))
        step = (self.width() - 14) / len(self.levels)
        for index, level in enumerate(self.levels):
            height = 12 + level * 0.4
            painter.drawRoundedRect(QRectF(7 + index * step, (self.height() - height) / 2,
                                           step * 0.62, height), 3, 3)


class RecordingDialog(QDialog):
    def __init__(self, parent, directory):
        super().__init__(parent)
        self.setWindowTitle("Thu âm vào timeline")
        self.setWindowIcon(QIcon(str(Path(__file__).resolve().parents[1] / "assets" / "workspace-brand.png")))
        self.setMinimumWidth(500)
        self.resize(500, 423)
        self.setObjectName("timelineRecording")
        self.setStyleSheet("""
            QDialog#timelineRecording { background: #151922; }
            QDialog#timelineRecording QLabel { background: transparent; }
            QLabel#recordTitle { font-size: 16px; font-weight: 700; }
            QLabel#recordHint, QLabel#recordStatus { color: #a1aec2; }
            QLabel#recordClock { color: #e4daff; font-size: 22px; font-weight: 700; }
            QProgressBar#recordMeter { background: #262b37; border: 0; border-radius: 4px; }
            QProgressBar#recordMeter::chunk { background: #b196ff; border-radius: 4px; }
            QPushButton#recordAction:enabled { background: #a5b7e1; color: #141c31; font-weight: 700; }
        """)
        self.settings = QSettings("Rinachi Studio-clone", "Edit Video")
        app_data = environ.get("LOCALAPPDATA")
        default_dir = Path(app_data) / "Rinachi Studio-clone" / "Recordings" if app_data else directory
        output_folder = self.settings.value("recording_folder", str(default_dir), type=str)
        self.path = None
        self.capture = self.source = self.stream = None
        root = QVBoxLayout(self)
        root.setContentsMargins(18, 16, 18, 16)
        root.setSpacing(10)
        title = QLabel("Thu âm trực tiếp lên layer đang chọn", objectName="recordTitle")
        root.addWidget(title)
        hint = QLabel("Chọn micro rồi ghi âm. WAV sẽ được lưu cục bộ và thêm tại đầu phát vào layer hiện tại.",
                      objectName="recordHint")
        hint.setWordWrap(True)
        root.addWidget(hint)
        self.devices = QMediaDevices.audioInputs()
        self.input = QComboBox()
        self.input.setAccessibleName("Micro thu âm")
        self.input.setMinimumHeight(34)
        default = QMediaDevices.defaultAudioInput().id()
        for index, device in enumerate(self.devices):
            self.input.addItem(device.description())
            if device.id() == default:
                self.input.setCurrentIndex(index)
        root.addWidget(self.input)
        output = QHBoxLayout()
        self.folder = QLineEdit(output_folder)
        self.folder.setAccessibleName("Thư mục lưu bản thu WAV")
        self.folder.setMinimumHeight(34)
        output.addWidget(self.folder, 1)
        self.browse = QPushButton("Chọn nơi lưu…")
        self.browse.setMinimumHeight(34)
        self.browse.clicked.connect(self.browse_folder)
        output.addWidget(self.browse)
        root.addLayout(output)
        self.waveform = RecordingWaveform()
        root.addWidget(self.waveform)
        self.clock = QLabel("00:00.0", alignment=Qt.AlignmentFlag.AlignCenter, objectName="recordClock")
        self.clock.setMinimumHeight(30)
        root.addWidget(self.clock)
        self.level_label = QLabel("Mức âm thanh · 0%")
        root.addWidget(self.level_label)
        self.level = QProgressBar(objectName="recordMeter")
        self.level.setRange(0, 100)
        self.level.setValue(0)
        self.level.setTextVisible(False)
        self.level.setFixedHeight(18)
        root.addWidget(self.level)
        self.status = QLabel("Đang sẵn sàng" if self.devices else "Windows chưa có micro khả dụng.",
                             objectName="recordStatus")
        self.status.setWordWrap(True)
        root.addWidget(self.status)
        buttons = QHBoxLayout()
        self.record = QPushButton("●  Bắt đầu ghi", objectName="recordAction")
        self.record.setMinimumHeight(33)
        self.record.setEnabled(bool(self.devices))
        self.record.clicked.connect(self.toggle)
        buttons.addWidget(self.record)
        buttons.addStretch(1)
        cancel = QPushButton("Hủy")
        cancel.setMinimumHeight(33)
        cancel.clicked.connect(self.reject)
        buttons.addWidget(cancel)
        root.addLayout(buttons)
        self.timer = QTimer(self, interval=40)
        self.timer.timeout.connect(self.poll)

    def browse_folder(self):
        folder = QFileDialog.getExistingDirectory(self, "Chọn nơi lưu bản thu", self.folder.text())
        if folder:
            self.folder.setText(folder)

    def toggle(self):
        if self.source is not None:
            self.finish()
            return
        try:
            if self.input.currentIndex() < 0:
                raise RuntimeError("Windows chưa có micro khả dụng.")
            device = self.devices[self.input.currentIndex()]
            config = recording_format(device)
            folder_text = self.folder.text().strip()
            if not folder_text:
                raise ValueError("Hãy chọn thư mục lưu bản thu WAV.")
            directory = Path(folder_text).expanduser().resolve()
            directory.mkdir(parents=True, exist_ok=True)
            target = directory / f"Thu-am-{uuid4().hex}.wav"
            self.capture = WaveCapture(target, config.channelCount(), config.sampleRate(), config.sampleFormat())
            self.source = QAudioSource(device, config, self)
            self.stream = self.source.start()
            if self.stream is None or self.source.error() != QtAudio.Error.NoError:
                raise RuntimeError("Không mở được micro. Kiểm tra thiết bị và quyền micro của Windows.")
        except (OSError, ValueError, RuntimeError, wave.Error) as error:
            self.abort()
            self.status.setText(str(error))
            return
        self.settings.setValue("recording_folder", str(directory))
        for control in (self.input, self.folder, self.browse):
            control.setEnabled(False)
        self.record.setText("■  Dừng & thêm")
        self.status.setText("Đang ghi âm… nhấn Dừng & thêm để đưa bản thu vào timeline.")
        self.timer.start()

    def poll(self):
        try:
            if self.source.error() not in (QtAudio.Error.NoError, QtAudio.Error.UnderrunError):
                raise RuntimeError("Micro ngừng nhận âm thanh.")
            self.drain()
        except (OSError, RuntimeError, wave.Error) as error:
            self.abort()
            self.status.setText(str(error))

    def drain(self):
        level = self.capture.append(bytes(self.stream.readAll()))
        self.waveform.levels.append(level)
        self.waveform.update()
        self.level.setValue(level)
        self.level_label.setText(f"Mức âm thanh · {level}%")
        tenths = self.capture.frames * 10 // self.capture.rate
        self.clock.setText(f"{tenths // 600:02}:{tenths // 10 % 60:02}.{tenths % 10}")

    def stop_device(self):
        self.timer.stop()
        if self.source is not None:
            self.source.stop()
            self.source.deleteLater()
        self.source = self.stream = None
        for control in (self.input, self.folder, self.browse):
            control.setEnabled(True)
        self.record.setText("●  Ghi tiếp")

    def finish(self):
        try:
            if self.source.error() not in (QtAudio.Error.NoError, QtAudio.Error.UnderrunError):
                raise RuntimeError("Micro ngừng nhận âm thanh.")
            self.drain()
            self.stop_device()
            if self.capture.frames * 10 < self.capture.rate:
                raise RuntimeError("Bản thu quá ngắn hoặc không có tín hiệu. Hãy ghi lại.")
            self.path = self.capture.finish()
            self.capture = None
        except (OSError, RuntimeError, wave.Error) as error:
            self.abort()
            self.status.setText(str(error))
            return
        self.accept()

    def abort(self):
        self.stop_device()
        if self.capture:
            try:
                self.capture.discard()
            except (OSError, wave.Error):
                pass
            self.capture = None
        self.waveform.levels.extend([0] * self.waveform.levels.maxlen)
        self.waveform.update()
        self.clock.setText("00:00.0")
        self.level.setValue(0)
        self.level_label.setText("Mức âm thanh · 0%")

    def reject(self):
        self.abort()
        super().reject()
