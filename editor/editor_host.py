from threading import Thread
import sys

from PySide6.QtCore import QObject, Qt, QTimer, Signal, Slot
from PySide6.QtGui import QWindow
from PySide6.QtWidgets import QApplication, QFrame, QScrollArea


class EditorHost(QObject):
    """Keep the Qt surface and its dialogs connected to the WinForms workspace."""

    command = Signal(str)

    def __init__(self, editor, handle):
        super().__init__()
        self.editor = editor
        self.active = False
        self.opened_once = False
        self.parent_window = QWindow.fromWinId(handle)
        if self.parent_window is None:
            raise RuntimeError("Không thể kết nối Edit Video với cửa sổ chính.")
        self.surface = QScrollArea()
        self.editor.host = self
        self.editor.set_embedded_layout()
        self.surface.setWindowFlag(Qt.WindowType.FramelessWindowHint)
        self.surface.setFrameShape(QFrame.Shape.NoFrame)
        self.surface.setWidgetResizable(True)
        self.surface.setWidget(editor)
        self.surface.winId()
        window = self.surface.windowHandle()
        window.setParent(self.parent_window)
        window.setPosition(0, 0)
        self.surface.resize(1, 1)
        self.command.connect(self.apply, Qt.ConnectionType.QueuedConnection)
        Thread(target=self.receive, daemon=True).start()
        self.notify("ready")

    @staticmethod
    def notify(message):
        print(message, flush=True)

    def receive(self):
        for line in sys.stdin:
            self.command.emit(line.strip())
        self.command.emit("shutdown")

    @Slot(str)
    def apply(self, line):
        words = line.split()
        if not words:
            return
        if words[0] == "view" and len(words) == 4:
            active = words[3] == "1"
            if not active:
                if self.active:
                    self.editor.pause()
                    self.editor.preview.close()
                    self.surface.hide()
                self.active = False
                return
            self.surface.resize(max(1, int(words[1])), max(1, int(words[2])))
            if not self.active:
                self.active = True
                self.surface.show()
                if not self.opened_once:
                    self.opened_once = True
                    if self.editor.project.clips:
                        QTimer.singleShot(0, self.editor.fit_embedded_workspace)
                self.editor.preview.render_at(self.editor.position, seek=True)
        elif words[0] == "close":
            dialog = QApplication.activeModalWidget()
            if dialog is not None or not self.editor.close():
                self.notify("close-cancelled")
        elif words[0] == "shutdown":
            self.editor.preview.shutdown()
            QApplication.quit()

    def finish(self):
        self.surface.hide()
        QApplication.quit()
