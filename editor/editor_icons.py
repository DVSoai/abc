from functools import lru_cache
from pathlib import Path

from PySide6.QtCore import QPointF, QRectF, Qt
from PySide6.QtGui import QColor, QIcon, QPainter, QPen, QPixmap, QPolygonF
from PySide6.QtSvg import QSvgRenderer

ICON_ASSETS = Path(__file__).resolve().parent.parent / "assets" / "editor-icons"
ASSET_NAMES = {
    "align_left": "text-align-left", "align_center": "text-align-center", "align_right": "text-align-right",
    "back": "back", "undo": "undo", "redo": "redo", "save": "save", "export": "export-dark", "split": "split",
    "overlay": "overlay", "copy": "overlay", "duplicate": "editor-duplicate", "trash": "delete", "key": "editor-keyframe",
    "mic": "mic", "audio": "audio", "snap": "editor-snap", "plus": "editor-layer-add", "lock": "editor-layer-lock",
    "unlock": "editor-layer-unlock", "eye": "editor-layer-visible", "hidden": "editor-layer-hidden",
    "volume": "editor-layer-sound", "mute": "editor-layer-muted", "up": "editor-layer-up", "down": "editor-layer-down",
    "fit": "editor-fit", "crop": "editor-crop", "text": "text", "subtitle": "captions", "image": "image",
    "media": "film", "transition": "overlay", "effect": "editor-effects", "filter": "editor-filters",
    "transform": "settings", "help": "help", "play": "play-dark", "pause": "pause-dark",
    "start": "previous", "end": "next", "settings": "settings", "shield": "shield", "mask-sub": "mask-sub",
    "panel-hide": "panel-hide", "panel-show": "panel-show", "import": "import-dark", "search": "search",
    "review": "review", "voice": "voice", "editor-color": "editor-color",
}

# The coordinates share a 24px grid so neighbouring tools have the same stroke weight.
LINES = {
    "align_left": (((4, 6), (20, 6)), ((4, 10), (14, 10)), ((4, 14), (20, 14)), ((4, 18), (14, 18))),
    "align_center": (((4, 6), (20, 6)), ((7, 10), (17, 10)), ((4, 14), (20, 14)), ((7, 18), (17, 18))),
    "align_right": (((4, 6), (20, 6)), ((10, 10), (20, 10)), ((4, 14), (20, 14)), ((10, 18), (20, 18))),
    "back": (((14, 6), (8, 12), (14, 18)),),
    "undo": (((8, 5), (4, 9), (8, 13)), ((4, 9), (14, 9), (19, 12), (19, 16), (16, 19), (11, 19))),
    "redo": (((16, 5), (20, 9), (16, 13)), ((20, 9), (10, 9), (5, 12), (5, 16), (8, 19), (13, 19))),
    "save": (((4, 4), (16, 4), (20, 8), (20, 20), (4, 20), (4, 4)),
             ((8, 4), (8, 10), (16, 10), (16, 4)), ((8, 20), (8, 14), (16, 14), (16, 20))),
    "export": (((12, 15), (12, 4), (8, 8)), ((12, 4), (16, 8)), ((5, 13), (5, 20), (19, 20), (19, 13))),
    "split": (((12, 3), (12, 21)), ((4, 7), (9, 7), (9, 17), (4, 17), (4, 7)),
              ((15, 7), (20, 7), (20, 17), (15, 17), (15, 7))),
    "cut": (((8, 8), (20, 19)), ((8, 16), (20, 5))),
    "copy": (((8, 15), (4, 15), (4, 4), (15, 4), (15, 8)),),
    "duplicate": (((6, 15), (3, 15), (3, 4), (14, 4), (14, 7)), ((12, 14), (18, 14)), ((15, 11), (15, 17))),
    "paste": (((8, 6), (5, 6), (5, 21), (19, 21), (19, 6), (16, 6)), ((9, 13), (15, 13)), ((9, 17), (15, 17))),
    "trash": (((4, 7), (20, 7)), ((6, 7), (7, 20), (17, 20), (18, 7)), ((9, 7), (9, 4), (15, 4), (15, 7)),
              ((10, 10), (10, 17)), ((14, 10), (14, 17))),
    "key": (((12, 4), (20, 12), (12, 20), (4, 12), (12, 4)),),
    "mic": (((6, 11), (6, 14), (9, 17), (15, 17), (18, 14), (18, 11)),
            ((12, 17), (12, 21)), ((8, 21), (16, 21))),
    "audio": (((3, 13), (6, 13), (8, 7), (11, 17), (14, 5), (16, 15), (18, 11), (21, 11)),),
    "snap": (((4, 7), (4, 15), (8, 19), (16, 19), (20, 15), (20, 7)), ((4, 10), (8, 10), (8, 7)),
             ((20, 10), (16, 10), (16, 7))),
    "plus": (((5, 12), (19, 12)), ((12, 5), (12, 19))),
    "lock": (((8, 10), (8, 7), (10, 4), (14, 4), (16, 7), (16, 10)), ((12, 14), (12, 17))),
    "unlock": (((8, 10), (8, 7), (10, 4), (14, 4), (16, 7)), ((12, 14), (12, 17))),
    "eye": (((3, 12), (7, 8), (12, 6), (17, 8), (21, 12), (17, 16), (12, 18), (7, 16), (3, 12)),),
    "hidden": (((3, 12), (7, 8), (12, 6), (17, 8), (21, 12), (17, 16), (12, 18), (7, 16), (3, 12)),
               ((5, 4), (19, 20))),
    "volume": (((3, 9), (7, 9), (12, 5), (12, 19), (7, 15), (3, 15), (3, 9)),
               ((15, 9), (17, 12), (15, 15)), ((18, 6), (21, 12), (18, 18))),
    "mute": (((3, 9), (7, 9), (12, 5), (12, 19), (7, 15), (3, 15), (3, 9)), ((16, 9), (21, 15)), ((21, 9), (16, 15))),
    "up": (((6, 14), (12, 8), (18, 14)),),
    "down": (((6, 10), (12, 16), (18, 10)),),
    "fit": (((9, 4), (4, 4), (4, 9)), ((15, 4), (20, 4), (20, 9)), ((20, 15), (20, 20), (15, 20)),
            ((9, 20), (4, 20), (4, 15))),
    "crop": (((7, 3), (7, 17), (21, 17)), ((3, 7), (17, 7), (17, 21))),
    "text": (((4, 5), (20, 5)), ((12, 5), (12, 20)), ((8, 20), (16, 20))),
    "subtitle": (((6, 14), (11, 14)), ((13, 14), (18, 14)), ((6, 10), (18, 10))),
    "image": (((4, 17), (9, 11), (13, 15), (16, 12), (20, 16)),),
    "media": (((7, 5), (7, 19)), ((17, 5), (17, 19)), ((4, 9), (7, 9)), ((17, 9), (20, 9)),
              ((4, 15), (7, 15)), ((17, 15), (20, 15))),
    "transition": (((4, 7), (20, 17)), ((4, 17), (20, 7))),
    "effect": (((12, 3), (14, 10), (21, 12), (14, 14), (12, 21), (10, 14), (3, 12), (10, 10), (12, 3)),),
    "filter": (((4, 5), (20, 5), (14, 12), (14, 18), (10, 20), (10, 12), (4, 5)),),
    "transform": (((4, 12), (20, 12)), ((12, 4), (12, 20)), ((9, 7), (12, 4), (15, 7)),
                  ((17, 9), (20, 12), (17, 15))),
    "help": (((8, 9), (9, 6), (15, 6), (17, 9), (12, 13), (12, 15)),),
    "play": (((8, 5), (19, 12), (8, 19), (8, 5)),),
    "pause": (((9, 5), (9, 19)), ((15, 5), (15, 19))),
    "start": (((6, 5), (6, 19)), ((18, 5), (9, 12), (18, 19))),
    "end": (((18, 5), (18, 19)), ((6, 5), (15, 12), (6, 19))),
}

RECTANGLES = {"overlay": ((3, 3, 13, 13), (8, 8, 13, 13)), "copy": ((8, 8, 12, 12),),
              "duplicate": ((7, 8, 15, 13),), "paste": ((8, 3, 8, 5),),
              "mic": ((9, 3, 6, 11),), "lock": ((6, 10, 12, 10),), "unlock": ((6, 10, 12, 10),),
              "subtitle": ((3, 5, 18, 14),), "image": ((3, 4, 18, 16),), "media": ((3, 5, 18, 14),),
              "transition": ((3, 5, 18, 14),)}
CIRCLES = {"cut": ((6, 6, 2.6), (6, 18, 2.6)), "eye": ((12, 12, 2.5),),
           "image": ((15, 9, 1.3),), "help": ((12, 18, .6),)}


@lru_cache(maxsize=96)
def editor_icon(name, color="#d5e0f3"):
    pixmap = QPixmap(48, 48)
    pixmap.setDevicePixelRatio(2)
    pixmap.fill(Qt.GlobalColor.transparent)
    asset = ASSET_NAMES.get(name)
    if asset is not None:
        source = ICON_ASSETS / (asset + ".svg")
        renderer = QSvgRenderer(str(source)) if source.is_file() else None
        if renderer is not None and renderer.isValid():
            painter = QPainter(pixmap)
            renderer.render(painter, QRectF(0, 0, 24, 24))
            painter.end()
            return QIcon(pixmap)
    painter = QPainter(pixmap)
    painter.setRenderHint(QPainter.RenderHint.Antialiasing)
    painter.setPen(QPen(QColor(color), 1.75, Qt.PenStyle.SolidLine, Qt.PenCapStyle.RoundCap, Qt.PenJoinStyle.RoundJoin))
    for line in LINES.get(name, ()):
        painter.drawPolyline(QPolygonF([QPointF(x, y) for x, y in line]))
    for x, y, w, h in RECTANGLES.get(name, ()):
        painter.drawRoundedRect(QRectF(x, y, w, h), 1.1, 1.1)
    for x, y, r in CIRCLES.get(name, ()):
        painter.drawEllipse(QPointF(x, y), r, r)
    painter.end()
    return QIcon(pixmap)
