import re

STAMP = r"(\d{2,}):([0-5]\d):([0-5]\d)[,.](\d{3})"
TIMING = re.compile(rf"^({STAMP})\s*-->\s*({STAMP})(?:\s|$)")


def parse_srt(path):
    cues = []
    for block in re.split(r"\n[ \t]*\n", path.read_text(encoding="utf-8-sig").strip()):
        lines = block.splitlines()
        if lines and lines[0].strip().isdigit():
            lines.pop(0)
        match = TIMING.match(lines[0].strip()) if lines else None
        if not match:
            raise ValueError("Không đọc được mốc thời gian trong tệp SRT.")
        start = milliseconds(match.groups()[1:5])
        end = milliseconds(match.groups()[6:10])
        text = "\n".join(lines[1:]).strip()
        if end <= start or not text:
            raise ValueError("Một mục SRT bị trống hoặc có mốc kết thúc không hợp lệ.")
        cues.append((start, end, text))
    return sorted(cues, key=lambda cue: cue[0])


def milliseconds(parts):
    hour, minute, second, ms = map(int, parts)
    return ((hour * 60 + minute) * 60 + second) * 1000 + ms


def timestamp(ms):
    seconds, remainder = divmod(ms, 1000)
    minutes, seconds = divmod(seconds, 60)
    hours, minutes = divmod(minutes, 60)
    return f"{hours:02}:{minutes:02}:{seconds:02},{remainder:03}"


def export_srt(path, clips):
    text_clips = sorted((clip for clip in clips if clip.kind == "text" and clip.watermark is None),
                        key=lambda clip: clip.start)
    if not text_clips:
        raise ValueError("Timeline chưa có lớp chữ để xuất SRT.")
    write_cues(path, [(clip.start, clip.end, clip.text) for clip in text_clips])


def write_cues(path, cues):
    content = "\n\n".join(f"{index}\n{timestamp(start)} --> {timestamp(end)}\n{text}"
                           for index, (start, end, text) in enumerate(cues, 1))
    with path.open("x", encoding="utf-8") as stream:
        stream.write(content + "\n")
