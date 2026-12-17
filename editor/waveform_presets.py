"""Sóng nhạc presets and the shared Qt drawing for cards, preview and export."""

from dataclasses import dataclass, field
import json
from math import cos, sin, tau
from pathlib import Path

from PySide6.QtCore import QPointF, QRectF, Qt
from PySide6.QtGui import QBrush, QColor, QImage, QLinearGradient, QPainter, QPainterPath, QPen, QPolygonF


PRESETS = {preset["id"]: preset for preset in json.loads(Path(__file__).with_name("music_presets.json").read_text(encoding="utf-8"))}
COLOR_FIELDS = ("wave_color", "accent_color", "background_color", "border_color")
STYLE_LIMITS = {"glow": 1, "background_opacity": 1, "border_width": 4, "shadow": 1}
SILENCE = (0.,) * 48


@dataclass
class Waveform:
    preset: str
    audio_id: str = ""
    style: dict = field(default_factory=dict)

    def settings(self):
        preset = PRESETS[self.preset]
        return {"wave_color": "#" + preset["color"], "accent_color": "#" + preset["accent"],
                "background_color": "#" + preset["background"], "border_color": "#" + preset["color"],
                "background_enabled": False, "background_opacity": .42, "border_width": 1.6,
                "glow": preset["glow"], "shadow": .42} | self.style

    def validate(self):
        if not isinstance(self.preset, str) or self.preset not in PRESETS or not isinstance(self.audio_id, str):
            raise ValueError("Nguồn hoặc mẫu sóng nhạc không hợp lệ.")
        if not isinstance(self.style, dict):
            raise ValueError("Kiểu sóng nhạc không hợp lệ.")
        for key, value in self.style.items():
            if key in COLOR_FIELDS and isinstance(value, str) and len(value) == 7 and value.startswith("#") and QColor(value).isValid():
                continue
            if key == "background_enabled" and type(value) is bool:
                continue
            if key in STYLE_LIMITS and type(value) in (int, float) and 0 <= value <= STYLE_LIMITS[key]:
                continue
            raise ValueError("Thông số sóng nhạc không hợp lệ.")


def shape_path(shape, box):
    path = QPainterPath()
    if shape in ("circle", "ring"):
        path.addEllipse(box)
    elif shape in ("triangle", "diamond", "hexagon"):
        vertices = {
            "triangle": ((.5, 0), (1, 1), (0, 1)),
            "diamond": ((.5, 0), (1, .5), (.5, 1), (0, .5)),
            "hexagon": ((.25, 0), (.75, 0), (1, .5), (.75, 1), (.25, 1), (0, .5)),
        }[shape]
        path.addPolygon(QPolygonF([QPointF(box.left() + x * box.width(), box.top() + y * box.height()) for x, y in vertices]))
        path.closeSubpath()
    else:
        radius = box.height() / 2 if shape == "pill" else min(16, box.height() / 8)
        path.addRoundedRect(box, radius, radius)
    return path


def trace_path(preset, bounds, values):
    path = QPainterPath()
    center = bounds.center()
    radial = preset["shape"] in ("ring", "circle")
    mode = preset["mode"]
    step = bounds.width() / len(values)
    extent = bounds.height() * .43
    for index, level in enumerate(values):
        level = min(1., max(0., level))
        x = bounds.left() + (index + .5) * step
        if radial:
            angle = tau * index / len(values) - tau / 4
            direction = QPointF(cos(angle), sin(angle))
            inner = center + direction * (bounds.width() * .26)
            outer = inner + direction * (max(1.5, level * bounds.width() * .19))
            if mode == "line":
                (path.moveTo if index == 0 else path.lineTo)(outer)
            else:
                path.moveTo(inner)
                path.lineTo(outer)
        elif mode == "line":
            point = QPointF(x, center.y() - level * extent)
            (path.moveTo if index == 0 else path.lineTo)(point)
        elif mode == "dot":
            radius = max(1.2, step * .33 * max(.22, level))
            for y in (-1, 0, 1):
                path.addEllipse(QPointF(x, center.y() + y * level * extent), radius, radius)
        else:
            length = max(2., extent * level)
            thickness = max(2., min(16., step * .54))
            path.addRoundedRect(QRectF(x - thickness / 2, center.y() - length, thickness, 2 * length),
                                thickness / 2, thickness / 2)
    if radial and mode == "line":
        path.closeSubpath()
    return path


def waveform_image(waveform, spectrum=None, *, card=False):
    preset = PRESETS[waveform.preset]
    width, height = preset["size"]
    image = QImage(width, height, QImage.Format.Format_ARGB32_Premultiplied)
    image.fill(Qt.GlobalColor.transparent)
    painter = QPainter(image)
    painter.setRenderHint(QPainter.RenderHint.Antialiasing)
    try:
        style = waveform.settings()
        box = QRectF(4, 4, width - 8, height - 8)
        mask = shape_path(preset["shape"], box)
        if style["background_enabled"] or card:
            color = QColor(style["background_color"])
            color.setAlphaF(style["background_opacity"] * .42 if not card else .55)
            painter.fillPath(mask, color)
        painter.save()
        painter.setClipPath(mask)
        values = preset["wave"] if spectrum is None else spectrum
        trace = trace_path(preset, box.adjusted(7, 6, -7, -6), values)
        gradient = QLinearGradient(0, 0, width, 0)
        gradient.setColorAt(0, QColor(style["wave_color"]))
        gradient.setColorAt(1, QColor(style["accent_color"]))
        stroked = preset["mode"] == "line" or preset["shape"] == "circle"
        if style["shadow"]:
            shade = QColor(0, 0, 0, round(125 * style["shadow"]))
            shadow = trace.translated(2, 3)
            if stroked:
                painter.strokePath(shadow, QPen(QBrush(shade), 5))
            else:
                painter.fillPath(shadow, shade)
        if style["glow"]:
            glow = QColor(style["wave_color"])
            glow.setAlphaF(.36 * style["glow"])
            painter.strokePath(trace, QPen(QBrush(glow), 4 + 10 * style["glow"],
                                           Qt.PenStyle.SolidLine, Qt.PenCapStyle.RoundCap))
        if stroked:
            painter.strokePath(trace, QPen(QBrush(gradient), 3.5, Qt.PenStyle.SolidLine,
                                           Qt.PenCapStyle.RoundCap, Qt.PenJoinStyle.RoundJoin))
        else:
            painter.fillPath(trace, gradient)
        painter.restore()
        if style["border_width"]:
            border = QColor(style["border_color"])
            border.setAlpha(round(170 * style["border_width"] / 4))
            painter.strokePath(mask, QPen(QBrush(border), max(.5, style["border_width"])))
    finally:
        painter.end()
    return image
