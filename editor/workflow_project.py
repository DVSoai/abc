"""Create a clone Edit Video project from workflow artifacts."""
from pathlib import Path
import sys

from subtitle_tracks import parse_srt
from timeline_project import TimelineProject


def create(output, video, captions=None, sound=None):
    project = TimelineProject(output.stem)
    track = project.add_track()
    track.name = "Video nguồn"
    project.import_clip(video, track, 0)
    if sound:
        audio_track = project.add_track()
        audio_track.name = "Giọng đọc"
        project.import_clip(sound, audio_track, 0)
    if captions:
        track = project.add_track()
        track.name = "Phụ đề"
        for start, end, text in parse_srt(captions):
            project.add_text(text, "Arial", "#ffffff", end - start, track, start)
    if output.exists():
        raise FileExistsError(output)
    project.save(output)


if __name__ == "__main__":
    if sys.argv[1] == "--render":
        from PySide6.QtGui import QGuiApplication
        from timeline_render import export_timeline

        # The Windows platform resolves installed fonts for text drawn into QImage.
        # No window is created by the renderer.
        platform = "windows" if sys.platform == "win32" else "offscreen"
        app = QGuiApplication(["Rinachi Auto", "-platform", platform])
        export_timeline(TimelineProject.load(Path(sys.argv[2])), Path(sys.argv[3]))
    else:
        output, video, captions, sound = sys.argv[1:]
        create(Path(output), Path(video), Path(captions) if captions else None, Path(sound) if sound else None)
