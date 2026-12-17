from dataclasses import dataclass
from math import cos, isfinite, pi
from random import Random

import numpy as np
from PySide6.QtCore import Qt
from PySide6.QtGui import QColor, QImage, QPainter

COVER_MODES = {
    "reconstruct": "Tái tạo nền từ viền vùng che", "neighbor": "Lấp nền lân cận", "blur": "Blur mờ",
    "strong_blur": "Mờ kỹ", "color": "Phủ màu", "mosaic": "Mosaic pixel", "black": "Hộp đen",
}
WATERMARK_MOTIONS = {"fixed": "Cố định", "jump": "Đổi vị trí ngẫu nhiên", "drift": "Trôi ngẫu nhiên"}


@dataclass
class SubtitleCover:
    region: tuple = (.1, .76, .8, .16)
    mode: str = "blur"
    strength: float = .7
    rounding: float = 0.
    feather: float = .35
    color: str = "#16121d"
    track_id: str = ""

    def validate(self):
        if len(self.region) != 4 or not all(unit(value) for value in self.region):
            raise ValueError("Vùng che phụ đề không hợp lệ.")
        x, y, w, h = self.region
        if min(w, h) < .005 or x + w > 1.000001 or y + h > 1.000001:
            raise ValueError("Vùng che phải nằm trong khung hình.")
        if self.mode not in COVER_MODES or not isinstance(self.track_id, str) or not QColor(self.color).isValid() or not all(
            unit(value) for value in (self.strength, self.rounding, self.feather)
        ):
            raise ValueError("Thông số che phụ đề không hợp lệ.")

    def active_at(self, project, position):
        if not self.track_id:
            return True
        track = project.find_track(self.track_id)
        return bool(track and track.visible and any(
            clip.track == track.id and clip.kind == "text" and clip.start <= position < clip.end
            for clip in project.clips))


@dataclass
class Watermark:
    motion: str = "fixed"
    interval: float = 2.
    background: bool = False
    background_color: str = "#12121c"
    background_opacity: float = .35
    entire_project: bool = False
    italic: bool = False
    visible: bool = True

    def validate(self):
        if (self.motion not in WATERMARK_MOTIONS or type(self.interval) not in (int, float)
                or not .25 <= self.interval <= 60 or type(self.background) is not bool
                or not QColor(self.background_color).isValid() or not unit(self.background_opacity)
                or type(self.entire_project) is not bool or type(self.italic) is not bool or type(self.visible) is not bool):
            raise ValueError("Thông số watermark không hợp lệ.")


def unit(value):
    return type(value) in (int, float) and isfinite(value) and 0 <= value <= 1


def watermark_position(key, settings, local_ms, x, y):
    if settings.motion == "fixed":
        return x, y
    moment = max(0, local_ms / (1000 * settings.interval))
    slot = int(moment)
    start = Random(f"{key}:{slot}").choice(((.25, .17), (.75, .17), (.75, .82), (.25, .82), (.5, .5)))
    if settings.motion == "jump":
        return start
    end = Random(f"{key}:{slot + 1}").choice(((.25, .17), (.75, .17), (.75, .82), (.25, .82), (.5, .5)))
    amount = (1 - cos((moment - slot) * pi)) / 2
    return tuple(a + (b - a) * amount for a, b in zip(start, end))


def image_array(image):
    return np.frombuffer(image.constBits(), np.uint8).reshape(image.height(), image.bytesPerLine())[
        :, :image.width() * 4].reshape(image.height(), image.width(), 4)


def chroma_frame(source, settings):
    if source.isNull():
        return source
    image = source.convertToFormat(QImage.Format.Format_RGBA8888)
    pixels = np.frombuffer(image.bits(), np.uint8).reshape(image.height(), image.width(), 4)
    color = QColor(settings["color"])
    delta = pixels[:, :, :3].astype(np.float32) - [color.red(), color.green(), color.blue()]
    distance = np.sqrt(np.sum(delta * delta, axis=2)) / (255 * 3 ** .5)
    threshold, softness = settings["threshold"], settings["softness"]
    alpha = np.clip((distance - threshold) / softness, 0, 1) if softness else distance > threshold
    pixels[:, :, 3] = np.rint(pixels[:, :, 3] * alpha).astype(np.uint8)
    return image


def cover_frame(source, settings):
    if source.isNull():
        return source
    width, height = source.width(), source.height()
    x, y, w, h = settings.region
    left, top = min(width - 1, round(x * width)), min(height - 1, round(y * height))
    right = min(width, max(left + 1, round((x + w) * width)))
    bottom = min(height, max(top + 1, round((y + h) * height)))
    pw, ph = right - left, bottom - top
    pixels = source.convertToFormat(QImage.Format.Format_RGBA8888)
    array = image_array(pixels)
    mode = settings.mode
    if mode in {"black", "color"}:
        color = QColor(Qt.GlobalColor.black) if mode == "black" else QColor(settings.color)
        patch = np.empty((ph, pw, 4), np.uint8)
        patch[:] = color.getRgb()
    elif mode in {"blur", "strong_blur", "mosaic"}:
        divisor = 2 + settings.strength * {"blur": 15, "strong_blur": 36, "mosaic": 25}[mode]
        smooth = Qt.TransformationMode.SmoothTransformation
        sampling = Qt.TransformationMode.FastTransformation if mode == "mosaic" else smooth
        small = pixels.copy(left, top, pw, ph).scaled(max(1, round(pw / divisor)), max(1, round(ph / divisor)),
                                                      Qt.AspectRatioMode.IgnoreAspectRatio, smooth)
        full = small.scaled(pw, ph, Qt.AspectRatioMode.IgnoreAspectRatio, sampling)
        patch = image_array(full).copy()
    else:
        above = array[max(0, top - 1), left:right].astype(np.float32)
        below = array[min(height - 1, bottom), left:right].astype(np.float32)
        if top == 0:
            above = below
        if bottom == height:
            below = above
        t = np.linspace(0, 1, ph, dtype=np.float32)[:, None, None]
        vertical = above * (1 - t) + below * t
        if mode == "neighbor":
            patch = vertical.round().astype(np.uint8)
        else:
            near = array[top:bottom, max(0, left - 1)].astype(np.float32)[:, None, :]
            far = array[top:bottom, min(width - 1, right)].astype(np.float32)[:, None, :]
            if left == 0:
                near = far
            if right == width:
                far = near
            s = np.linspace(0, 1, pw, dtype=np.float32)[None, :, None]
            horizontal = near * (1 - s) + far * s
            mix = (ph * np.minimum(s, 1 - s) + .01) / (
                ph * np.minimum(s, 1 - s) + pw * np.minimum(t, 1 - t) + .02)
            fill = vertical * mix + horizontal * (1 - mix)
            if top >= ph or height - bottom >= ph:
                detail_top = top - ph if top >= ph else bottom
                detail = array[detail_top:detail_top + ph, left:right]
                detail_weight = .45 * settings.strength
                fill = fill * (1 - detail_weight) + detail * detail_weight
            patch = fill.round().astype(np.uint8)
    patch[:, :, 3] = 255
    yy, xx = np.ogrid[:ph, :pw]
    radius = min(pw, ph) * settings.rounding / 2
    dx = np.abs(xx - (pw - 1) / 2) - (pw / 2 - radius)
    dy = np.abs(yy - (ph - 1) / 2) - (ph / 2 - radius)
    distance = radius - np.hypot(np.maximum(dx, 0), np.maximum(dy, 0)) - np.minimum(np.maximum(dx, dy), 0)
    feather_scale = 1 if mode == "reconstruct" else .2
    feather = max(.5, settings.feather * min(pw, ph) * feather_scale)
    patch[:, :, 3] = (255 * np.clip(distance / feather, 0, 1)).round().astype(np.uint8)
    image = QImage(patch.data, pw, ph, pw * 4, QImage.Format.Format_RGBA8888)
    painter = QPainter(pixels)
    painter.drawImage(left, top, image)
    painter.end()
    return pixels
