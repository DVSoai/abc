"""Transform presets as displayed by Rinachi Studio v1.0.0.188."""

AUDIO_FIELDS = (
    "pitch", "bass_db", "treble_db", "highpass", "lowpass", "compression_ratio",
    "mid_gain", "mid_frequency", "mid_q", "deess", "stereo_width", "source_peak",
)
AUDIO_PRESETS = {
    "natural": ("Tự nhiên", (0, 0, 0, 0, 0, 1, 0, 1800, 1, 0, 1, 0)),
    "balanced": ("Cân bằng nhẹ", (.5, 1.5, 1, 60, 18000, 1.5, .5, 1800, 1, .15, 1.05, -1)),
    "warm": ("Ấm nhẹ", (-.5, 3, -3, 60, 16000, 1, .5, 1200, 1, .1, 1, -1)),
    "dialogue": ("Lời thoại rõ", (0, -3, 3, 80, 16000, 2, 1.5, 2200, 1, .3, 1, -1)),
    "deep": ("Giọng trầm", (-2, 3, 0, 60, 16000, 1, 0, 1800, 1, .15, 1, -1)),
    "bright": ("Giọng sáng", (1, 0, 3, 80, 18000, 1, .5, 2400, 1, .2, 1.05, -1)),
}

COLOR_FIELDS = (
    "brightness", "contrast", "saturation", "gamma", "hue", "temperature", "tint", "sharpen",
    "denoise", "vignette", "zoom", "rotation",
)
COLOR_PRESETS = {
    "neutral": ("Trung tính", (0, 1, 1, 1, 0, 6500, 0, 0, 0, 0, 0, 0)),
    "finish": ("Hoàn thiện nhẹ", (.01, 1.02, 1.03, 1.01, 0, 6500, 0, .15, .5, 0, 0, 0)),
    "soft": ("Dịu màu", (.03, .95, .9, 1.03, 0, 6500, 0, .05, .8, 0, 0, 0)),
    "vivid": ("Đậm màu", (0, 1.1, 1.15, 1, 0, 6500, 0, .3, .4, .1, 0, 0)),
    "mono": ("Đen trắng", (0, 1.05, 0, 1, 0, 6500, 0, .2, .5, .2, 0, 0)),
    "cinema": ("Điện ảnh ấm", (.01, 1.05, .95, 1.02, 0, 5800, .01, .2, .5, .15, 0, 0)),
    "cool": ("Trong trẻo lạnh", (.02, 1.02, 1.02, 1.01, 0, 7400, 0, .25, .6, 0, 0, 0)),
}
