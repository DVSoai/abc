from time import monotonic

from PySide6.QtCore import Qt, QTimer, QUrl
from PySide6.QtGui import QDesktopServices
from PySide6.QtWidgets import QDialog, QFrame, QHBoxLayout, QLabel, QPlainTextEdit, QProgressBar, QPushButton, QVBoxLayout


class ExportProgress(QDialog):
    def __init__(self, parent, path, settings, cancel):
        super().__init__(parent)
        self.path, self.cancel = path, cancel
        self.finished_export = False
        self.started = monotonic()
        self.setWindowTitle("Xuất video")
        self.setWindowModality(Qt.WindowModality.WindowModal)
        self.setObjectName("videoExportProgress")
        self.resize(660, 648)
        self.setStyleSheet("""
            QDialog#videoExportProgress { background: #171b23; }
            QFrame#exportPanel { background: #1b202b; border: 1px solid #333d50; border-radius: 12px; }
            QFrame#exportPanel QLabel { background: transparent; }
            QPlainTextEdit { background: #151a23; border: 1px solid #333d50; border-radius: 9px; padding: 8px; }
            QProgressBar { background: #252c37; border: 0; border-radius: 6px; }
            QProgressBar::chunk { border-radius: 6px; background: qlineargradient(x1:0,y1:0,x2:1,y2:0,
                stop:0 #9679ef, stop:1 #59d3c1); }
        """)
        layout = QVBoxLayout(self)
        layout.setContentsMargins(18, 18, 18, 15)
        layout.setSpacing(12)
        banner = QFrame()
        banner.setObjectName("exportPanel")
        banner_layout = QVBoxLayout(banner)
        banner_layout.addWidget(QLabel("XUẤT VIDEO"))
        header = QHBoxLayout()
        self.heading = QLabel("Đang xuất video")
        self.heading.setStyleSheet("font-size: 23px; font-weight: 700;")
        self.percent = QLabel("0%")
        self.percent.setStyleSheet("font-size: 24px; font-weight: 700; color: #c0afff;")
        header.addWidget(self.heading, 1)
        header.addWidget(self.percent)
        banner_layout.addLayout(header)
        self.detail = QLabel("Đang chuẩn bị dự án.")
        self.detail.setWordWrap(True)
        banner_layout.addWidget(self.detail)
        layout.addWidget(banner)
        stages = QHBoxLayout()
        self.stages = [QLabel(name) for name in ("Chuẩn bị\nLayer · media · âm thanh", "Kết xuất\nKhung hình · hiệu ứng",
                                                "Hoàn tất\nĐóng gói tệp video")]
        for label in self.stages:
            label.setWordWrap(True)
            stages.addWidget(label, 1)
        layout.addLayout(stages)
        timing = QHBoxLayout()
        self.progress = QProgressBar()
        self.progress.setTextVisible(False)
        self.progress.setFixedHeight(12)
        self.elapsed = QLabel("00:00")
        timing.addWidget(self.progress, 1)
        timing.addWidget(self.elapsed)
        layout.addLayout(timing)
        summary_panel = QFrame()
        summary_panel.setObjectName("exportPanel")
        summary_layout = QVBoxLayout(summary_panel)
        summary = QLabel(f"THIẾT LẬP XUẤT\n{settings}\n\nLƯU TẠI\n{path}")
        summary.setTextFormat(Qt.TextFormat.PlainText)
        summary.setWordWrap(True)
        summary_layout.addWidget(summary)
        layout.addWidget(summary_panel)
        layout.addWidget(QLabel("NHẬT KÝ QUY TRÌNH"))
        self.log = QPlainTextEdit()
        self.log.setReadOnly(True)
        layout.addWidget(self.log, 1)
        actions = QHBoxLayout()
        actions.addStretch()
        self.location = QPushButton("Mở vị trí tệp")
        self.location.clicked.connect(lambda: QDesktopServices.openUrl(QUrl.fromLocalFile(str(path.parent))))
        self.location.hide()
        actions.addWidget(self.location)
        self.action = QPushButton("Hủy xuất")
        self.action.clicked.connect(self.reject)
        actions.addWidget(self.action)
        layout.addLayout(actions)
        self.timer = QTimer(self, interval=250)
        self.timer.timeout.connect(self.tick)
        self.timer.start()
        self.update_state(0, 0)

    def tick(self):
        minutes, seconds = divmod(int(monotonic() - self.started), 60)
        self.elapsed.setText(f"{minutes:02}:{seconds:02}")

    def update_state(self, stage, percentage, message=""):
        if self.finished_export:
            return
        percentage = max(self.progress.value(), percentage)
        self.progress.setValue(percentage)
        self.percent.setText(f"{percentage}%")
        for index, label in enumerate(self.stages):
            border = "#4a9b8f" if index < stage else "#a48cff" if index == stage else "#364357"
            label.setStyleSheet(f"border: 1px solid {border}; border-radius: 9px; padding: 9px;")
        if message:
            self.detail.setText(message)
            self.log.appendPlainText(f"[{self.elapsed.text()}] {message}")

    def complete(self, error):
        self.timer.stop()
        self.tick()
        if error:
            self.update_state(2, self.progress.value(), str(error))
            self.heading.setText("Đã hủy xuất" if self.cancel.is_set() else "Xuất video thất bại")
        else:
            self.update_state(3, 100, "Video đã xuất xong và sẵn sàng sử dụng.")
            self.heading.setText("Đã xuất video")
            self.location.show()
        self.finished_export = True
        self.action.setEnabled(True)
        self.action.setText("Đóng")

    def reject(self):
        if self.finished_export:
            super().reject()
        else:
            self.cancel.set()
            self.action.setEnabled(False)
            self.detail.setText("Đang dừng tác vụ xuất…")
