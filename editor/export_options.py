from dataclasses import dataclass
from math import cos, radians, sin

from export_presets import AUDIO_PRESETS, COLOR_PRESETS

RESOLUTIONS = {720: "HD · 720p", 1080: "Full HD · 1080p", 1440: "2K · QHD", 2160: "4K · UHD"}
FPS_CHOICES = (24, 30, 60, 120)
QUALITY = {18: "Rất cao · tệp lớn", 21: "Cân bằng", 25: "Gọn nhẹ"}
CODEC_LABELS = {"h264": "H.264 / AVC", "hevc": "H.265 / HEVC", "vp9": "VP9"}
CONTAINER_CODECS = {
    ".mp4": ("h264", "hevc"),
    ".mov": ("h264", "hevc"),
    ".mkv": ("h264", "hevc", "vp9"),
    ".webm": ("vp9",),
}
AUDIO_RATES = (16000, 24000, 32000, 44100, 48000)
OPUS_RATES = (16000, 24000, 48000)


@dataclass(frozen=True)
class ExportOptions:
    short_edge: int | None = None
    fps: int | None = None
    crf: int = 21
    codec: str = ""
    rate_control: str = "legacy"
    video_kbps: int = 8000
    audio_kbps: int | None = None
    sample_rate: int | None = None
    channels: int | None = None
    strip_metadata: bool = True
    write_uuid: bool = False
    checksums: bool = False
    prefer_gpu: bool = False
    mode: str = "encode"
    source_gain: int = 100
    mute_source: bool = False
    pitch: float = 0.
    bass_db: float = 0.
    treble_db: float = 0.
    audio_preset: str = ""
    highpass: int = 0
    lowpass: int = 0
    compression_ratio: float = 1.
    pitch_method: str = "resample"
    preserve_formants: bool = True
    mid_gain: float = 0.
    mid_frequency: int = 1800
    mid_q: float = 1.
    deess: float = 0.
    stereo_width: float = 1.
    source_peak: float = 0.
    normalize_output: bool = False
    target_lufs: float = -16.
    target_peak: float = -1.
    target_lra: float = 11.
    flip_horizontal: bool = False
    flip_vertical: bool = False
    brightness: float = 0.
    contrast: float = 1.
    saturation: float = 1.
    gamma: float = 1.
    color_preset: str = ""
    hue: float = 0.
    temperature: int = 6500
    tint: float = 0.
    sharpen: float = 0.
    denoise: float = 0.
    vignette: float = 0.
    zoom: float = 0.
    rotation: float = 0.

    def validate(self, suffix=None):
        if self.short_edge is not None and (type(self.short_edge) is not int or not 144 <= self.short_edge <= 2160):
            raise ValueError("Độ phân giải xuất không hợp lệ.")
        if self.fps is not None and (type(self.fps) is not int or not 1 <= self.fps <= 120):
            raise ValueError("Tốc độ khung hình xuất không hợp lệ.")
        if type(self.crf) is not int or not 0 <= self.crf <= 51:
            raise ValueError("Mức chất lượng xuất không hợp lệ.")
        if (self.mode not in ("encode", "copy") or self.rate_control not in ("legacy", "bitrate", "crf")
                or self.codec not in ("", *CODEC_LABELS)):
            raise ValueError("Chế độ xuất, codec hoặc điều khiển chất lượng không hợp lệ.")
        if suffix is not None and (suffix not in CONTAINER_CODECS or
                self.mode == "encode" and self.codec and self.codec not in CONTAINER_CODECS[suffix]):
            raise ValueError("Codec đã chọn không tương thích với định dạng xuất.")
        if type(self.video_kbps) is not int or not 100 <= self.video_kbps <= 150000:
            raise ValueError("Bitrate video phải từ 0,1 đến 150 Mbps.")
        if self.audio_kbps is not None and (type(self.audio_kbps) is not int or not 32 <= self.audio_kbps <= 320):
            raise ValueError("Bitrate âm thanh phải từ 32 đến 320 kbps.")
        rates = OPUS_RATES if suffix == ".webm" else AUDIO_RATES
        if (self.sample_rate is not None and (type(self.sample_rate) is not int or self.sample_rate not in rates) or
                self.channels is not None and (type(self.channels) is not int or self.channels not in (1, 2))):
            raise ValueError("Tần số lấy mẫu hoặc số kênh không tương thích với định dạng.")
        for value in (self.strip_metadata, self.write_uuid, self.checksums, self.prefer_gpu, self.mute_source,
                      self.flip_horizontal, self.flip_vertical, self.preserve_formants, self.normalize_output):
            if type(value) is not bool:
                raise ValueError("Tùy chọn bật/tắt không hợp lệ.")
        for value, low, high in ((self.source_gain, 0, 200), (self.pitch, -8, 8), (self.bass_db, -12, 12),
                                 (self.treble_db, -12, 12), (self.brightness, -.4, .4),
                                 (self.contrast, .5, 2.), (self.saturation, 0., 2.), (self.gamma, .5, 2.),
                                 (self.highpass, 0, 500), (self.lowpass, 0, 22000), (self.compression_ratio, 1, 10),
                                 (self.mid_gain, -12, 12), (self.mid_frequency, 100, 10000), (self.mid_q, .1, 5),
                                 (self.deess, 0, 1), (self.stereo_width, 0, 2), (self.source_peak, -9, 0),
                                 (self.target_lufs, -24, -10), (self.target_peak, -9, 0), (self.target_lra, 1, 20),
                                 (self.hue, -180, 180), (self.temperature, 2000, 12000), (self.tint, -.3, .3),
                                 (self.sharpen, 0, 2), (self.denoise, 0, 6), (self.vignette, 0, 1),
                                 (self.zoom, 0, 40), (self.rotation, -30, 30)):
            if type(value) not in (float, int) or not low <= value <= high:
                raise ValueError("Thông số biến đổi hình hoặc tiếng không hợp lệ.")
        if (self.pitch_method not in ("rubberband", "resample") or self.audio_preset not in ("", *AUDIO_PRESETS)
                or self.color_preset not in ("", *COLOR_PRESETS)
                or self.lowpass and self.highpass >= self.lowpass):
            raise ValueError("Mẫu hoặc dải tần âm thanh không hợp lệ.")

    def effective_codec(self, suffix):
        return self.codec or CONTAINER_CODECS[suffix][0]

    def picture_filters(self, width, height):
        filters = []
        if self.denoise:
            filters.append(f"bilateral=sigmaS={1 + self.denoise:.6f}:sigmaR={.05 * self.denoise:.6f}")
        if self.flip_horizontal:
            filters.append("hflip")
        if self.flip_vertical:
            filters.append("vflip")
        if self.temperature != 6500:
            filters.append(f"colortemperature=temperature={self.temperature}:mix=1:pl=1")
        if self.tint:
            filters.append(f"colorbalance=gm={self.tint}:pl=1")
        if self.hue:
            filters.append(f"hue=h={self.hue}")
        if (self.brightness, self.contrast, self.saturation, self.gamma) != (0., 1., 1., 1.):
            filters.append(f"eq=brightness={self.brightness}:contrast={self.contrast}:"
                           f"saturation={self.saturation}:gamma={self.gamma}")
        if self.sharpen:
            filters.append(f"unsharp=lx=5:ly=5:la={self.sharpen}:ca=0")
        if self.vignette:
            # Keep the vignette consistent across frames and avoid synthetic dithering noise.
            filters.append(f"vignette=angle={self.vignette * radians(45):.9f}:dither=0")
        angle = radians(self.rotation)
        if angle:
            filters.append(f"rotate={angle:.9f}:ow=iw:oh=ih")
        if angle or self.zoom:
            ratio = abs(cos(angle)) + abs(sin(angle)) * max(width / height, height / width)
            factor = ratio * (1 + self.zoom / 100)
            scaled_width = max(width, round(width * factor / 2) * 2)
            scaled_height = max(height, round(height * factor / 2) * 2)
            filters.extend((f"scale={scaled_width}:{scaled_height}", f"crop={width}:{height}"))
        if self.saturation == 0:
            filters.append("hue=s=0")
        return ["format=yuv420p", *filters] if filters else []

    def size(self, width, height):
        if self.short_edge is None:
            return width, height
        factor = min(self.short_edge / min(width, height), 3840 / max(width, height))
        return max(2, round(width * factor / 2) * 2), max(2, round(height * factor / 2) * 2)
