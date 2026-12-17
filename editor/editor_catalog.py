import json
import math
from pathlib import Path

from effects_engine import AUDIO_EFFECTS, MOTION_EFFECTS, TRANSITIONS, VIDEO_EFFECTS, effect_controls

TITLE_DATA = json.loads(Path(__file__).with_name("title_presets.json").read_text(encoding="utf-8"))
TITLE_TEMPLATES = {row["id"]: row for row in TITLE_DATA["title_templates"]}
TEXT_STYLES = {row["id"]: row for row in TITLE_DATA["text_styles"]}
EFFECT_GROUPS = {key: {effect.id: effect for effect in group} for key, group in (
    ("video", VIDEO_EFFECTS), ("audio", AUDIO_EFFECTS), ("object", MOTION_EFFECTS), ("transition", TRANSITIONS))}
LINKED_TRANSITIONS = EFFECT_GROUPS["transition"]
DETAIL_EFFECTS = ("soft_glow", "sharpen", "gaussian_blur", "neon_glow")
TEXTURE_EFFECTS = ("film_grain", "vhs")
CLIP_FILTERS = tuple(key for key in EFFECT_GROUPS["video"] if key not in (*DETAIL_EFFECTS, *TEXTURE_EFFECTS))
PROJECT_COLOR_CONTROLS = {
    "brightness": ("Độ sáng", -1., 1., .05, 0.),
    "contrast": ("Tương phản", .25, 3., .05, 1.),
    "saturation": ("Bão hòa", 0., 3., .05, 1.),
}
PROJECT_COLOR_PRESETS = {
    "Nguyên bản": (0., 1., 1.),
    "Điện ảnh": (-.04, 1.18, .9),
    "Rực rỡ": (.02, 1.1, 1.28),
    "Mềm dịu": (.05, .9, .84),
    "Đen trắng": (0., 1.12, 0.),
}


def checked_parameters(category, effect_id, parameters):
    if effect_id not in EFFECT_GROUPS[category] or not isinstance(parameters, dict):
        raise ValueError("Hiệu ứng không hợp lệ.")
    limits = {row[0]: row[2:4] for row in effect_controls(category, effect_id)}
    for key, value in parameters.items():
        if (key not in limits or type(value) not in (float, int) or not math.isfinite(value)
                or not limits[key][0] <= value <= limits[key][1]):
            raise ValueError("Thông số hiệu ứng ngoài khoảng cho phép.")
    return parameters
