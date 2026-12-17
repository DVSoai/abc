"""Create a timeline from selected library videos without copying media."""
import json
from pathlib import Path
import sys
from timeline_project import TimelineProject


def create(destination, sources):
    if destination.exists() or not sources:
        raise ValueError("Kiểm tra danh sách video và tên dự án.")
    project = TimelineProject(sources[0].stem)
    track = project.add_track()
    offset = 0
    for source in sources:
        if not source.is_file():
            raise FileNotFoundError(source)
        clip = project.import_clip(source, track, offset)
        if clip.kind != "video":
            raise ValueError(f"Tệp không phải video: {source.name}")
        offset += clip.duration
    project.save(destination)


if __name__ == "__main__":
    create(Path(sys.argv[1]), [Path(s) for s in json.loads(sys.stdin.buffer.read().decode("utf-8-sig"))])
