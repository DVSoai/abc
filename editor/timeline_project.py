"""Clone project storage and clip-local animation."""

from dataclasses import asdict, dataclass, field, replace
from fractions import Fraction
import json
import math
from pathlib import Path
import shutil
import subprocess
from tempfile import NamedTemporaryFile
from uuid import uuid4

from animation_curves import PROPERTIES, evaluate, points_for, split_curve
from editor_catalog import LINKED_TRANSITIONS, PROJECT_COLOR_CONTROLS, TEXT_STYLES, checked_parameters
from export_options import CONTAINER_CODECS, ExportOptions
from project import EFFECT_IDS, Project
from video_overlays import SubtitleCover, Watermark, unit
from waveform_presets import PRESETS, Waveform

FORMAT = "RINACHI-CLONE-VIDEO-3"
MAX_BYTES = 4 * 1024 * 1024
MAX_TIME = 86_400_000
VISUAL_KEYS = ("x", "y", "scale", "rotation", "opacity")
DEFAULTS = {"x": .5, "y": .5, "scale": 1., "rotation": 0., "opacity": 1., "volume": 1.,
            "font_size": 62., "font_weight": 600.}
TEXT_STYLE_DEFAULTS = {"text_stroke": 0., "outline_width": 0., "glow_intensity": 0., "glow_blur": 12.}
IMAGE_SUFFIXES = {".png", ".jpg", ".jpeg", ".bmp", ".webp"}
CROP_RATIOS = {"": None, "1:1": 1, "9:16": 9 / 16, "16:9": 16 / 9}
TRANSITION_NAMES = {key: effect.name for key, effect in LINKED_TRANSITIONS.items()}
TRANSITION_IDS = tuple(TRANSITION_NAMES)


def new_id():
    return uuid4().hex


def ffmpeg_tool(name):
    path = shutil.which(name + ".exe")
    if not path:
        raise RuntimeError(f"Cần cài {name}.exe và thêm vào PATH.")
    return path


def probe(path):
    if not path.is_file():
        raise FileNotFoundError(f"Không tìm thấy media {path.name}")
    if path.suffix.lower() in IMAGE_SUFFIXES:
        from PySide6.QtGui import QImageReader
        size = QImageReader(str(path)).size()
        if not size.isValid():
            raise ValueError(f"Không đọc được ảnh {path.name}")
        return "image", 5000, False, size.width(), size.height(), 30
    result = subprocess.run(
        [ffmpeg_tool("ffprobe"), "-v", "error", "-show_streams", "-show_format", "-of", "json", str(path)],
        capture_output=True, encoding="utf-8", errors="replace", timeout=15, creationflags=subprocess.CREATE_NO_WINDOW)
    if result.returncode:
        raise ValueError(result.stderr.strip() or f"Không đọc được {path.name}")
    data = json.loads(result.stdout)
    video = next((s for s in data["streams"] if s["codec_type"] == "video"
                  and not s.get("disposition", {}).get("attached_pic")), None)
    audio = next((s for s in data["streams"] if s["codec_type"] == "audio"), None)
    stream = video or audio
    if not stream:
        raise ValueError(f"Không có rãnh hình hoặc tiếng trong {path.name}")
    duration = stream.get("duration")
    if duration in (None, "N/A"):
        duration = data.get("format", {}).get("duration", 0)
    length = round(float(duration) * 1000)
    if not 0 < length <= MAX_TIME:
        raise ValueError("Thời lượng media phải dương và tối đa 24 giờ.")
    if not video:
        return "audio", length, True, 0, 0, 30
    width, height = video["width"], video["height"]
    for side_data in video.get("side_data_list", []):
        if abs(int(side_data.get("rotation", 0))) % 180 == 90:
            width, height = height, width
    rate = video.get("avg_frame_rate", "0/0")
    fps = round(float(Fraction(rate))) if rate not in ("0/0", "0") else 30
    return "video", length, audio is not None, width, height, min(60, max(1, fps))


@dataclass
class Track:
    id: str
    name: str
    visible: bool = True
    muted: bool = False
    locked: bool = False
    gain: float = 1.0


@dataclass
class Transition:
    outgoing: str
    incoming: str
    effect: str
    duration: int
    params: dict = field(default_factory=dict)
    centered: bool = False
    gap: int = 0

    def bounds(self, incoming):
        start = incoming.start - (self.duration // 2 if self.centered else 0)
        return start, start + self.duration


@dataclass
class Motion:
    effect: str
    start: int
    duration: int
    params: dict = field(default_factory=dict)
    reverse: bool = False


@dataclass
class Clip:
    id: str
    track: str
    path: str
    kind: str
    duration: int
    start: int = 0
    trim: int = 0
    has_audio: bool = False
    effect: str = ""
    base: dict = field(default_factory=dict)
    keys: dict = field(default_factory=dict)
    text: str = ""
    font_family: str = "Segoe UI"
    color: str = "#ffffff"
    style: str = ""
    text_effects: dict = field(default_factory=dict)
    visual_effects: dict = field(default_factory=dict)
    audio_effects: dict = field(default_factory=dict)
    audio_tuning: dict = field(default_factory=dict)
    motions: list[Motion] = field(default_factory=list)
    crop: str = ""
    speed: float = 1.
    cover: SubtitleCover | None = None
    watermark: Watermark | None = None
    crop_edges: tuple[float, float, float, float] = (0, 0, 0, 0)
    text_align: str = "center"
    waveform: Waveform | None = None
    muted: bool = False
    logo: dict | None = None
    chroma: dict | None = None
    link_group: str = ""

    @property
    def label(self):
        if self.waveform is not None:
            return PRESETS[self.waveform.preset]["name"]
        return self.text.strip().split("\n", 1)[0] if self.kind == "text" else Path(self.path).name

    @property
    def filters(self):
        return ({self.effect: {}} if self.effect else {}) | self.visual_effects

    @property
    def processed_audio(self):
        return bool(self.audio_effects or self.audio_tuning or self.speed != 1.)

    def source_position(self, local_ms):
        return self.trim + round(local_ms * self.speed)

    @property
    def source_length(self):
        return round(self.duration * self.speed)

    @property
    def visual_signature(self):
        return self.filters, self.cover, self.chroma

    @property
    def end(self):
        return self.start + self.duration

    @property
    def properties(self):
        return (() if self.kind == "audio" else VISUAL_KEYS) + (("volume",) if self.has_audio else ()) + (
            ("font_size", "font_weight", *TEXT_STYLE_DEFAULTS) if self.kind == "text" else ())

    def base_value(self, key):
        if key in TEXT_STYLE_DEFAULTS:
            preset = TEXT_STYLES.get(self.style, {})
            return self.base.get(key, self.text_effects.get(key, preset.get(key, TEXT_STYLE_DEFAULTS[key])))
        return self.base.get(key, DEFAULTS[key])

    def value(self, key, local_ms):
        return evaluate(self.keys.get(key, []), local_ms / 1000, self.base_value(key))

    def set_key(self, key, local_ms, value, easing, bezier=None):
        seconds = local_ms / 1000
        previous = next((point for point in self.keys.get(key, []) if round(point["time"] * 1000) == local_ms), {})
        points = [point for point in self.keys.get(key, []) if round(point["time"] * 1000) != local_ms]
        updated = {**previous, "time": seconds, "value": value, "easing": easing}
        if easing == "bezier" and bezier is not None:
            updated["bezier"] = list(bezier)
            if updated["bezier"] != previous.get("bezier"):
                updated.pop("range", None)
        elif easing != previous.get("easing"):
            updated.pop("range", None)
        points.append(updated)
        self.keys[key] = points_for(points)


@dataclass
class TimelineProject:
    name: str
    tracks: list[Track] = field(default_factory=list)
    clips: list[Clip] = field(default_factory=list)
    width: int = 1280
    height: int = 720
    fps: int = 30
    transitions: list[Transition] = field(default_factory=list)
    export_settings: dict | None = None
    brightness: float = 0.
    contrast: float = 1.
    saturation: float = 1.
    media: dict = field(default_factory=dict)
    subtitle_cover: SubtitleCover | None = None

    @property
    def color_settings(self):
        return self.brightness, self.contrast, self.saturation

    @property
    def duration(self):
        return max((clip.end for clip in self.clips), default=0)

    def add_track(self, *, index=None):
        names = {track.name for track in self.tracks}
        number = next(number for number in range(1, len(names) + 2) if f"Layer {number}" not in names)
        track = Track(new_id(), f"Layer {number}")
        self.tracks.insert(len(self.tracks) if index is None else index, track)
        return track

    def find_track(self, track_id):
        return next(track for track in self.tracks if track.id == track_id)

    def active(self, position):
        for track, clips in self.active_tracks(position):
            for clip in clips:
                yield track, clip

    def active_tracks(self, position):
        active = {}
        for clip in self.clips:
            if clip.start <= position < clip.end:
                active.setdefault(clip.track, []).append(clip)
        for track in self.tracks:
            if track.id in active:
                yield track, sorted(active[track.id], key=lambda clip: clip.start)

    def transition_into(self, clip):
        return next((transition for transition in self.transitions if transition.incoming == clip.id), None)

    def transition_from(self, clip):
        return next((transition for transition in self.transitions if transition.outgoing == clip.id), None)

    def previous_clip(self, clip):
        return max((other for other in self.clips if other.track == clip.track and other.start < clip.start),
                   key=lambda other: other.start, default=None)

    def transition_limit(self, outgoing, incoming):
        previous = self.transition_into(outgoing)
        following = self.transition_from(incoming)
        return min(outgoing.duration // 2, incoming.duration // 2,
                   outgoing.duration - (previous.duration if previous and not previous.centered
                                        else (previous.duration + 1) // 2 if previous else 0),
                   incoming.duration - (following.duration if following and not following.centered
                                        else following.duration // 2 if following else 0))

    def centered_limit(self, outgoing, incoming):
        previous, following = self.transition_into(outgoing), self.transition_from(incoming)
        room_before = outgoing.duration - (previous.duration if previous and not previous.centered
                                           else (previous.duration + 1) // 2 if previous else 0)
        room_after = incoming.duration - (following.duration if following and not following.centered
                                         else following.duration // 2 if following else 0)
        return max(0, 2 * min(room_before, room_after))

    def set_centered_transition(self, clip, effect, duration, params=None):
        current = self.transition_into(clip)
        if current and not current.centered:
            raise ValueError("Chỉnh chuyển cảnh chồng clip bằng bảng Hiệu ứng.")
        if not effect:
            if current:
                restored = clip.duration - current.gap
                if current.gap and (restored < 1 or not self.fits(clip.track, clip.start + current.gap, restored, clip.id)):
                    raise ValueError("Không đủ chỗ để khôi phục khoảng cách ban đầu giữa hai clip.")
                clip.start += current.gap
                clip.duration = restored
                self.transitions.remove(current)
            return
        outgoing = self.previous_clip(clip)
        if (outgoing is None or self.find_track(clip.track).locked
                or outgoing.kind not in ("video", "image", "text") or clip.kind not in ("video", "image", "text")):
            raise ValueError("Chọn hai clip video, ảnh hoặc chữ gần nhau trên cùng layer đã mở khóa.")
        gap = clip.start - outgoing.end
        if not 0 <= gap <= 1000:
            raise ValueError("Đặt hai clip liền nhau hoặc cách nhau tối đa 1 giây.")
        limit = self.centered_limit(outgoing, clip)
        if effect not in TRANSITION_NAMES or not 50 <= duration <= limit:
            raise ValueError(f"Thời lượng chuyển cảnh tối đa {limit / 1000:g} s ở điểm cắt này.")
        params = checked_parameters("transition", effect, {} if params is None else params)
        if current:
            self.transitions.remove(current)
        clip.start -= gap
        clip.duration += gap
        self.transitions.append(Transition(outgoing.id, clip.id, effect, duration, dict(params), True,
                                           current.gap if current else gap))

    def presentation_tracks(self, position):
        active = {track.id: (clips, self.transition_into(clips[-1]) if len(clips) == 2 else None)
                  for track, clips in self.active_tracks(position)}
        if self.transitions:
            clips_by_id = {clip.id: clip for clip in self.clips}
            for transition in self.transitions:
                if not transition.centered:
                    continue
                incoming = clips_by_id[transition.incoming]
                start, end = transition.bounds(incoming)
                if start <= position < end:
                    active[incoming.track] = ([clips_by_id[transition.outgoing], incoming], transition)
        for track in self.tracks:
            if track.id in active:
                clips, transition = active[track.id]
                yield track, clips, transition

    def set_transition(self, clip, effect, duration):
        current = self.transition_into(clip)
        if current and current.centered:
            self.set_centered_transition(clip, effect, duration, current.params if effect == current.effect else None)
            return
        outgoing = self.previous_clip(clip)
        if not effect and not current:
            return
        if effect:
            if (outgoing is None or any(item.kind not in {"image", "video"} for item in (outgoing, clip))
                    or (not current and outgoing.end != clip.start)):
                raise ValueError("Chọn clip ảnh hoặc video ngay sau một clip liền kề trong cùng lớp.")
            limit = self.transition_limit(outgoing, clip)
            if effect not in TRANSITION_NAMES or not 1 <= duration <= limit:
                raise ValueError(f"Thời lượng chuyển cảnh tối đa {limit / 1000:g} s ở điểm cắt này.")
        else:
            duration = 0
        delta = (current.duration if current else 0) - duration
        tail = [other for other in self.clips if other.track == clip.track and other.start >= clip.start]
        if any(other.end + delta > MAX_TIME for other in tail):
            raise ValueError("Thay đổi này đưa clip vượt quá giới hạn timeline.")
        for other in tail:
            other.start += delta
        if current:
            self.transitions.remove(current)
        if effect:
            self.transitions.append(Transition(outgoing.id, clip.id, effect, duration))

    def discard_linked_transitions(self, clip):
        self.transitions = [edge for edge in self.transitions if clip.id not in (edge.outgoing, edge.incoming)]

    def fits(self, track, start, duration, ignore=""):
        end = start + duration
        return not self.find_track(track).locked and start >= 0 and end <= MAX_TIME and not any(
            clip.id != ignore and clip.track == track and start < clip.end and end > clip.start
            for clip in self.clips)

    def linked_clips(self, clip):
        if not clip.link_group:
            return [clip]
        return [member for member in self.clips if member.link_group == clip.link_group]

    def clean_link_groups(self):
        counts = {}
        for clip in self.clips:
            if clip.link_group:
                counts[clip.link_group] = counts.get(clip.link_group, 0) + 1
        for clip in self.clips:
            if clip.link_group and counts[clip.link_group] == 1:
                clip.link_group = ""

    def import_clip(self, path, track, start, *, adopt_canvas=True):
        if Path(path).suffix.lower() == ".rnv":
            from rnv import expand
            batch = TimelineProject(self.name)
            lane = batch.add_track()
            pos = start
            for source in expand(path):
                clip = batch.import_clip(source, lane, pos)
                if clip.kind != "video":
                    raise ValueError("Tập không có hình.")
                pos = clip.end
            if track is None or not self.fits(track.id, start, pos - start):
                track = self.add_track()
            if adopt_canvas and not self.clips:
                self.width, self.height, self.fps = batch.width, batch.height, batch.fps
            for clip in batch.clips:
                clip.track, clip.cover = track.id, self.subtitle_cover
                self.media.setdefault(clip.path, [clip.kind, clip.duration])
            self.clips.extend(batch.clips)
            return batch.clips[0]
        kind, length, audio, width, height, fps = probe(path)
        if start + length > MAX_TIME:
            raise ValueError("Clip vượt quá giới hạn 24 giờ của timeline.")
        if track is None or not self.fits(track.id, start, length):
            track = self.add_track()
        if adopt_canvas and not self.clips and width and height:
            factor = min(1, 3840 / max(width, height))
            self.width, self.height = max(2, round(width * factor / 2) * 2), max(2, round(height * factor / 2) * 2)
            self.fps = fps
        clip = Clip(new_id(), track.id, str(path), kind, length, start, has_audio=audio)
        if kind == "video":
            clip.cover = self.subtitle_cover
        self.clips.append(clip)
        return clip

    def add_text(self, text, font_family, color, duration, track, start):
        if not text.strip() or start + duration > MAX_TIME:
            raise ValueError("Nhập nội dung chữ và thời lượng nằm trong timeline.")
        if track is None or not self.fits(track.id, start, duration):
            track = self.add_track()
        clip = Clip(new_id(), track.id, "", "text", duration, start, text=text,
                    font_family=font_family, color=color, base={"y": .82})
        self.clips.append(clip)
        return clip

    def split(self, clip, position):
        local = position - clip.start
        if not 0 < local < clip.duration:
            raise ValueError("Đặt đầu phát bên trong clip để tách.")
        entering, leaving = self.transition_into(clip), self.transition_from(clip)
        entering_length = (entering.duration + 1) // 2 if entering and entering.centered else entering.duration if entering else 0
        leaving_length = leaving.duration // 2 if leaving and leaving.centered else leaving.duration if leaving else 0
        if local <= entering_length or clip.duration - local <= leaving_length:
            raise ValueError("Đặt điểm tách ngoài đoạn chuyển cảnh, đủ dài để giữ chuyển cảnh hiện có.")
        left, right = {}, {}
        for key, points in clip.keys.items():
            left[key], right[key] = split_curve(points, local / 1000, clip.base_value(key))
        tail = replace(clip, id=new_id(), start=position, duration=clip.duration - local,
                       trim=clip.source_position(local), base=dict(clip.base), keys=right,
                       visual_effects={**clip.visual_effects}, audio_effects={**clip.audio_effects},
                       audio_tuning={**clip.audio_tuning},
                       text_effects={**clip.text_effects},
                       waveform=replace(clip.waveform, style=dict(clip.waveform.style)) if clip.waveform else None,
                       motions=[replace(motion, start=motion.start - local) for motion in clip.motions
                                if motion.start + motion.duration > local])
        clip.motions = [motion for motion in clip.motions if motion.start < local]
        clip.duration, clip.keys = local, left
        self.clips.append(tail)
        if leaving:
            leaving.outgoing = tail.id
        return tail

    @classmethod
    def load(cls, path):
        if path.stat().st_size > MAX_BYTES:
            raise ValueError("Tệp dự án vượt quá giới hạn.")
        header, _, body = path.read_text(encoding="utf-8-sig").partition("\n")
        if header != FORMAT:
            old = Project.load(path)
            project = cls(old.name)
            if not old.source.is_file():
                raise FileNotFoundError(f"Không tìm thấy clip nguồn {old.source.name}")
            clip = project.import_clip(old.source, None, 0)
            if old.trim:
                clip.duration, clip.trim = min(clip.duration, old.end_ms) - old.start_ms, old.start_ms
            clip.effect, clip.base["volume"] = old.effect, old.volume / 100
            if not clip.has_audio:
                clip.base.pop("volume")
            project.validate()
            return project
        try:
            data = json.loads(body)
            if data.get("subtitle_cover") is not None:
                data["subtitle_cover"] = SubtitleCover(**data["subtitle_cover"])
            data["tracks"] = [Track(**row) for row in data["tracks"]]
            for row in data["clips"]:
                row["motions"] = [Motion(**motion) for motion in row.get("motions", [])]
                if row.get("cover") is not None:
                    row["cover"] = SubtitleCover(**row["cover"])
                if row.get("watermark") is not None:
                    row["watermark"] = Watermark(**row["watermark"])
                if row.get("waveform") is not None:
                    row["waveform"] = Waveform(**row["waveform"])
            data["clips"] = [Clip(**row) for row in data["clips"]]
            data["transitions"] = [Transition(**row) for row in data.get("transitions", [])]
            project = cls(**data)
            project.validate()
            return project
        except (KeyError, TypeError, ValueError, OverflowError, RecursionError) as error:
            raise ValueError("Tệp timeline không hợp lệ.") from error

    def validate(self):
        if self.subtitle_cover is not None:
            self.subtitle_cover.validate()
        for key, (_, minimum, maximum, _, _) in PROJECT_COLOR_CONTROLS.items():
            value = getattr(self, key)
            if type(value) not in (int, float) or not minimum <= value <= maximum:
                raise ValueError("Thông số phối màu toàn dự án không hợp lệ.")
        if self.export_settings is not None:
            settings = self.export_settings
            if not isinstance(settings, dict) or settings.get("container") not in CONTAINER_CODECS:
                raise ValueError("Thiết lập xuất của dự án không hợp lệ.")
            ExportOptions(**{key: value for key, value in settings.items() if key != "container"}).validate(settings["container"])
        if (not isinstance(self.name, str) or not self.name.strip()
                or not all(type(side) is int and 2 <= side <= 3840 and side % 2 == 0
                           for side in (self.width, self.height))
                or type(self.fps) is not int or not 1 <= self.fps <= 60):
            raise ValueError("Tên, kích thước hoặc tốc độ khung hình không hợp lệ.")
        track_ids = {track.id for track in self.tracks}
        if len(track_ids) != len(self.tracks) or len({clip.id for clip in self.clips}) != len(self.clips):
            raise ValueError("Timeline có mã lớp hoặc clip trùng.")
        if any(any(type(flag) is not bool for flag in (track.visible, track.muted, track.locked))
               or type(track.gain) not in (float, int) or not 0 <= track.gain <= 2
               or not isinstance(track.name, str)
               for track in self.tracks):
            raise ValueError("Lớp không hợp lệ.")
        if (not isinstance(self.media, dict)
                or any(not Path(path).is_absolute() or not isinstance(entry, list) or len(entry) != 2
                       or entry[0] not in ("video", "audio", "image") or type(entry[1]) is not int
                       or not 0 < entry[1] <= MAX_TIME for path, entry in self.media.items())):
            raise ValueError("Danh sách phương tiện không hợp lệ.")
        group_tracks = {}
        for clip in self.clips:
            if (clip.track not in track_ids or (clip.kind != "text" and clip.waveform is None and not Path(clip.path).is_absolute())
                    or clip.kind not in ("audio", "image", "video", "text") or type(clip.has_audio) is not bool or type(clip.muted) is not bool
                    or (clip.kind == "text" and (clip.has_audio or clip.filters or not isinstance(clip.text, str)
                        or not clip.text.strip() or not isinstance(clip.font_family, str)
                        or not valid_color(clip.color) or clip.style not in TEXT_STYLES.keys() | {""}
                        or clip.text_align not in ("left", "center", "right")))
                    or clip.effect not in EFFECT_IDS | {""} or clip.crop not in CROP_RATIOS
                    or not all(type(value) is int and 0 <= value <= MAX_TIME
                               for value in (clip.start, clip.duration, clip.trim))
                    or type(clip.speed) not in (float, int) or not .25 <= clip.speed <= 4
                    or not clip.duration or clip.trim + clip.source_length > MAX_TIME or clip.end > MAX_TIME):
                raise ValueError("Clip hoặc thời gian trên timeline không hợp lệ.")
            if (not isinstance(clip.link_group, str) or len(clip.link_group) > 64
                    or (clip.link_group and group_tracks.setdefault(clip.link_group, clip.track) != clip.track)):
                raise ValueError("Các đối tượng trong một nhóm phải nằm trên cùng layer.")
            if clip.logo is not None:
                from project_logo import validate_logo
                if clip.kind != "text":
                    raise ValueError("Logo cần một lớp văn bản.")
                validate_logo(clip.logo)
            if clip.chroma is not None and (clip.kind not in ("image", "video") or not isinstance(clip.chroma, dict)
                    or set(clip.chroma) != {"color", "threshold", "softness"} or not valid_color(clip.chroma["color"])
                    or not unit(clip.chroma["threshold"]) or not unit(clip.chroma["softness"])):
                raise ValueError("Thông số tách nền không hợp lệ.")
            if clip.waveform is not None:
                if clip.kind != "image" or clip.path or clip.has_audio:
                    raise ValueError("Đối tượng sóng nhạc không hợp lệ.")
                clip.waveform.validate()
            edges = clip.crop_edges
            if (not isinstance(edges, (list, tuple)) or len(edges) != 4
                    or any(type(value) not in (int, float) or not 0 <= value <= 99 for value in edges)
                    or sum(edges[:2]) >= 100 or sum(edges[2:]) >= 100):
                raise ValueError("Thông số cắt khung không hợp lệ.")
            if (((clip.audio_effects or clip.audio_tuning) and not clip.has_audio)
                    or (clip.kind == "audio" and (clip.filters or clip.motions))
                    or ((clip.crop or any(edges)) and clip.kind not in ("video", "image"))
                    or (clip.speed != 1 and clip.kind not in ("audio", "video"))):
                raise ValueError("Hiệu ứng không phù hợp với loại clip.")
            for key, value in clip.audio_tuning.items():
                bounds = {"pitch": (-8, 8), "bass_db": (-12, 12), "treble_db": (-12, 12),
                          "fade_in": (0, 30), "fade_out": (0, 30)}.get(key)
                if bounds is None or type(value) not in (float, int) or not bounds[0] <= value <= bounds[1]:
                    raise ValueError("Thông số âm thanh không hợp lệ.")
            if clip.cover is not None:
                if clip.kind != "video":
                    raise ValueError("Vùng che phụ đề chỉ áp dụng cho video.")
                clip.cover.validate()
            if clip.watermark is not None:
                if clip.kind != "text":
                    raise ValueError("Watermark chữ cần một lớp văn bản.")
                clip.watermark.validate()
            for category, effects in (("video", clip.filters), ("audio", clip.audio_effects)):
                if not isinstance(effects, dict):
                    raise ValueError("Danh sách hiệu ứng không hợp lệ.")
                for effect, parameters in effects.items():
                    checked_parameters(category, effect, parameters)
            for motion in clip.motions:
                checked_parameters("object", motion.effect, motion.params)
                if (type(motion.start) is not int or type(motion.duration) is not int
                        or not 0 < motion.duration <= MAX_TIME or type(motion.reverse) is not bool
                        or not -motion.duration < motion.start < clip.duration):
                    raise ValueError("Thời gian chuyển động không hợp lệ.")
            for key, value in clip.text_effects.items():
                if key in {"outline", "glow_color"} and valid_color(value):
                    continue
                if key == "outline_enabled" and type(value) is bool:
                    continue
                if key == "line_spacing" and type(value) in (int, float) and .5 <= value <= 3:
                    continue
                if (key not in {"outline_width", "glow_blur", "glow_intensity", "shadow_blur", "text_stroke"} or type(value) not in (int, float)
                        or not 0 <= value <= 100):
                    raise ValueError("Kiểu chữ không hợp lệ.")
            for key, value in clip.base.items():
                check_property(clip, key, value)
            for key, points in clip.keys.items():
                cleaned = points_for(points)
                if not isinstance(points, list) or len(cleaned) != len(points):
                    raise ValueError("Keyframe không hợp lệ.")
                for point in cleaned:
                    check_property(clip, key, point["value"])
                    if not 0 <= point["time"] <= clip.duration / 1000:
                        raise ValueError("Keyframe nằm ngoài clip.")
                clip.keys[key] = cleaned
        self.validate_transitions()

    def validate_transitions(self):
        edges = {(row.outgoing, row.incoming): row for row in self.transitions}
        if len(edges) != len(self.transitions):
            raise ValueError("Điểm chuyển cảnh bị trùng.")
        for track in self.tracks:
            clips = sorted((clip for clip in self.clips if clip.track == track.id), key=lambda clip: clip.start)
            if any(left.end > right.start for left, right in zip(clips, clips[2:])):
                raise ValueError("Một lớp chỉ có thể chuyển cảnh giữa hai clip tại một thời điểm.")
            for previous, following in zip(clips, clips[1:]):
                overlap = previous.end - following.start
                edge = edges.pop((previous.id, following.id), None)
                if edge:
                    allowed = ("image", "video", "text") if edge.centered else ("image", "video")
                    if (edge.effect not in TRANSITION_NAMES or type(edge.duration) is not int
                            or type(edge.centered) is not bool or type(edge.gap) is not int
                            or any(item.kind not in allowed for item in (previous, following))):
                        raise ValueError("Điểm chuyển cảnh không hợp lệ.")
                    if edge.centered:
                        if (overlap or not 50 <= edge.duration <= self.centered_limit(previous, following)
                                or not 0 <= edge.gap <= 1000 or edge.gap >= following.duration):
                            raise ValueError("Khoảng thời gian chuyển cảnh không hợp lệ.")
                    elif overlap != edge.duration or not 1 <= overlap < min(previous.duration, following.duration) or edge.gap:
                        raise ValueError("Điểm chuyển cảnh không hợp lệ.")
                    checked_parameters("transition", edge.effect, edge.params)
                elif overlap > 0:
                    raise ValueError("Clip cùng lớp chỉ chồng nhau ở đoạn chuyển cảnh.")
        if edges:
            raise ValueError("Chuyển cảnh cần hai clip liền kề trong cùng lớp.")

    def save(self, path):
        self.validate()
        data = (FORMAT + "\n" + json.dumps(asdict(self), ensure_ascii=False, allow_nan=False) + "\n").encode("utf-8")
        if len(data) > MAX_BYTES:
            raise ValueError("Tệp dự án vượt quá giới hạn.")
        with NamedTemporaryFile(dir=path.parent, delete=False) as stream:
            temp = Path(stream.name)
        try:
            temp.write_bytes(data)
            temp.replace(path)
        finally:
            temp.unlink(missing_ok=True)


def check_property(clip, key, value):
    if key not in clip.properties or type(value) not in (float, int) or not math.isfinite(value):
        raise ValueError("Thuộc tính keyframe không hợp lệ.")
    _, low, high, _ = PROPERTIES[key]
    if not low <= value <= high:
        raise ValueError("Giá trị keyframe nằm ngoài khoảng cho phép.")


def valid_color(color):
    return (isinstance(color, str) and len(color) == 7 and color.startswith("#")
            and all(char in "0123456789abcdefABCDEF" for char in color[1:]))


def property_value(clip, key, local_ms):
    _, low, high, _ = PROPERTIES[key]
    return min(high, max(low, clip.value(key, local_ms)))
