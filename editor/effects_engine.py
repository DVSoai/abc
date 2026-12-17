"""Reusable effect catalog, motion evaluators, and export filter builders."""

from __future__ import annotations
from dataclasses import dataclass
import json
import math
from typing import Any, Mapping
@dataclass(frozen=True)
class EffectDefinition:
    id: str
    name: str
    category: str
    targets: tuple[str, ...]
    description: str

@dataclass(frozen=True)
class EffectInstance:
    """Serializable effect placement; times are local to the target object."""
    effect_id: str
    start: float = 0.0
    duration: float = 1.0
    params: Mapping[str, Any] | None = None

@dataclass(frozen=True)
class TransitionInstance:
    """A transition belongs to one edge of one visual object."""
    effect_id: str
    item_id: str
    edge: str = 'in'
    duration: float = 1.5
    easing: str = 'smooth'
    params: Mapping[str, Any] | None = None

@dataclass(frozen=True)
class TransitionFrame:
    progress: float
    outgoing_opacity: float
    incoming_opacity: float
    outgoing_x: float = 0.0
    incoming_x: float = 0.0
    outgoing_y: float = 0.0
    incoming_y: float = 0.0
    incoming_scale: float = 1.0
    outgoing_scale: float = 1.0
    outgoing_rotation: float = 0.0
    incoming_rotation: float = 0.0
    wipe: str = ''

OBJECT_EFFECTS = (EffectDefinition('fade_in', 'Fade In', 'object', ('video', 'image', 'text'), 'Hiện lên dịu nhẹ từ nền trong suốt.'), EffectDefinition('fade_out', 'Fade Out', 'object', ('video', 'image', 'text'), 'Tan dần để khép lại khung hình.'), EffectDefinition('zoom_in', 'Zoom In', 'object', ('video', 'image', 'text'), 'Tiến gần chủ thể bằng nhịp phóng mượt.'), EffectDefinition('zoom_out', 'Zoom Out', 'object', ('video', 'image', 'text'), 'Lùi xa để mở rộng không gian cảnh.'), EffectDefinition('slide_left', 'Slide From Left', 'object', ('video', 'image', 'text'), 'Lướt vào từ bên trái, gọn và dứt khoát.'), EffectDefinition('slide_right', 'Slide From Right', 'object', ('video', 'image', 'text'), 'Lướt vào từ bên phải, gọn và dứt khoát.'), EffectDefinition('slide_up', 'Slide From Bottom', 'object', ('video', 'image', 'text'), 'Đi lên từ dưới khung hình bằng nhịp mượt.'), EffectDefinition('slide_down', 'Slide From Top', 'object', ('video', 'image', 'text'), 'Đi xuống từ trên khung hình bằng nhịp mượt.'), EffectDefinition('rotate_in', 'Rotate In', 'object', ('video', 'image', 'text'), 'Xoay về góc đặt ban đầu một cách tự nhiên.'), EffectDefinition('blur_in', 'Focus In', 'object', ('video', 'image', 'text'), 'Từ mờ sang rõ, dẫn mắt vào chủ thể.'), EffectDefinition('pop_in', 'Pop In', 'object', ('video', 'image', 'text'), 'Bật lên nhanh với một nhịp nhấn vui.'), EffectDefinition('bounce_in', 'Bounce In', 'object', ('video', 'image', 'text'), 'Nảy vào khung hình rồi ổn định nhẹ.'), EffectDefinition('pulse', 'Pulse', 'object', ('video', 'image', 'text'), 'Co giãn tinh tế theo nhịp đều.'), EffectDefinition('shake', 'Shake', 'object', ('video', 'image', 'text'), 'Rung quanh vị trí gốc để tăng năng lượng.'), EffectDefinition('float', 'Float', 'object', ('video', 'image', 'text'), 'Trôi chậm, tạo cảm giác lơ lửng.'), EffectDefinition('elastic_in', 'Elastic Rise', 'object', ('video', 'image', 'text'), 'Nảy đàn hồi vào vị trí với điểm dừng gọn.'), EffectDefinition('swing_in', 'Swing In', 'object', ('video', 'image', 'text'), 'Đung đưa nhẹ từ một góc rồi ổn định.'), EffectDefinition('grayscale', 'Grayscale', 'video', ('video', 'image'), 'Chuyển sang đen trắng; giữ độ tương phản để chủ thể không bị bệt.'), EffectDefinition('sepia', 'Sepia', 'video', ('video', 'image'), 'Phủ nâu hoài cổ; khác Vintage Film ở chỗ không nâng vùng đen hay thêm hạt.'), EffectDefinition('vignette', 'Vignette', 'video', ('video', 'image'), 'Làm tối viền theo bán kính, giữ tâm sáng để dẫn mắt vào chủ thể.'), EffectDefinition('cinematic', 'Cinematic', 'video', ('video', 'image'), 'Tăng tương phản, hạ bão hòa nhẹ và làm lạnh bóng tối kiểu phim.'), EffectDefinition('soft_glow', 'Soft Glow', 'video', ('video', 'image'), 'Tạo quầng sáng mềm quanh vùng sáng; không làm mờ toàn bộ khung hình.'), EffectDefinition('film_grain', 'Film Grain', 'video', ('video', 'image'), 'Thêm hạt analog nhìn thấy rõ ở thumbnail, có chuyển động khi xuất.'), EffectDefinition('sharpen', 'Sharpen', 'video', ('video', 'image'), 'Tăng viền chi tiết vừa phải; tránh đẩy nhiễu vùng da lên quá mạnh.'), EffectDefinition('gaussian_blur', 'Gaussian Blur', 'video', ('video', 'image'), 'Làm mờ đồng đều toàn cảnh; dùng Focus In nếu chỉ muốn mờ lúc bắt đầu.'), EffectDefinition('warm_tone', 'Warm Tone', 'video', ('video', 'image'), 'Đẩy đỏ và vàng, phù hợp nắng chiều hoặc tông da ấm.'), EffectDefinition('cool_tone', 'Cool Tone', 'video', ('video', 'image'), 'Đẩy xanh lam, hợp cảnh đêm; nhẹ hơn phối màu Teal & Amber.'), EffectDefinition('dream', 'Dream', 'video', ('video', 'image'), 'Hạ tương phản, nâng sáng và làm mềm cạnh cho sắc thái mơ màng.'), EffectDefinition('noir', 'Noir', 'video', ('video', 'image'), 'Khử màu và tăng tương phản mạnh, tạo vùng đen rõ kiểu noir.'), EffectDefinition('teal_amber', 'Teal & Amber', 'video', ('video', 'image'), 'Bóng xanh teal, vùng sáng hổ phách theo tông phim hiện đại.'), EffectDefinition('bleach_bypass', 'Bleach Bypass', 'video', ('video', 'image'), 'Màu giảm nhẹ, tương phản bạc và ánh sáng có chiều sâu.'), EffectDefinition('vintage_film', 'Vintage Film', 'video', ('video', 'image'), 'Màu phim cũ dịu, đen nâng và sắc ấm tinh tế.'), EffectDefinition('neon_glow', 'Neon Bloom', 'video', ('video', 'image'), 'Ánh sáng neon rực lên với quầng sáng mềm.'), EffectDefinition('matte_fade', 'Soft Matte', 'video', ('video', 'image'), 'Nâng vùng tối và làm dịu tương phản như phim matte.'), EffectDefinition('vhs', 'VHS Scan', 'video', ('video', 'image'), 'Sắc analog, nhiễu mịn và cảm giác băng hình hoài cổ.'))
TRANSITIONS = (EffectDefinition('crossfade', 'Crossfade', 'transition', ('video', 'image', 'text'), 'Hai cảnh hòa vào nhau êm như một nhịp thở.'), EffectDefinition('fade_black', 'Dip to Black', 'transition', ('video', 'image', 'text'), 'Cảnh cũ tối dần, chạm đen ở giữa rồi cảnh mới sáng lên.'), EffectDefinition('wipe_left', 'Wipe Left', 'transition', ('video', 'image', 'text'), 'Cảnh mới quét ngang từ phải sang trái.'), EffectDefinition('wipe_right', 'Wipe Right', 'transition', ('video', 'image', 'text'), 'Cảnh mới quét ngang từ trái sang phải.'), EffectDefinition('wipe_up', 'Wipe Up', 'transition', ('video', 'image', 'text'), 'Cảnh mới mở dần từ dưới lên.'), EffectDefinition('wipe_down', 'Wipe Down', 'transition', ('video', 'image', 'text'), 'Cảnh mới mở dần từ trên xuống.'), EffectDefinition('push_left', 'Push Left', 'transition', ('video', 'image', 'text'), 'Cảnh mới đẩy cảnh cũ sang trái.'), EffectDefinition('push_right', 'Push Right', 'transition', ('video', 'image', 'text'), 'Cảnh mới đẩy cảnh cũ sang phải.'), EffectDefinition('zoom_through', 'Zoom Through', 'transition', ('video', 'image', 'text'), 'Phóng nhanh xuyên điểm cắt rồi hãm về khung cảnh mới.'), EffectDefinition('spin', 'Spin', 'transition', ('video', 'image', 'text'), 'Xoay qua tâm cảnh bằng chuyển động tròn.'), EffectDefinition('blur_dissolve', 'Soft Dissolve', 'transition', ('video', 'image', 'text'), 'Hai cảnh hòa mượt bằng chồng mờ, không làm nhòe toàn khung.'), EffectDefinition('flash_white', 'Flash White', 'transition', ('video', 'image'), 'Chớp phủ trắng ngắn ở giữa nhịp chuyển cảnh.'), EffectDefinition('iris_in', 'Iris In', 'transition', ('video', 'image', 'text'), 'Cảnh mới mở thành vòng tròn từ tâm, kèm xoắn nhẹ.'), EffectDefinition('iris_out', 'Iris From Edges', 'transition', ('video', 'image', 'text'), 'Cảnh mới lan từ bốn góc vào tâm theo mặt nạ tròn.'), EffectDefinition('vertical_push', 'Vertical Push', 'transition', ('video', 'image', 'text'), 'Cảnh mới đẩy cảnh cũ theo chiều dọc.'), EffectDefinition('parallax', 'Parallax', 'transition', ('video', 'image', 'text'), 'Các lớp cảnh trượt lệch tạo cảm giác chiều sâu.'), EffectDefinition('whip_left', 'Whip Pan Left', 'transition', ('video', 'image', 'text'), 'Quét nhanh sang trái với cú nghiêng máy ngắn.'), EffectDefinition('whip_right', 'Whip Pan Right', 'transition', ('video', 'image', 'text'), 'Quét nhanh sang phải với cú nghiêng máy ngắn.'), EffectDefinition('camera_roll', 'Camera Roll', 'transition', ('video', 'image', 'text'), 'Xoay máy qua cảnh mới bằng chuyển động có đà.'), EffectDefinition('snap_zoom', 'Snap Zoom', 'transition', ('video', 'image', 'text'), 'Đẩy nhanh vào cảnh mới rồi hãm lại thật gọn.'), EffectDefinition('split_wipe', 'Split Wipe', 'transition', ('video', 'image', 'text'), 'Cảnh mới mở từ đường giữa sang hai cạnh.'), EffectDefinition('diagonal_wipe', 'Diagonal Wipe', 'transition', ('video', 'image', 'text'), 'Cạnh chéo quét qua khung hình để mở cảnh mới.'), EffectDefinition('spin_zoom', 'Spin Zoom', 'transition', ('video', 'image', 'text'), 'Xoay và phóng cảnh mới qua điểm cắt rồi ổn định.'))
AUDIO_EFFECTS = (EffectDefinition('gain', 'Âm lượng', 'audio', ('audio', 'video'), 'Đẩy âm lượng lên hoặc hạ xuống vừa ý.'), EffectDefinition('fade_in', 'Âm thanh tăng dần', 'audio', ('audio', 'video'), 'Âm thanh vào dần, tránh mở đầu đột ngột.'), EffectDefinition('fade_out', 'Âm thanh giảm dần', 'audio', ('audio', 'video'), 'Âm thanh nhỏ dần để kết thúc êm.'), EffectDefinition('high_pass', 'Lọc tiếng trầm', 'audio', ('audio', 'video'), 'Lọc tiếng ù trầm, giữ phần âm rõ hơn.'), EffectDefinition('low_pass', 'Lọc tiếng cao', 'audio', ('audio', 'video'), 'Làm dịu dải cao sắc và gắt.'), EffectDefinition('compressor', 'Nén dải động', 'audio', ('audio', 'video'), 'Cân bằng chênh lệch âm nhỏ và âm lớn.'), EffectDefinition('echo', 'Vang lặp', 'audio', ('audio', 'video'), 'Tạo tiếng vọng lặp theo nhịp điều chỉnh.'), EffectDefinition('reverb', 'Không gian vang', 'audio', ('audio', 'video'), 'Thêm độ vang và cảm giác không gian.'), EffectDefinition('denoise', 'Khử nhiễu', 'audio', ('audio', 'video'), 'Giảm nền ồn đều để tiếng chính nổi bật.'), EffectDefinition('deesser', 'Giảm âm xì', 'audio', ('audio', 'video'), 'Làm mềm âm xì và tiếng gió gắt.'), EffectDefinition('limiter', 'Giới hạn đỉnh', 'audio', ('audio', 'video'), 'Giữ đỉnh âm trong ngưỡng đã chọn.'), EffectDefinition('bass_boost', 'Tăng âm trầm', 'audio', ('audio', 'video'), 'Cho dải trầm đầy và chắc hơn.'), EffectDefinition('vocal_clarity', 'Làm rõ giọng', 'audio', ('audio', 'video'), 'Làm giọng nói sáng, rõ và dễ nghe.'), EffectDefinition('telephone', 'Giọng điện thoại', 'audio', ('audio', 'video'), 'Tạo chất giọng hẹp như qua điện thoại.'), EffectDefinition('stereo_widen', 'Mở rộng stereo', 'audio', ('audio', 'video'), 'Mở rộng độ trải giữa hai kênh âm.'), EffectDefinition('radio', 'Radio cổ điển', 'audio', ('audio', 'video'), 'Tái tạo chất âm nén của radio cổ điển.'), EffectDefinition('pitch_up', 'Tăng cao độ', 'audio', ('audio', 'video'), 'Nâng cao giọng mà gần như giữ nguyên độ dài.'), EffectDefinition('pitch_down', 'Hạ cao độ', 'audio', ('audio', 'video'), 'Hạ giọng mà gần như giữ nguyên độ dài.'))

def default_effect_params(effect_id: str, category: str | None = None) -> dict[str, float]:
    """Return noticeable, safe starting values for an effect preset."""
    defaults = {'gain': {'amount': 1.5}, 'fade_in': {'seconds': 0.8}, 'fade_out': {'seconds': 0.8}, 'echo': {'delay_ms': 280, 'decay': 0.4}, 'reverb': {'room': 0.4}, 'denoise': {'amount': 18}, 'deesser': {'intensity': 0.5}, 'bass_boost': {'gain_db': 6}, 'stereo_widen': {'width': 1.45}, 'film_grain': {'amount': 24}, 'gaussian_blur': {'radius': 6}, 'vignette': {'amount': 0.72}, 'soft_glow': {'radius': 16, 'strength': 0.42}, 'sharpen': {'amount': 0.85}, 'teal_amber': {'amount': 0.8}, 'bleach_bypass': {'amount': 0.8}, 'vintage_film': {'amount': 0.75}, 'neon_glow': {'radius': 14, 'strength': 0.38}, 'matte_fade': {'amount': 0.7}, 'vhs': {'amount': 0.65}}
    categories = (category,) if category else ('video', 'audio', 'object')
    params = {key: value for kind in categories for key, _label, _low, _high, _step, value in effect_controls(kind, effect_id)}
    if category in (None, 'video', 'audio'):
        params.update(defaults.get(effect_id, {}))
    return params

EFFECT_CONTROLS = {('video', 'grayscale'): (('amount', 'Mức đen trắng', 0, 1, 0.05, 1),), ('video', 'sepia'): (('amount', 'Mức hoài cổ', 0, 1, 0.05, 0.85),), ('video', 'vignette'): (('amount', 'Độ tối viền', 0, 1, 0.05, 0.72),), ('video', 'cinematic'): (('amount', 'Sắc điện ảnh', 0, 1, 0.05, 1),), ('video', 'soft_glow'): (('radius', 'Bán kính sáng', 1, 40, 1, 16), ('strength', 'Độ sáng', 0, 1, 0.05, 0.42)), ('video', 'film_grain'): (('amount', 'Lượng hạt', 0, 60, 1, 24),), ('video', 'sharpen'): (('amount', 'Mức tăng nét', 0, 2, 0.05, 0.85),), ('video', 'gaussian_blur'): (('radius', 'Bán kính mờ', 0, 30, 0.5, 6),), ('video', 'warm_tone'): (('amount', 'Độ ấm', 0, 2, 0.05, 1),), ('video', 'cool_tone'): (('amount', 'Độ lạnh', 0, 2, 0.05, 1),), ('video', 'dream'): (('amount', 'Độ mộng ảnh', 0, 2, 0.05, 1),), ('video', 'noir'): (('amount', 'Độ tương phản', 0, 2, 0.05, 1),), ('video', 'teal_amber'): (('amount', 'Cường độ phối màu', 0, 1.5, 0.05, 0.8),), ('video', 'bleach_bypass'): (('amount', 'Cường độ bạc', 0, 1.5, 0.05, 0.8),), ('video', 'vintage_film'): (('amount', 'Độ hoài cổ', 0, 1.5, 0.05, 0.75),), ('video', 'neon_glow'): (('radius', 'Bán kính quầng sáng', 1, 40, 1, 14), ('strength', 'Cường độ phát sáng', 0, 1, 0.05, 0.38)), ('video', 'matte_fade'): (('amount', 'Độ matte', 0, 1.5, 0.05, 0.7),), ('video', 'vhs'): (('amount', 'Cường độ analog', 0, 1.5, 0.05, 0.65),), ('transition', 'iris_in'): (('twist_degrees', 'Số độ xoắn', 0, 360, 15, 360),), ('transition', 'iris_out'): (('twist_degrees', 'Số độ xoắn', 0, 360, 15, 360),), ('audio', 'gain'): (('amount', 'Hệ số âm lượng', 0, 8, 0.05, 1.5),), ('audio', 'fade_in'): (('seconds', 'Thời gian tăng', 0.05, 10, 0.05, 0.8),), ('audio', 'fade_out'): (('seconds', 'Thời gian giảm', 0.05, 10, 0.05, 0.8),), ('audio', 'high_pass'): (('frequency', 'Tần số cắt (Hz)', 20, 1000, 5, 80),), ('audio', 'low_pass'): (('frequency', 'Tần số cắt (Hz)', 1000, 20000, 100, 12000),), ('audio', 'compressor'): (('threshold', 'Ngưỡng (dB)', -60, 0, 1, -18), ('ratio', 'Tỷ số nén', 1, 20, 0.5, 3)), ('audio', 'echo'): (('delay_ms', 'Độ trễ (ms)', 20, 2000, 10, 280), ('decay', 'Độ vang', 0.05, 0.9, 0.05, 0.4)), ('audio', 'reverb'): (('room', 'Không gian', 0, 1, 0.05, 0.4),), ('audio', 'denoise'): (('amount', 'Mức khử nhiễu', 0, 30, 1, 18),), ('audio', 'deesser'): (('intensity', 'Cường độ', 0, 1, 0.05, 0.5), ('frequency', 'Tần số (Hz)', 2000, 12000, 100, 5500)), ('audio', 'limiter'): (('ceiling', 'Giới hạn đỉnh', 0.1, 1, 0.05, 0.95),), ('audio', 'bass_boost'): (('gain_db', 'Tăng trầm (dB)', 0, 18, 0.5, 6), ('frequency', 'Tần số (Hz)', 40, 250, 5, 100)), ('audio', 'vocal_clarity'): (('presence_db', 'Độ rõ (dB)', 0, 12, 0.5, 2.5),), ('audio', 'telephone'): (('low_hz', 'Cắt trầm (Hz)', 150, 800, 10, 300), ('high_hz', 'Cắt cao (Hz)', 1500, 6000, 100, 3400)), ('audio', 'stereo_widen'): (('width', 'Độ rộng stereo', 1, 2, 0.05, 1.45),), ('audio', 'radio'): (('high_hz', 'Cắt cao (Hz)', 2500, 8000, 100, 4200),), ('audio', 'pitch_up'): (('semitones', 'Bán cung', 0.1, 12, 0.1, 2),), ('audio', 'pitch_down'): (('semitones', 'Bán cung', 0.1, 12, 0.1, 2),), ('object', 'slide_left'): (('distance', 'Quãng trượt', 0, 2, 0.05, 0.12),), ('object', 'slide_right'): (('distance', 'Quãng trượt', 0, 2, 0.05, 0.12),), ('object', 'slide_up'): (('distance', 'Quãng trượt', 0, 2, 0.05, 0.12),), ('object', 'slide_down'): (('distance', 'Quãng trượt', 0, 2, 0.05, 0.12),), ('object', 'rotate_in'): (('degrees', 'Góc xoay', -360, 360, 1, -12),), ('object', 'zoom_in'): (('from_scale', 'Tỷ lệ bắt đầu', 0.05, 5, 0.05, 0.7),), ('object', 'zoom_out'): (('to_scale', 'Tỷ lệ kết thúc', 0.05, 5, 0.05, 0.7),), ('object', 'pop_in'): (('from_scale', 'Tỷ lệ bắt đầu', 0.05, 5, 0.05, 0.25),), ('object', 'bounce_in'): (('damping', 'Độ nảy', 1, 14, 0.5, 5),), ('object', 'pulse'): (('amount', 'Biên độ', 0, 0.5, 0.01, 0.06),), ('object', 'shake'): (('amount', 'Biên độ', 0, 0.2, 0.005, 0.015), ('degrees', 'Góc rung', 0, 30, 0.5, 2)), ('object', 'float'): (('amount', 'Biên độ', 0, 0.2, 0.005, 0.02),)}
COMMON_EFFECT_CONTROLS = {'object': (('intensity', 'Cường độ chuyển động', 0, 2, 0.05, 1), ('tempo', 'Nhịp chuyển động', 0.3, 3, 0.05, 1), ('drift_x', 'Lệch ngang', -0.5, 0.5, 0.01, 0), ('drift_y', 'Lệch dọc', -0.5, 0.5, 0.01, 0)), 'transition': (('curve', 'Nhịp chuyển cảnh', 0.3, 3, 0.05, 1), ('fade', 'Độ chuyển sáng', 0.3, 3, 0.05, 1), ('zoom', 'Độ phóng giữa nhịp', -0.4, 0.4, 0.01, 0)), 'video': (('exposure', 'Bù sáng', -0.3, 0.3, 0.01, 0), ('contrast', 'Tương phản bổ sung', 0.5, 2, 0.05, 1), ('saturation', 'Bão hòa bổ sung', 0, 2, 0.05, 1)), 'audio': (('output_db', 'Âm lượng đầu ra (dB)', -24, 24, 0.5, 0), ('low_cut', 'Lọc trầm bổ sung (Hz)', 20, 500, 5, 20), ('high_cut', 'Lọc cao bổ sung (Hz)', 1000, 20000, 100, 20000))}

def effect_controls(category: str, effect_id: str):
    groups = {'object': OBJECT_EFFECTS, 'video': OBJECT_EFFECTS, 'audio': AUDIO_EFFECTS, 'transition': TRANSITIONS}
    if not any(((effect.id == effect_id and effect.category == category) for effect in groups.get(category, ()))):
        return ()
    controls = EFFECT_CONTROLS.get((category, effect_id), ())
    if category == 'transition' and effect_id in {effect.id for effect in MOTION_EFFECTS}:
        controls += EFFECT_CONTROLS.get(('object', effect_id), ())
        controls += COMMON_EFFECT_CONTROLS['object']
    return controls + COMMON_EFFECT_CONTROLS[category]

VIDEO_EFFECTS = tuple((effect for effect in OBJECT_EFFECTS if effect.category == 'video'))
MOTION_EFFECTS = tuple((effect for effect in OBJECT_EFFECTS if effect.category == 'object'))
TRANSITIONS += tuple((EffectDefinition(effect.id, effect.name, 'transition', effect.targets, effect.description) for effect in MOTION_EFFECTS))
FRAME_MOVEMENT_TRANSITIONS = frozenset({'camera_roll', 'push_left', 'push_right', 'snap_zoom', 'spin', 'whip_left', 'whip_right'})
REVEAL_TRANSITIONS = frozenset({'diagonal_wipe', 'iris_in', 'iris_out', 'slide_down', 'slide_left', 'slide_right', 'slide_up', 'split_wipe', 'vertical_push', 'wipe_down', 'wipe_left', 'wipe_right', 'wipe_up'})
EFFECTS_BY_ID = {effect.id: effect for effect in (*OBJECT_EFFECTS, *TRANSITIONS, *AUDIO_EFFECTS)}

def effect_name(effect_id: str, category: str) -> str:
    group = {'object': MOTION_EFFECTS, 'video': VIDEO_EFFECTS, 'audio': AUDIO_EFFECTS, 'transition': TRANSITIONS}.get(category, ())
    return next((effect.name for effect in group if effect.id == effect_id), effect_id)

def effect_signature(instances) -> str:
    """Stable, hashable cache key even for malformed or nested saved parameters."""
    try:
        return json.dumps((instances or []), sort_keys=True, ensure_ascii=False, default=str)
    except (TypeError, ValueError, OverflowError):
        return '[]'

def apply_preview_image_effects(source, instances, brightness=0.0, contrast=1.0, saturation=1.0, max_width=480, swirl_amount=0.0, reveal_mode='', reveal_amount=1.0):
    """Apply the project's local color/effect stack to a Qt image for live preview.

    The preview is intentionally downscaled while processing; its original dimensions
    are restored before returning so callers can keep their normal scene geometry.
    """
    from PySide6.QtCore import Qt
    from PySide6.QtGui import QImage
    if (source is None or source.isNull()):
        return source
    visual_ids = {effect.id for effect in VIDEO_EFFECTS}
    instances = [{'effect_id': row.get('effect_id'),
                  'params': row.get('params') if isinstance(row.get('params'), Mapping) else {}}
                 for row in (instances or []) if isinstance(row, dict)
                 if row.get('effect_id') in visual_ids]
    brightness = _clamp(brightness, -1.0, 1.0)
    contrast = _clamp(contrast, 0.0, 4.0)
    saturation = _clamp(saturation, 0.0, 4.0)
    max_width = round(_clamp((max_width or 480), 160, 1280))
    try:
        import numpy as np
    except ImportError:
        np = None
    if np is not None:
        return _apply_preview_image_effects_numpy(source, instances, brightness, contrast, saturation, max_width, np, Qt, QImage, swirl_amount, reveal_mode, reveal_amount)
    if reveal_mode in {'wipe_left', 'wipe_right'} and not instances and (brightness, contrast, saturation) == (0.0, 1.0, 1.0) and _clamp(swirl_amount, 0, 1) <= 0.0001:
        image = source.scaled(max_width, max_width, Qt.KeepAspectRatio, Qt.SmoothTransformation) if source.width() > max_width else source
        result = _apply_horizontal_wipe(image, reveal_mode, _clamp(reveal_amount, 0, 1), QImage)
        if result.size() != source.size():
            result = result.scaled(source.size(), Qt.IgnoreAspectRatio, Qt.SmoothTransformation)
        return result
    max_width = min(max_width, 320)
    original_size = source.size()
    image = source
    if max_width and image.width() > max_width:
        image = image.scaled(max_width, max_width, Qt.KeepAspectRatio, Qt.SmoothTransformation)
    image = image.convertToFormat(QImage.Format_RGBA8888)
    pixels = memoryview(image.bits()).cast('B')
    stride, width, height = image.bytesPerLine(), image.width(), image.height()
    effects = [(row.get('effect_id'), row.get('params') or {})
               for row in (instances or []) if isinstance(row, dict)]
    base = (float(brightness), float(contrast), float(saturation))
    def clamp8(value):
        return max(0, min(255, round(value)))

    def color_pass(transform):
        for y in range(height):
            row = y * stride
            for x in range(width):
                offset = (row + (x * 4))
                r, g, b = pixels[offset], pixels[(offset + 1)], pixels[(offset + 2)]
                r, g, b = transform(r, g, b, x, y)
                pixels[offset], pixels[offset + 1], pixels[offset + 2] = clamp8(r), clamp8(g), clamp8(b)

    def adjust(r, g, b, amount=0.0, con=1.0, sat=1.0, tint=(0, 0, 0)):
        r = (((((r - 127.5) * con) + 127.5) + (amount * 255)) + tint[0])
        g = (((((g - 127.5) * con) + 127.5) + (amount * 255)) + tint[1])
        b = (((((b - 127.5) * con) + 127.5) + (amount * 255)) + tint[2])
        luma = (((0.2126 * r) + (0.7152 * g)) + (0.0722 * b))
        return ((luma + ((r - luma) * sat)), (luma + ((g - luma) * sat)), (luma + ((b - luma) * sat)))

    if base != (0.0, 1.0, 1.0):
        color_pass((lambda r, g, b, x, y: adjust(r, g, b, base[0], base[1], base[2])))
    for effect_id, params in effects:
        if effect_id == 'grayscale':
            amount = _clamp(params.get('amount', 1), 0, 1)
            color_pass((lambda r, g, b, x, y: adjust(r, g, b, sat=(1 - amount))))
        elif effect_id == 'sepia':
            amount = _clamp(params.get('amount', 0.75), 0, 1)
            def sepia(r, g, b, x, y):
                sr = (((0.393 * r) + (0.769 * g)) + (0.189 * b))
                sg = (((0.349 * r) + (0.686 * g)) + (0.168 * b))
                sb = (((0.272 * r) + (0.534 * g)) + (0.131 * b))
                return ((r + ((sr - r) * amount)), (g + ((sg - g) * amount)), (b + ((sb - b) * amount)))

            color_pass(sepia)
        elif effect_id in {'cinematic', 'cool_tone', 'dream', 'noir', 'warm_tone'}:
            settings = {'cinematic': (-0.01, 1.16, 0.88, (-3, 1, 5)), 'warm_tone': (0, 1.0, 1.08, (14, 4, -12)), 'cool_tone': (0, 1.04, 0.98, (-7, 2, 15)), 'dream': (0.025, 0.92, 1.08, (5, 2, 8)), 'noir': (-0.025, 1.45, 0.0, (0, 0, 0))}[effect_id]
            amount = _clamp(params.get('amount', 1), 0, 2)
            settings = ((settings[0] * amount), (1 + ((settings[1] - 1) * amount)), max(0, (1 + ((settings[2] - 1) * amount))), tuple(((channel * amount) for channel in settings[3])))
            color_pass((lambda r, g, b, x, y, s=settings: adjust(r, g, b, s[0], s[1], s[2], s[3])))
        elif effect_id == 'teal_amber':
            strength = _clamp(params.get('amount', 0.8), 0, 1.5)
            def teal_amber(r, g, b, x, y):
                luma = ((((0.2126 * r) + (0.7152 * g)) + (0.0722 * b)) / 255.0)
                return ((r + (((22 * luma) - (8 * (1 - luma))) * strength)), (g + (((5 * luma) - (2 * (1 - luma))) * strength)), (b + (((-10 * luma) + (24 * (1 - luma))) * strength)))

            color_pass(teal_amber)
        elif effect_id == 'bleach_bypass':
            amount = _clamp(params.get('amount', 0.8), 0, 1.5)
            color_pass((lambda r, g, b, x, y: adjust(r, g, b, con=(1 + (0.28 * amount)), sat=max(0.15, (1 - (0.62 * amount))))))
        elif effect_id == 'vintage_film':
            amount = _clamp(params.get('amount', 0.75), 0, 1.5)
            def vintage(r, g, b, x, y):
                return (((r * (1 - (0.1 * amount))) + (18 * amount)), ((g * (1 - (0.13 * amount))) + (14 * amount)), ((b * (1 - (0.2 * amount))) + (8 * amount)))

            color_pass(vintage)
        elif effect_id == 'matte_fade':
            amount = _clamp(params.get('amount', 0.7), 0, 1.5)
            color_pass((lambda r, g, b, x, y: adjust(r, g, b, amount=(0.045 * amount), con=(1 - (0.12 * amount)), sat=(1 - (0.12 * amount)))))
        elif effect_id == 'vhs':
            amount = _clamp(params.get('amount', 0.65), 0, 1.5)
            def vhs(r, g, b, x, y):
                noise = (((((x * 73856093) ^ (y * 19349663)) & 255) / 127.5) - 1)
                scan = (-0.08 * amount) if (y % 4) == 0 else 0
                return (((r + (7 * amount)) + ((noise * 4) * amount)), ((g + ((noise * 2) * amount)) + (scan * 255)), (((b + (8 * amount)) + ((noise * 5) * amount)) + (scan * 255)))

            color_pass(vhs)
        elif effect_id == 'film_grain':
            strength = _clamp(params.get('amount', 12), 0, 60)
            def grain(r, g, b, x, y):
                noise = ((((((x * 73856093) ^ (y * 19349663)) ^ ((x * y) * 83492791)) & 255) / 127.5) - 1)
                delta = noise * strength
                return ((r + delta), (g + delta), (b + delta))

            color_pass(grain)
        elif effect_id == 'vignette':
            strength = (_clamp(params.get('amount', 0.55), 0, 1) * 0.75)
            cx, cy = (width - 1) / 2, (height - 1) / 2
            radius = max(1.0, math.sqrt(((cx * cx) + (cy * cy))))
            def vignette(r, g, b, x, y):
                edge = min(1.0, (math.sqrt((((x - cx) ** 2) + ((y - cy) ** 2))) / radius))
                factor = max(0.3, (1.0 - ((strength * edge) * edge)))
                return ((r * factor), (g * factor), (b * factor))

            color_pass(vignette)
        elif effect_id in {'gaussian_blur', 'neon_glow', 'soft_glow'}:
            radius = int(max(1, min(8, round((float(params.get('radius', 3)) / 2.5)))))
            source_bytes = bytes(pixels) if effect_id in {'neon_glow', 'soft_glow'} else None
            shrink = max(2, (radius * 2))
            small = image.scaled(max(1, (width // shrink)), max(1, (height // shrink)), Qt.IgnoreAspectRatio, Qt.SmoothTransformation)
            blurred = small.scaled(width, height, Qt.IgnoreAspectRatio, Qt.SmoothTransformation).convertToFormat(QImage.Format_RGBA8888)
            if effect_id in {'neon_glow', 'soft_glow'}:
                blur_pixels = memoryview(blurred.bits()).cast('B')
                strength = _clamp(params.get('strength', 0.25 if effect_id == 'soft_glow' else 0.38), 0, 1)
                glow_mix = 0.88 if effect_id == 'soft_glow' else 0.66
                glow_gain = 1.4 if effect_id == 'soft_glow' else 1.75
                for y in range(height):
                    row = y * stride
                    for x in range(width):
                        offset = (row + (x * 4))
                        for channel in range(3):
                            pixels[(offset + channel)] = clamp8(((source_bytes[(offset + channel)] * (1 - (glow_mix * strength))) + (blur_pixels[(offset + channel)] * (glow_gain * strength))))
                            continue
                        continue
                    continue
            else:
                image = blurred
                pixels = memoryview(image.bits()).cast('B')
                stride = image.bytesPerLine()
        elif effect_id == 'sharpen':
            strength = _clamp(params.get('amount', 0.65), 0, 2)
            source_bytes = bytes(pixels)
            for y in range(1, (height - 1)):
                for x in range(1, (width - 1)):
                    offset = ((y * stride) + (x * 4))
                    for channel in range(3):
                        neighbors = ((((source_bytes[((offset - 4) + channel)] + source_bytes[((offset + 4) + channel)]) + source_bytes[((offset - stride) + channel)]) + source_bytes[((offset + stride) + channel)]) / 4)
                        pixels[(offset + channel)] = clamp8((source_bytes[(offset + channel)] + ((source_bytes[(offset + channel)] - neighbors) * strength)))
                        continue
                    continue
                continue
        exposure = _clamp(params.get('exposure', 0), -0.3, 0.3)
        extra_contrast = _clamp(params.get('contrast', 1), 0.5, 2)
        extra_saturation = _clamp(params.get('saturation', 1), 0, 2)
        if not (exposure, extra_contrast, extra_saturation) != (0, 1, 1):
            continue
        color_pass((lambda r, g, b, x, y: adjust(r, g, b, exposure, extra_contrast, extra_saturation)))
    if _clamp(swirl_amount, 0, 1) > 0.0001:
        image = _apply_swirl_scalar(image, _clamp(swirl_amount, 0, 1), QImage)
    if reveal_mode in {'diagonal_wipe', 'iris_in', 'iris_out', 'split_wipe', 'wipe_down', 'wipe_left', 'wipe_right', 'wipe_up'}:
        image = _apply_reveal_mask_scalar(image, reveal_mode, _clamp(reveal_amount, 0, 1), QImage)
    if image.size() != original_size:
        image = image.scaled(original_size, Qt.IgnoreAspectRatio, Qt.SmoothTransformation)
    return image

def _apply_preview_image_effects_numpy(source, instances, brightness, contrast, saturation, max_width, np, Qt, QImage, swirl_amount=0.0, reveal_mode='', reveal_amount=1.0):
    """Vectorized preview filters that keep detail without blocking Qt's UI thread."""
    image = source
    if max_width and image.width() > max_width:
        image = image.scaled(max_width, max_width, Qt.KeepAspectRatio, Qt.SmoothTransformation)
    image = image.convertToFormat(QImage.Format_RGBA8888)
    width, height = image.width(), image.height()
    raw = np.frombuffer(image.constBits(), dtype=np.uint8, count=image.sizeInBytes())
    rgba = raw.reshape(height, image.bytesPerLine())[:, :(width * 4)].reshape(height, width, 4)
    pixels = np.ascontiguousarray(rgba.transpose(2, 0, 1), dtype=np.float32)
    rgb, alpha = pixels[:3], pixels[3]
    def adjust(amount=0.0, con=1.0, sat=1.0, tint=(0, 0, 0)):
        values = ((((rgb - 127.5) * con) + 127.5) + (amount * 255))
        values += np.asarray(tint, dtype=np.float32)[:, None, None]
        luma = (((values[0] * 0.2126) + (values[1] * 0.7152)) + (values[2] * 0.0722))
        rgb[:] = (luma + ((values - luma) * sat))

    if (float(brightness), float(contrast), float(saturation)) != (0.0, 1.0, 1.0):
        adjust(float(brightness), float(contrast), float(saturation))
    for row in (instances or []):
        if not isinstance(row, dict):
            continue
        effect_id = row.get('effect_id')
        params = (row.get('params') or {})
        if effect_id == 'grayscale':
            adjust(sat=(1 - _clamp(params.get('amount', 1), 0, 1)))
        elif effect_id == 'sepia':
            amount = _clamp(params.get('amount', 0.75), 0, 1)
            r, g, b = rgb
            toned = np.stack(((((r * 0.393) + (g * 0.769)) + (b * 0.189)), (((r * 0.349) + (g * 0.686)) + (b * 0.168)), (((r * 0.272) + (g * 0.534)) + (b * 0.131))))
            rgb[:] += ((toned - rgb) * amount)
        elif effect_id in {'cinematic', 'cool_tone', 'dream', 'noir', 'warm_tone'}:
            settings = {'cinematic': (-0.01, 1.16, 0.88, (-3, 1, 5)), 'warm_tone': (0, 1.0, 1.08, (14, 4, -12)), 'cool_tone': (0, 1.04, 0.98, (-7, 2, 15)), 'dream': (0.025, 0.92, 1.08, (5, 2, 8)), 'noir': (-0.025, 1.45, 0.0, (0, 0, 0))}[effect_id]
            amount = _clamp(params.get('amount', 1), 0, 2)
            settings = ((settings[0] * amount), (1 + ((settings[1] - 1) * amount)), max(0, (1 + ((settings[2] - 1) * amount))), tuple(((channel * amount) for channel in settings[3])))
            adjust(*settings[:3], tint=settings[3])
        elif effect_id == 'teal_amber':
            amount = _clamp(params.get('amount', 0.8), 0, 1.5)
            luma = ((((rgb[0] * 0.2126) + (rgb[1] * 0.7152)) + (rgb[2] * 0.0722)) / 255.0)
            rgb[0] += (((22 * luma) - (8 * (1 - luma))) * amount)
            rgb[1] += (((5 * luma) - (2 * (1 - luma))) * amount)
            rgb[2] += (((-10 * luma) + (24 * (1 - luma))) * amount)
        elif effect_id == 'bleach_bypass':
            amount = _clamp(params.get('amount', 0.8), 0, 1.5)
            adjust(con=(1 + (0.28 * amount)), sat=max(0.15, (1 - (0.62 * amount))))
        elif effect_id == 'vintage_film':
            amount = _clamp(params.get('amount', 0.75), 0, 1.5)
            rgb *= np.asarray(((1 - (0.1 * amount)), (1 - (0.13 * amount)), (1 - (0.2 * amount))), dtype=np.float32)[:, None, None]
            rgb += (np.asarray((18, 14, 8), dtype=np.float32)[:, None, None] * amount)
        elif effect_id == 'matte_fade':
            amount = _clamp(params.get('amount', 0.7), 0, 1.5)
            adjust((0.045 * amount), (1 - (0.12 * amount)), (1 - (0.12 * amount)))
        elif effect_id == 'vhs':
            amount = _clamp(params.get('amount', 0.65), 0, 1.5)
            yy, xx = np.ogrid[:height, :width]
            noise = (((((xx * 73856093) ^ (yy * 19349663)) & 255).astype(np.float32) / 127.5) - 1)
            rgb[0] += ((7 * amount) + ((noise * 4) * amount))
            rgb[1] += ((noise * 2) * amount)
            rgb[2] += ((8 * amount) + ((noise * 5) * amount))
            rgb[:, ::4] -= (20 * amount)
        elif effect_id == 'film_grain':
            strength = _clamp(params.get('amount', 12), 0, 60)
            yy, xx = np.ogrid[:height, :width]
            noise = ((((xx * 73856093) ^ (yy * 19349663)) ^ ((xx * yy) * 83492791)) & 255)
            rgb += (((noise.astype(np.float32) / 127.5) - 1) * strength)
        elif effect_id == 'vignette':
            strength = (_clamp(params.get('amount', 0.55), 0, 1) * 0.75)
            yy, xx = np.ogrid[:height, :width]
            cx, cy = (width - 1) / 2, (height - 1) / 2
            radius = max(1.0, math.hypot(cx, cy))
            edge = np.minimum(1.0, (np.hypot((xx - cx), (yy - cy)) / radius))
            rgb *= np.maximum(0.3, (1.0 - ((strength * edge) * edge)))
        elif effect_id in {'gaussian_blur', 'neon_glow', 'soft_glow'}:
            radius = int(max(1, min(8, round((float(params.get('radius', 3)) / 2.5)))))
            kernel = ((radius * 2) + 1)
            pad_x = np.pad(rgb, ((0, 0), (0, 0), (radius, radius)), mode='edge')
            horizontal = pad_x[:, :, :width].copy()
            for offset in range(1, kernel):
                horizontal += pad_x[:, :, offset:(offset + width)]
                continue
            horizontal /= kernel
            pad_y = np.pad(horizontal, ((0, 0), (radius, radius), (0, 0)), mode='edge')
            blurred = pad_y[:, :height].copy()
            for offset in range(1, kernel):
                blurred += pad_y[:, offset:(offset + height)]
                continue
            blurred /= kernel
            if effect_id in {'neon_glow', 'soft_glow'}:
                strength = _clamp(params.get('strength', 0.25 if effect_id == 'soft_glow' else 0.38), 0, 1)
                mix = 0.88 if effect_id == 'soft_glow' else 0.66
                gain = 1.4 if effect_id == 'soft_glow' else 1.75
                rgb *= (1 - (mix * strength))
                rgb += (blurred * (gain * strength))
            else:
                rgb[:] = blurred
        elif effect_id == 'sharpen':
            strength = _clamp(params.get('amount', 0.65), 0, 2)
            padded = np.pad(rgb, ((0, 0), (1, 1), (1, 1)), mode='edge')
            neighbors = ((((padded[:, 1:-1, :-2] + padded[:, 1:-1, 2:]) + padded[:, :-2, 1:-1]) + padded[:, 2:, 1:-1]) / 4)
            rgb += ((rgb - neighbors) * strength)
        exposure = _clamp(params.get('exposure', 0), -0.3, 0.3)
        extra_contrast = _clamp(params.get('contrast', 1), 0.5, 2)
        extra_saturation = _clamp(params.get('saturation', 1), 0, 2)
        if (exposure, extra_contrast, extra_saturation) != (0, 1, 1):
            adjust(exposure, extra_contrast, extra_saturation)
    amount = _clamp(swirl_amount, 0, 1)
    if amount > 0.0001:
        yy = np.arange(height, dtype=np.float32)[:, None]
        xx = np.arange(width, dtype=np.float32)[None, :]
        cx, cy = (width - 1) / 2, (height - 1) / 2
        u = ((xx - cx) * (2.0 / max(1, width)))
        v = ((yy - cy) * (2.0 / max(1, height)))
        radius = np.sqrt(((u * u) + (v * v)))
        twist = ((amount * (2.0 * math.pi)) * (np.maximum(0.0, (1.0 - (radius / math.sqrt(2.0)))) ** 2))
        cosine, sine = np.cos(twist), np.sin(twist)
        source_x = np.clip((cx + ((((u * cosine) - (v * sine)) * width) / 2)), 0, (width - 1))
        source_y = np.clip((cy + ((((u * sine) + (v * cosine)) * height) / 2)), 0, (height - 1))
        x0, y0 = np.floor(source_x).astype(np.int32), np.floor(source_y).astype(np.int32)
        x1, y1 = np.minimum((x0 + 1), (width - 1)), np.minimum((y0 + 1), (height - 1))
        wx = (source_x - x0.astype(np.float32))
        wy = (source_y - y0.astype(np.float32))
        top_left, top_right = (y0 * width) + x0, (y0 * width) + x1
        bottom_left, bottom_right = (y1 * width) + x0, (y1 * width) + x1
        left_weight, top_weight = 1 - wx, 1 - wy
        for plane in pixels:
            flat = plane.reshape(-1)
            top = ((flat[top_left] * left_weight) + (flat[top_right] * wx))
            bottom = ((flat[bottom_left] * left_weight) + (flat[bottom_right] * wx))
            plane[:] = ((top * top_weight) + (bottom * wy))
            continue
    if reveal_mode in {'diagonal_wipe', 'iris_in', 'iris_out', 'split_wipe', 'wipe_down', 'wipe_left', 'wipe_right', 'wipe_up'}:
        progress = _clamp(reveal_amount, 0, 1)
        yy = np.arange(height, dtype=np.float32)[:, None]
        xx = np.arange(width, dtype=np.float32)[None, :]
        phase = (progress * (4.0 * math.pi))
        amplitude = (min(width, height) * 0.018)
        if reveal_mode == 'wipe_left':
            boundary = (((1.0 - progress) * width) + (amplitude * np.sin(((((6.0 * math.pi) * yy) / max(1, height)) + phase))))
            distance = np.abs((xx - boundary))
            mask = np.clip(((xx - boundary) + 0.5), 0, 1)
            sample_x = np.clip(np.rint(boundary).astype(np.int32), 0, (width - 1))
            edge_rgb = rgb[:, np.arange(height), sample_x[:, 0]][:, :, None]
        elif reveal_mode == 'wipe_right':
            boundary = ((progress * width) + (amplitude * np.sin(((((6.0 * math.pi) * yy) / max(1, height)) + phase))))
            distance = np.abs((xx - boundary))
            mask = np.clip(((boundary - xx) + 0.5), 0, 1)
            sample_x = np.clip(np.rint(boundary).astype(np.int32), 0, (width - 1))
            edge_rgb = rgb[:, np.arange(height), sample_x[:, 0]][:, :, None]
        elif reveal_mode == 'wipe_up':
            boundary = (((1.0 - progress) * height) + (amplitude * np.sin(((((6.0 * math.pi) * xx) / max(1, width)) + phase))))
            distance = np.abs((yy - boundary))
            mask = np.clip(((yy - boundary) + 0.5), 0, 1)
            sample_y = np.clip(np.rint(boundary).astype(np.int32), 0, (height - 1))
            edge_rgb = rgb[:, sample_y[0, :], np.arange(width)][:, None, :]
        elif reveal_mode == 'wipe_down':
            boundary = ((progress * height) + (amplitude * np.sin(((((6.0 * math.pi) * xx) / max(1, width)) + phase))))
            distance = np.abs((yy - boundary))
            mask = np.clip(((boundary - yy) + 0.5), 0, 1)
            sample_y = np.clip(np.rint(boundary).astype(np.int32), 0, (height - 1))
            edge_rgb = rgb[:, sample_y[0, :], np.arange(width)][:, None, :]
        elif reveal_mode == 'split_wipe':
            cx = ((width - 1) / 2)
            boundary = ((progress * width) / 2)
            distance = np.abs((np.abs((xx - cx)) - boundary))
            mask = np.clip(((boundary - np.abs((xx - cx))) + 0.5), 0, 1)
            sample_x = np.where(xx < cx, (cx - boundary), (cx + boundary))
            sample_x = np.clip(np.rint(sample_x).astype(np.int32), 0, (width - 1))
            edge_rgb = rgb[:, :, sample_x[0]]
        elif reveal_mode == 'diagonal_wipe':
            diagonal = ((((xx + 0.5) / max(1, width)) + ((yy + 0.5) / max(1, height))) * 0.5)
            distance = ((np.abs((diagonal - progress)) * min(width, height)) * math.sqrt(2))
            mask = np.clip(((((progress - diagonal) * min(width, height)) * math.sqrt(2)) + 0.5), 0, 1)
            edge_rgb = rgb
        else:
            cx, cy = (width - 1) / 2, (height - 1) / 2
            u = ((xx - cx) * (2.0 / max(1, width)))
            v = ((yy - cy) * (2.0 / max(1, height)))
            radius = (np.sqrt(((u * u) + (v * v))) / math.sqrt(2.0))
            if reveal_mode == 'iris_out':
                boundary_radius = 1.0 - progress
                distance = ((np.abs((radius - boundary_radius)) * min(width, height)) / math.sqrt(2.0))
                mask = np.clip(((((radius - boundary_radius) * min(width, height)) / math.sqrt(2.0)) + 0.5), 0, 1)
            else:
                angle = np.arctan2(v, u)
                boundary_radius = (progress + (0.012 * np.sin(((8.0 * angle) - phase))))
                distance = ((np.abs((boundary_radius - radius)) * min(width, height)) / math.sqrt(2.0))
                mask = np.clip(((((boundary_radius - radius) * min(width, height)) / math.sqrt(2.0)) + 0.5), 0, 1)
            radial_scale = (boundary_radius / np.maximum(radius, 0.0001))
            sample_x = np.clip(np.rint((cx + ((xx - cx) * radial_scale))).astype(np.int32), 0, (width - 1))
            sample_y = np.clip(np.rint((cy + ((yy - cy) * radial_scale))).astype(np.int32), 0, (height - 1))
            edge_rgb = np.take(rgb.reshape(3, -1), ((sample_y * width) + sample_x), axis=1)
            if progress >= 1.0:
                mask.fill(1.0)
            elif progress <= 0.0 and reveal_mode == 'iris_in':
                mask.fill(0.0)
        alpha *= mask
        if 0.0 < progress < 1.0:
            sigma = max(1.0, (min(width, height) * 0.006))
            glow = np.exp((-2.0 * ((distance / sigma) ** 2)))
            strength = glow * 0.96
            rgb[:] = ((rgb * (1 - strength)) + (edge_rgb * strength))
            np.maximum(alpha, (glow * 255.0), out=alpha)
    np.clip(rgb, 0, 255, out=rgb)
    if reveal_mode in {'wipe_left', 'wipe_right'} and not instances and (brightness, contrast, saturation) == (0.0, 1.0, 1.0) and amount <= 0.0001:
        np.rint(pixels, out=pixels)
    output = np.ascontiguousarray(pixels.transpose(1, 2, 0), dtype=np.uint8)
    result = QImage(output.data, width, height, (width * 4), QImage.Format_RGBA8888).copy()
    if result.size() != source.size():
        result = result.scaled(source.size(), Qt.IgnoreAspectRatio, Qt.SmoothTransformation)
    return result

def _apply_horizontal_wipe(source, mode, progress, QImage):
    """Mask whole rows in slices and shade only the pixels near the moving edge."""
    image = source.convertToFormat(QImage.Format_RGBA8888)
    width, height = image.width(), image.height()
    stride = image.bytesPerLine()
    original = bytes(memoryview(image.bits()).cast('B'))
    output = bytearray(original)
    reveal_from_right = mode == 'wipe_left'
    direction = 1 if reveal_from_right else -1
    offset = (((1.0 - progress) if reveal_from_right else progress) * width)
    phase = ((progress * 4) * math.pi)
    amplitude = (min(width, height) * 0.018)
    sigma = max(1.0, (min(width, height) * 0.006))
    band = math.ceil((3 * sigma))
    show_glow = 0 < progress < 1
    for y in range(height):
        row = y * stride
        boundary = (offset + (amplitude * math.sin(((((6 * math.pi) * y) / height) + phase))))
        left = min(width, max(0, math.ceil((boundary - band))))
        right = min(width, max(left, (math.floor((boundary + band)) + 1)))
        if reveal_from_right:
            output[(row + 3):(row + (left * 4)):4] = bytes(left)
        else:
            output[((row + (right * 4)) + 3):(row + (width * 4)):4] = bytes((width - right))
        edge = (row + (max(0, min((width - 1), round(boundary))) * 4))
        for x in range(left, right):
            cursor = (row + (x * 4))
            delta = x - boundary
            coverage = min(1.0, max(0.0, ((direction * delta) + 0.5)))
            output[(cursor + 3)] = round((original[(cursor + 3)] * coverage))
            if show_glow:
                glow = math.exp((-2 * ((delta / sigma) ** 2)))
                strength = glow * 0.96
                for channel in range(3):
                    output[(cursor + channel)] = round(((original[(cursor + channel)] * (1 - strength)) + (original[(edge + channel)] * strength)))
                    continue
                output[(cursor + 3)] = max(output[(cursor + 3)], round((glow * 255)))
    return QImage(bytes(output), width, height, stride, QImage.Format_RGBA8888).copy()

def _apply_reveal_mask_scalar(source, mode, progress, QImage):
    if mode in {'wipe_left', 'wipe_right'}:
        return _apply_horizontal_wipe(source, mode, progress, QImage)
    image = source.convertToFormat(QImage.Format_RGBA8888)
    width, height = image.width(), image.height()
    stride = image.bytesPerLine()
    source_bytes = bytes(memoryview(image.bits()).cast('B'))
    output = bytearray(source_bytes)
    phase = ((progress * 4) * math.pi)
    amplitude = (min(width, height) * 0.018)
    sigma = max(1.0, (min(width, height) * 0.006))
    for y in range(height):
        for x in range(width):
            cx, cy = (width - 1) / 2, (height - 1) / 2
            if mode == 'wipe_up':
                boundary = (((1 - progress) * height) + (amplitude * math.sin(((((6 * math.pi) * x) / max(1, width)) + phase))))
                distance, coverage = abs((y - boundary)), _clamp(((y - boundary) + 0.5), 0, 1)
                sample_x, sample_y = x, max(0, min((height - 1), round(boundary)))
            elif mode == 'wipe_down':
                boundary = ((progress * height) + (amplitude * math.sin(((((6 * math.pi) * x) / max(1, width)) + phase))))
                distance, coverage = abs((y - boundary)), _clamp(((boundary - y) + 0.5), 0, 1)
                sample_x, sample_y = x, max(0, min((height - 1), round(boundary)))
            elif mode == 'split_wipe':
                boundary = ((progress * width) / 2)
                distance = abs((abs((x - cx)) - boundary))
                coverage = _clamp(((boundary - abs((x - cx))) + 0.5), 0, 1)
                sample_x, sample_y = max(0, min((width - 1), round((cx - boundary) if x < cx else (cx + boundary)))), y
            elif mode == 'diagonal_wipe':
                diagonal = ((((x + 0.5) / max(1, width)) + ((y + 0.5) / max(1, height))) * 0.5)
                distance = ((abs((diagonal - progress)) * min(width, height)) * math.sqrt(2))
                coverage = _clamp(((((progress - diagonal) * min(width, height)) * math.sqrt(2)) + 0.5), 0, 1)
                sample_x, sample_y = x, y
            else:
                u, v = ((x - cx) * 2) / max(1, width), ((y - cy) * 2) / max(1, height)
                radius = (math.sqrt(((u * u) + (v * v))) / math.sqrt(2))
                if mode == 'iris_out':
                    boundary = 1 - progress
                    distance = ((abs((radius - boundary)) * min(width, height)) / math.sqrt(2))
                    coverage = _clamp(((((radius - boundary) * min(width, height)) / math.sqrt(2)) + 0.5), 0, 1)
                else:
                    boundary = (progress + (0.012 * math.sin(((8 * math.atan2(v, u)) - phase))))
                    distance = ((abs((boundary - radius)) * min(width, height)) / math.sqrt(2))
                    coverage = _clamp(((((boundary - radius) * min(width, height)) / math.sqrt(2)) + 0.5), 0, 1)
                radial_scale = (boundary / max(radius, 0.0001))
                sample_x = max(0, min((width - 1), round((cx + ((x - cx) * radial_scale)))))
                sample_y = max(0, min((height - 1), round((cy + ((y - cy) * radial_scale)))))
                if progress >= 1:
                    coverage = 1.0
                elif progress <= 0 and mode == 'iris_in':
                    coverage = 0.0
            offset = (((y * stride) + (x * 4)) + 3)
            output[offset] = round((source_bytes[offset] * coverage))
            if not 0 < progress < 1:
                continue
            glow = math.exp((-2 * ((distance / sigma) ** 2)))
            color_offset, sample_offset = (y * stride) + (x * 4), (sample_y * stride) + (sample_x * 4)
            strength = glow * 0.96
            for channel in range(3):
                output[(color_offset + channel)] = round(((source_bytes[(color_offset + channel)] * (1 - strength)) + (source_bytes[(sample_offset + channel)] * strength)))
            output[offset] = max(output[offset], round((glow * 255)))
    return QImage(bytes(output), width, height, stride, QImage.Format_RGBA8888).copy()

def _apply_swirl_scalar(source, amount, QImage):
    """Twist the whole image in place, tapering the warp toward its corners."""
    image = source.convertToFormat(QImage.Format_RGBA8888)
    width, height = image.width(), image.height()
    stride = image.bytesPerLine()
    original = bytes(memoryview(image.bits()).cast('B'))
    output = bytearray(original)
    cx, cy = (width - 1) / 2, (height - 1) / 2
    sx_scale, sy_scale = max(1, width) / 2, max(1, height) / 2
    for y in range(height):
        v = ((y - cy) / sy_scale)
        for x in range(width):
            u = ((x - cx) / sx_scale)
            radius_sq = ((u * u) + (v * v))
            radius = math.sqrt(radius_sq)
            angle = (((amount * 2) * math.pi) * (max(0.0, (1 - (radius / math.sqrt(2.0)))) ** 2))
            cosine, sine = math.cos(angle), math.sin(angle)
            source_x = max(0.0, min((width - 1), (cx + (((u * cosine) - (v * sine)) * sx_scale))))
            source_y = max(0.0, min((height - 1), (cy + (((u * sine) + (v * cosine)) * sy_scale))))
            x0, y0 = int(source_x), int(source_y)
            x1, y1 = min((x0 + 1), (width - 1)), min((y0 + 1), (height - 1))
            wx, wy = source_x - x0, source_y - y0
            out_offset = ((y * stride) + (x * 4))
            for channel in range(4):
                p00 = original[(((y0 * stride) + (x0 * 4)) + channel)]
                p10 = original[(((y0 * stride) + (x1 * 4)) + channel)]
                p01 = original[(((y1 * stride) + (x0 * 4)) + channel)]
                p11 = original[(((y1 * stride) + (x1 * 4)) + channel)]
                output[(out_offset + channel)] = round((((((p00 * (1 - wx)) * (1 - wy)) + ((p10 * wx) * (1 - wy))) + ((p01 * (1 - wx)) * wy)) + ((p11 * wx) * wy)))
    result = QImage(bytes(output), width, height, stride, QImage.Format_RGBA8888)
    return result.copy()

def _clamp(value: float, low: float, high: float) -> float:
    """Keep edited or imported effect parameters finite and inside safe limits."""
    try:
        number = float(value)
    except (TypeError, ValueError, OverflowError):
        number = low
    if not math.isfinite(number):
        number = low
    return max(low, min(high, number))

def ease(progress: float, name: str = 'smooth') -> float:
    """Return a normalized easing value in [0, 1]."""
    t = _clamp(progress, 0.0, 1.0)
    if name == 'linear':
        return t
    if name == 'ease_in':
        return t * t
    if name == 'ease_out':
        return (1.0 - ((1.0 - t) ** 2))
    if name == 'ease_in_out':
        return (((3 * t) * t) - (((2 * t) * t) * t))
    return ((t * t) * (3 - (2 * t)))

def evaluate_object_effect(effect_id: str, progress: float, params: Mapping[str, Any] | None = None) -> dict[str, float]:
    """Evaluate a built-in object effect to neutral transform/opacity values."""
    if effect_id not in {effect.id for effect in MOTION_EFFECTS}:
        raise ValueError(f"Hiệu ứng đối tượng không hỗ trợ: {effect_id}")
    p = dict(params) if isinstance(params, Mapping) else {}
    t = ease((_clamp(progress, 0, 1) ** _clamp(p.get('tempo', 1), 0.3, 3)), str(p.get('easing', 'smooth')))
    distance = _clamp(p.get('distance', 0.12), 0.0, 2.0)
    result = {'opacity': 1.0, 'scale': 1.0, 'rotation': 0.0, 'x': 0.0, 'y': 0.0, 'blur': 0.0, 'saturation': 1.0}
    if effect_id == 'fade_in':
        result['opacity'] = t
    elif effect_id == 'fade_out':
        result['opacity'] = (1.0 - t)
    elif effect_id == 'zoom_in':
        result['scale'] = (_clamp(p.get('from_scale', 0.7), 0.05, 5.0) + ((1.0 - _clamp(p.get('from_scale', 0.7), 0.05, 5.0)) * t))
    elif effect_id == 'zoom_out':
        result['scale'] = (1.0 + ((_clamp(p.get('to_scale', 0.7), 0.05, 5.0) - 1.0) * t))
    elif effect_id == 'slide_left':
        result['x'] = (distance * (1.0 - t))
    elif effect_id == 'slide_right':
        result['x'] = ((-distance) * (1.0 - t))
    elif effect_id == 'slide_up':
        result['y'] = (distance * (1.0 - t))
    elif effect_id == 'slide_down':
        result['y'] = ((-distance) * (1.0 - t))
    elif effect_id == 'rotate_in':
        result['rotation'] = (_clamp(p.get('degrees', -12.0), -360.0, 360.0) * (1.0 - t))
    elif effect_id == 'blur_in':
        result['opacity'] = t
        result['scale'] = (0.94 + (0.06 * t))
    elif effect_id == 'pop_in':
        overshoot = (1.0 + ((0.12 * math.sin((math.pi * t))) * (1.0 - t)))
        result['scale'] = (_clamp(p.get('from_scale', 0.25), 0.05, 5.0) + (((1.0 - _clamp(p.get('from_scale', 0.25), 0.05, 5.0)) * t) * overshoot))
    elif effect_id == 'bounce_in':
        damping = _clamp(p.get('damping', 5.0), 1.0, 14.0)
        oscillation = (math.exp(((-damping) * t)) * math.cos((10.0 * t)))
        result['scale'] = _clamp((1.0 - (oscillation * (1.0 - t))), 0.05, 5.0)
    elif effect_id == 'pulse':
        result['scale'] = (1.0 + (_clamp(p.get('amount', 0.06), 0.0, 0.5) * math.sin(((2.0 * math.pi) * t))))
    elif effect_id == 'shake':
        result['x'] = (_clamp(p.get('amount', 0.015), 0.0, 0.2) * math.sin(((6.0 * math.pi) * t)))
        result['rotation'] = (_clamp(p.get('degrees', 2.0), 0.0, 30.0) * math.sin(((6.0 * math.pi) * t)))
    elif effect_id == 'float':
        result['y'] = (_clamp(p.get('amount', 0.02), 0.0, 0.2) * math.sin(((2.0 * math.pi) * t)))
    elif effect_id == 'elastic_in':
        result['scale'] = (1.0 - ((0.14 * math.exp((-7.0 * t))) * math.cos((12.0 * t))))
    elif effect_id == 'swing_in':
        result['rotation'] = ((18.0 * math.sin((((1.0 - t) * math.pi) / 2.0))) * (1.0 - t))
    elif effect_id == 'grayscale':
        result['saturation'] = 0.0
    elif effect_id == 'sepia':
        result['saturation'] = _clamp(p.get('saturation', 0.35), 0.0, 1.0)
    elif effect_id == 'vignette':
        result['vignette'] = _clamp(p.get('amount', 0.35), 0.0, 1.0)
    intensity = _clamp(p.get('intensity', 1), 0, 2)
    for key, neutral in (('opacity', 1), ('scale', 1), ('rotation', 0), ('x', 0), ('y', 0)):
        result[key] = (neutral + ((result[key] - neutral) * intensity))
    arc = math.sin((math.pi * t))
    result['x'] += (_clamp(p.get('drift_x', 0), -0.5, 0.5) * arc)
    result['y'] += (_clamp(p.get('drift_y', 0), -0.5, 0.5) * arc)
    result['opacity'] = _clamp(result['opacity'], 0, 1)
    result['scale'] = _clamp(result['scale'], 0.05, 5)
    return result

def evaluate_transition(effect_id: str, progress: float, easing: str = 'smooth') -> TransitionFrame:
    """Evaluate entry and exit transforms for a clip-local transition."""
    if effect_id not in {effect.id for effect in TRANSITIONS}:
        raise ValueError(f"Chuyển cảnh không hỗ trợ: {effect_id}")
    t = ease(progress, easing)
    frame = TransitionFrame(t, (1.0 - t), t)
    if effect_id == 'fade_black':
        outgoing = (1.0 - min(1.0, (t * 2.0)))
        incoming = max(0.0, ((t - 0.5) * 2.0))
        return TransitionFrame(t, outgoing, incoming)
    if effect_id == 'whip_left':
        return TransitionFrame(t, 1.0, 1.0, outgoing_x=(-t), incoming_x=(1.0 - t), outgoing_rotation=(-9.0 * t), incoming_rotation=(9.0 * (1.0 - t)))
    if effect_id == 'whip_right':
        return TransitionFrame(t, 1.0, 1.0, outgoing_x=t, incoming_x=(t - 1.0), outgoing_rotation=(9.0 * t), incoming_rotation=(-9.0 * (1.0 - t)))
    if effect_id == 'camera_roll':
        return TransitionFrame(t, (1.0 - t), t, incoming_scale=(0.78 + (0.22 * t)), outgoing_rotation=(45.0 * t), incoming_rotation=(-45.0 * (1.0 - t)))
    if effect_id == 'snap_zoom':
        snap = math.sin((math.pi * t))
        return TransitionFrame(t, (1.0 - t), t, outgoing_scale=(1.0 + (1.0 * snap)), incoming_scale=((0.34 + (0.66 * t)) + (0.24 * snap)))
    if effect_id.startswith('wipe_'):
        direction = effect_id.removeprefix('wipe_')
        if direction == 'left':
            return TransitionFrame(t, 1.0, 1.0, incoming_x=(0.12 * (1.0 - t)), wipe=direction)
        if direction == 'right':
            return TransitionFrame(t, 1.0, 1.0, incoming_x=(-0.12 * (1.0 - t)), wipe=direction)
        if direction == 'up':
            return TransitionFrame(t, 1.0, 1.0, incoming_y=(0.12 * (1.0 - t)), wipe=direction)
        return TransitionFrame(t, 1.0, 1.0, incoming_y=(-0.12 * (1.0 - t)), wipe=direction)
    if effect_id == 'push_left':
        return TransitionFrame(t, 1.0, 1.0, outgoing_x=(-t), incoming_x=(1.0 - t))
    if effect_id == 'push_right':
        return TransitionFrame(t, 1.0, 1.0, outgoing_x=t, incoming_x=(t - 1.0))
    if effect_id == 'zoom_through':
        snap = math.sin((math.pi * t))
        return TransitionFrame(t, (1.0 - t), t, incoming_scale=((0.36 + (0.64 * t)) + (0.22 * snap)), outgoing_scale=(1.0 + (0.38 * snap)))
    if effect_id == 'spin':
        return TransitionFrame(t, (1.0 - t), t, outgoing_x=(-0.08 * t), incoming_x=(0.08 * (1.0 - t)), incoming_scale=(0.8 + (0.2 * t)), outgoing_rotation=(90.0 * t), incoming_rotation=(-90.0 * (1.0 - t)))
    if effect_id == 'blur_dissolve':
        return TransitionFrame(t, (1.0 - t), t, incoming_scale=(0.96 + (0.04 * t)))
    if effect_id == 'flash_white':
        incoming = 0.0 if t < 0.45 else min(1.0, ((t - 0.45) / 0.2))
        outgoing = 1.0 if t < 0.4 else max(0.0, (1.0 - ((t - 0.4) / 0.2)))
        return TransitionFrame(t, outgoing, incoming)
    if effect_id == 'vertical_push':
        return TransitionFrame(t, 1.0, 1.0, outgoing_y=(-t), incoming_y=(1.0 - t))
    if effect_id == 'iris_in':
        return TransitionFrame(t, (1.0 - t), t, wipe=effect_id)
    if effect_id == 'iris_out':
        return TransitionFrame(t, (1.0 - t), t, wipe=effect_id)
    if effect_id == 'spin_zoom':
        spin = math.sin((math.pi * t))
        return TransitionFrame(t, (1.0 - t), t, incoming_scale=((0.34 + (0.66 * t)) + (0.18 * spin)), outgoing_scale=(1.0 + (0.3 * spin)), outgoing_rotation=(32.0 * t), incoming_rotation=(-32.0 * (1.0 - t)))
    if effect_id == 'parallax':
        return TransitionFrame(t, (1.0 - t), t, outgoing_x=(-0.06 * t), incoming_x=(0.06 * (1.0 - t)), incoming_scale=(0.94 + (0.06 * t)), wipe=effect_id)
    return frame

def evaluate_edge_transition(effect_id: str, progress: float, edge: str, params: Mapping[str, Any] | None = None) -> dict[str, float]:
    """Return a visible, bounded transform for one clip edge.

    Values are relative to the clip's own position, size, rotation and opacity.
    The same evaluated values are baked into keyframes used by preview and export.
    """
    if edge not in ('in', 'out'):
        raise ValueError('Cạnh chuyển cảnh không hợp lệ')
    p = params if isinstance(params, Mapping) else {}
    warped = (_clamp(progress, 0, 1) ** _clamp(p.get('curve', 1), 0.3, 3))
    stationary_ids = {'blur_dissolve', 'crossfade', 'diagonal_wipe', 'fade_black', 'flash_white', 'iris_in', 'iris_out', 'parallax', 'slide_down', 'slide_left', 'slide_right', 'slide_up', 'split_wipe', 'vertical_push', 'wipe_down', 'wipe_left', 'wipe_right', 'wipe_up', 'zoom_through'}
    if effect_id in stationary_ids:
        if effect_id in {'slide_down', 'slide_left', 'slide_right', 'slide_up', 'vertical_push', 'wipe_down', 'wipe_left', 'wipe_right', 'wipe_up'}:
            return {'opacity': 1.0, 'scale': 1.0, 'rotation': 0.0, 'x': 0.0, 'y': 0.0,
                    'reveal': warped if edge == 'in' else 1.0}
        if effect_id in {'iris_in', 'iris_out'}:
            twist = (_clamp(p.get('twist_degrees', 360), 0, 360) / 360.0)
            return {'opacity': 1.0, 'scale': 1.0, 'rotation': 0.0, 'x': 0.0, 'y': 0.0,
                    'reveal': warped if edge == 'in' else 1.0,
                    'swirl': (1.0 - warped) * twist if edge == 'in' and effect_id == 'iris_in' else 0.0}
        if effect_id in {'fade_black', 'flash_white'}:
            return {'opacity': 1.0 if edge == 'out' else warped, 'scale': 1.0, 'rotation': 0.0, 'x': 0.0, 'y': 0.0}
        if effect_id in {'diagonal_wipe', 'split_wipe'}:
            return {'opacity': 1.0, 'scale': 1.0, 'rotation': 0.0, 'x': 0.0, 'y': 0.0,
                    'reveal': warped if edge == 'in' else 1.0}
        return {'opacity': 1.0 if edge == 'out' else warped, 'scale': 1.0, 'rotation': 0.0, 'x': 0.0, 'y': 0.0}
    if effect_id in {effect.id for effect in MOTION_EFFECTS}:
        if effect_id not in FRAME_MOVEMENT_TRANSITIONS:
            return {'opacity': 1.0 if edge == 'out' else warped, 'scale': 1.0, 'rotation': 0.0, 'x': 0.0, 'y': 0.0}
        exit_curve = effect_id in ('fade_out', 'zoom_out')
        local_progress = (1.0 - warped) if (edge == 'out') != exit_curve else warped
        motion = evaluate_object_effect(effect_id, local_progress, p)
        values = {key: motion[key] for key in ('opacity', 'x', 'y', 'scale', 'rotation')}
        values['opacity'] = (_clamp(values['opacity'], 0, 1) ** _clamp(p.get('fade', 1), 0.3, 3))
        values['scale'] += (_clamp(p.get('zoom', 0), -0.4, 0.4) * math.sin((math.pi * warped)))
        return {key: _clamp(value, -2.0 if key in ('x', 'y') else -360.0 if key == 'rotation' else 0.0, 2.0 if key in ('x', 'y') else 360.0 if key == 'rotation' else 5.0 if key == 'scale' else 1.0) for key, value in values.items()}
    frame = evaluate_transition(effect_id, warped)
    entering = edge == 'in'
    values = {'opacity': frame.incoming_opacity if entering else frame.outgoing_opacity, 'x': frame.incoming_x if entering else frame.outgoing_x, 'y': frame.incoming_y if entering else frame.outgoing_y, 'scale': frame.incoming_scale if entering else frame.outgoing_scale, 'rotation': frame.incoming_rotation if entering else frame.outgoing_rotation}
    t = frame.progress
    if effect_id.startswith('wipe_'):
        direction = effect_id.removeprefix('wipe_')
        distance = (1.0 - t) if entering else t
        axis = 'x' if direction in ('left', 'right') else 'y'
        sign = -1.0 if direction in ('right', 'down') else 1.0
        values[axis] = ((sign * distance) * (-1.0 if not entering else 1.0))
        values['opacity'] = t if entering else 1.0 - t
    elif effect_id == 'flash_white':
        values['opacity'] = 1.0 if not entering else t
    elif effect_id == 'blur_dissolve':
        values['opacity'] = t if entering else 1.0 - t
    elif effect_id == 'parallax':
        values['opacity'] = t if entering else 1.0 - t
    fade = _clamp(p.get('fade', 1), 0.3, 3)
    values['opacity'] = (_clamp(values['opacity'], 0, 1) ** fade)
    values['scale'] += (_clamp(p.get('zoom', 0), -0.4, 0.4) * math.sin((math.pi * t)))
    return {key: _clamp(value, -2.0 if key in ('x', 'y') else -360.0 if key == 'rotation' else 0.0, 2.0 if key in ('x', 'y') else 360.0 if key == 'rotation' else 5.0 if key == 'scale' else 1.0) for key, value in values.items()}

def build_video_filter_chain(effect_ids: list[str], params: Mapping[str, Mapping[str, Any]] | None = None) -> str:
    """Build allowlisted FFmpeg video filters with clamped numeric parameters."""
    options = params if isinstance(params, Mapping) else {}
    filters = []
    for effect_id in effect_ids:
        candidate = options.get(effect_id, {})
        p = candidate if isinstance(candidate, Mapping) else {}
        if effect_id == 'grayscale':
            filters.append(f"hue=s={(1 - _clamp(p.get('amount', 1), 0, 1)):.3f}")
        elif effect_id == 'sepia':
            amount = _clamp(p.get('amount', 0.75), 0.0, 1.0)
            filters.append(f"colorchannelmixer=rr={(1 - (0.607 * amount)):.4f}:rg={(0.769 * amount):.4f}:rb={(0.189 * amount):.4f}:gr={(0.349 * amount):.4f}:gg={(1 - (0.314 * amount)):.4f}:gb={(0.168 * amount):.4f}:br={(0.272 * amount):.4f}:bg={(0.534 * amount):.4f}:bb={(1 - (0.869 * amount)):.4f}")
        elif effect_id == 'vignette':
            filters.append(f"vignette=angle={(_clamp(p.get('amount', 0.55), 0.0, 1.0) * 0.8):.3f}")
        elif effect_id == 'cinematic':
            amount = _clamp(p.get('amount', 1), 0, 2)
            filters.append(f"eq=contrast={(1 + (0.16 * amount)):.3f}:saturation={(1 - (0.12 * amount)):.3f}:gamma={(1 - (0.02 * amount)):.3f},colorbalance=rs={(-0.02 * amount):.3f}:gs={(0.01 * amount):.3f}:bs={(0.04 * amount):.3f}")
        elif effect_id == 'soft_glow':
            sigma = _clamp(p.get('radius', 12), 1, 40)
            strength = _clamp(p.get('strength', 0.25), 0, 1)
            filters.append(f"gblur=sigma={max(0.01, (((sigma / 5) * strength) / 0.25)):.2f},eq=brightness={(strength * 0.08):.3f}:saturation={(1 + ((0.08 * strength) / 0.25)):.3f}")
        elif effect_id == 'film_grain':
            filters.append(f"noise=alls={_clamp(p.get('amount', 12), 0, 60):.1f}:allf=t+u")
        elif effect_id == 'sharpen':
            amount = _clamp(p.get('amount', 0.65), 0.0, 2.0)
            filters.append(f"unsharp=5:5:{amount:.3f}:5:5:0")
        elif effect_id == 'gaussian_blur':
            filters.append(f"gblur=sigma={_clamp(p.get('radius', 4), 0, 30):.2f}")
        elif effect_id == 'warm_tone':
            amount = _clamp(p.get('amount', 1), 0, 2)
            filters.append(f"colorbalance=rs={(0.08 * amount):.3f}:gs={(0.02 * amount):.3f}:bs={(-0.06 * amount):.3f},eq=saturation={(1 + (0.08 * amount)):.3f}")
        elif effect_id == 'cool_tone':
            amount = _clamp(p.get('amount', 1), 0, 2)
            filters.append(f"colorbalance=rs={(-0.04 * amount):.3f}:gs={(0.01 * amount):.3f}:bs={(0.08 * amount):.3f}")
        elif effect_id == 'dream':
            amount = _clamp(p.get('amount', 1), 0, 2)
            filters.append(f"gblur=sigma={max(0.01, (1.2 * amount)):.3f},eq=contrast={(1 - (0.08 * amount)):.3f}:brightness={(0.025 * amount):.3f}:saturation={(1 + (0.08 * amount)):.3f}")
        elif effect_id == 'noir':
            amount = _clamp(p.get('amount', 1), 0, 2)
            filters.append(f"hue=s={max(0, (1 - amount)):.3f},eq=contrast={(1 + (0.45 * amount)):.3f}:brightness={(-0.03 * amount):.3f}")
        elif effect_id == 'teal_amber':
            amount = _clamp(p.get('amount', 0.8), 0, 1.5)
            filters.append(f"colorbalance=rs={(0.045 * amount):.3f}:gs={(0.008 * amount):.3f}:bs={(-0.035 * amount):.3f}:rm={(0.018 * amount):.3f}:bm={(-0.018 * amount):.3f},eq=contrast={(1 + (0.05 * amount)):.3f}")
        elif effect_id == 'bleach_bypass':
            amount = _clamp(p.get('amount', 0.8), 0, 1.5)
            filters.append(f"hue=s={max(0.15, (1 - (0.62 * amount))):.3f},eq=contrast={(1 + (0.28 * amount)):.3f}")
        elif effect_id == 'vintage_film':
            amount = _clamp(p.get('amount', 0.75), 0, 1.5)
            filters.append(f"colorbalance=rs={(0.055 * amount):.3f}:gs={(0.025 * amount):.3f}:bs={(-0.04 * amount):.3f},eq=brightness={(0.018 * amount):.3f}:contrast={(1 - (0.08 * amount)):.3f}:saturation={(1 - (0.12 * amount)):.3f}")
        elif effect_id == 'neon_glow':
            radius = _clamp(p.get('radius', 14), 1, 40)
            strength = _clamp(p.get('strength', 0.38), 0, 1)
            filters.append(f"gblur=sigma={max(0.1, ((radius / 7) * strength)):.2f},eq=brightness={(strength * 0.045):.3f}:saturation={(1 + (strength * 0.28)):.3f}")
        elif effect_id == 'matte_fade':
            amount = _clamp(p.get('amount', 0.7), 0, 1.5)
            filters.append(f"eq=brightness={(0.035 * amount):.3f}:contrast={(1 - (0.12 * amount)):.3f}:saturation={(1 - (0.12 * amount)):.3f}")
        elif effect_id == 'vhs':
            amount = _clamp(p.get('amount', 0.65), 0, 1.5)
            filters.append(f"eq=contrast={(1 + (0.08 * amount)):.3f}:saturation={(1 - (0.12 * amount)):.3f},colorbalance=rs={(0.025 * amount):.3f}:bs={(-0.025 * amount):.3f},noise=alls={(4 + (8 * amount)):.1f}:allf=t+u")
        elif effect_id not in {'blur_in', 'bounce_in', 'elastic_in', 'fade_in', 'fade_out', 'float', 'pop_in', 'pulse', 'rotate_in', 'shake', 'slide_down', 'slide_left', 'slide_right', 'slide_up', 'swing_in', 'zoom_in', 'zoom_out'}:
            raise ValueError(f"Hiệu ứng hình ảnh không hỗ trợ: {effect_id}")
        if effect_id in {effect.id for effect in VIDEO_EFFECTS}:
            exposure = _clamp(p.get('exposure', 0), -0.3, 0.3)
            extra_contrast = _clamp(p.get('contrast', 1), 0.5, 2)
            extra_saturation = _clamp(p.get('saturation', 1), 0, 2)
            if not (exposure, extra_contrast, extra_saturation) != (0, 1, 1):
                continue
            filters.append(f"eq=brightness={exposure:.3f}:contrast={extra_contrast:.3f}:saturation={extra_saturation:.3f}")
    return ','.join(filters)

def layer_gain_filter(gain: float) -> str:
    if gain == 1.0:
        return ''
    limiter = ',alimiter=limit=0.90:level=disabled:latency=1' if gain > 1.0 else ''
    return f",volume={gain:.6f}{limiter}"

def build_audio_filter_chain(effect_ids: list[str], duration: float, params: Mapping[str, Mapping[str, Any]] | None = None, base_volume: float = 1.0, tuning: Mapping[str, Any] | None = None) -> str:
    """Build clip tuning and explicit audio effects as separate filter stages."""
    options = params if isinstance(params, Mapping) else {}
    basic = tuning if isinstance(tuning, Mapping) else {}
    duration = _clamp(duration, 0.01, 86400.0)
    filters = [f"volume={_clamp(base_volume, 0.0, 8.0):.4f}"]
    pitch = _clamp(basic.get('pitch', 0), -8, 8)
    if pitch:
        factor = (2.0 ** (abs(pitch) / 12.0))
        signed_factor = factor if pitch > 0 else (1.0 / factor)
        filters.extend([f"asetrate=44100*{signed_factor:.6f}", 'aresample=44100', f"atempo={(1.0 / signed_factor):.6f}"])
    bass_db = _clamp(basic.get('bass_db', 0), -12, 12)
    treble_db = _clamp(basic.get('treble_db', 0), -12, 12)
    reverb = _clamp(basic.get('reverb', 0), 0, 1)
    compression = _clamp(basic.get('compression', 0), 0, 100)
    if bass_db:
        filters.append(f"bass=g={bass_db:.2f}:f=120")
    if treble_db:
        filters.append(f"treble=g={treble_db:.2f}:f=5000")
    if reverb:
        filters.append(f"aecho=0.8:0.9:40|80|120:{reverb:.3f}|{(reverb * 0.7):.3f}|{(reverb * 0.45):.3f}")
    if compression:
        filters.append(f"acompressor=threshold=-18dB:ratio={(1 + (compression / 10)):.2f}:attack=20:release=250")
    if basic.get('normalize', False):
        target = _clamp(basic.get('normalize_target_lufs', -16), -24, -10)
        peak = _clamp(basic.get('normalize_true_peak', -1.5), -3, -1)
        filters.append(f"loudnorm=I={target:.1f}:TP={peak:.1f}:LRA=11")
    for effect_id in effect_ids:
        candidate = options.get(effect_id, {})
        p = candidate if isinstance(candidate, Mapping) else {}
        if effect_id == 'gain':
            filters.append(f"volume={_clamp(p.get('amount', 1.5), 0.0, 8.0):.4f}")
        elif effect_id == 'fade_in':
            seconds = _clamp(p.get('seconds', 1.0), 0.01, max(0.01, duration))
            filters.append(f"afade=t=in:st=0:d={seconds:.4f}")
        elif effect_id == 'fade_out':
            seconds = _clamp(p.get('seconds', 1.0), 0.01, max(0.01, duration))
            filters.append(f"afade=t=out:st={max(0.0, (duration - seconds)):.4f}:d={seconds:.4f}")
        elif effect_id == 'high_pass':
            filters.append(f"highpass=f={_clamp(p.get('frequency', 80), 20, 1000):.2f}")
        elif effect_id == 'low_pass':
            filters.append(f"lowpass=f={_clamp(p.get('frequency', 12000), 1000, 20000):.2f}")
        elif effect_id == 'compressor':
            threshold = _clamp(p.get('threshold', -18), -60, 0)
            ratio = _clamp(p.get('ratio', 3), 1, 20)
            filters.append(f"acompressor=threshold={threshold:.2f}dB:ratio={ratio:.2f}:attack=20:release=250")
        elif effect_id == 'echo':
            delay = round(_clamp(p.get('delay_ms', 280), 20, 2000))
            decay = _clamp(p.get('decay', 0.35), 0.05, 0.9)
            filters.append(f"aecho=0.8:0.88:{delay}:{decay:.3f}")
        elif effect_id == 'reverb':
            room = _clamp(p.get('room', 0.35), 0.0, 1.0)
            filters.append(f"aecho=0.8:0.9:40|80|120:{room:.3f}|{(room * 0.7):.3f}|{(room * 0.45):.3f}")
        elif effect_id == 'denoise':
            filters.append(f"afftdn=nr={_clamp(p.get('amount', 12), 0, 30):.2f}")
        elif effect_id == 'deesser':
            frequency = (_clamp(p.get('frequency', 5500), 2000, 12000) / 20000.0)
            filters.append(f"deesser=i={_clamp(p.get('intensity', 0.35), 0.0, 1.0):.3f}:f={frequency:.4f}")
        elif effect_id == 'limiter':
            filters.append(f"alimiter=limit={_clamp(p.get('ceiling', 0.95), 0.1, 1.0):.3f}:attack=5:release=50")
        elif effect_id == 'bass_boost':
            filters.append(f"bass=g={_clamp(p.get('gain_db', 5), 0, 18):.2f}:f={_clamp(p.get('frequency', 100), 40, 250):.1f}")
        elif effect_id == 'vocal_clarity':
            boost = _clamp(p.get('presence_db', 2.5), 0, 12)
            filters.extend(['highpass=f=90', f"equalizer=f=2800:t=q:w=1.1:g={boost:.2f}", 'acompressor=threshold=-20dB:ratio=2.5:attack=15:release=180'])
        elif effect_id == 'telephone':
            low = _clamp(p.get('low_hz', 300), 150, 800)
            high = _clamp(p.get('high_hz', 3400), 1500, 6000)
            filters.extend([f"highpass=f={low:.1f}", f"lowpass=f={high:.1f}", 'acompressor=threshold=-22dB:ratio=3:attack=10:release=120'])
        elif effect_id == 'stereo_widen':
            filters.append(f"stereotools=slev={_clamp(p.get('width', 1.35), 1.0, 2.0):.3f}")
        elif effect_id == 'radio':
            high = _clamp(p.get('high_hz', 4200), 2500, 8000)
            filters.extend(['highpass=f=250', f"lowpass=f={high:.1f}", 'acompressor=threshold=-20dB:ratio=4:attack=5:release=100', 'alimiter=limit=0.9'])
        elif effect_id in {'pitch_down', 'pitch_up'}:
            semitones = (_clamp(p.get('semitones', 2.0), 0.1, 12.0) * (1 if effect_id == 'pitch_up' else -1))
            factor = (2.0 ** (semitones / 12.0))
            filters.extend([f"asetrate=44100*{factor:.6f}", 'aresample=44100', f"atempo={(1.0 / factor):.6f}"])
        else:
            raise ValueError(f"Hiệu ứng âm thanh không hỗ trợ: {effect_id}")
        low_cut = _clamp(p.get('low_cut', 20), 20, 500)
        high_cut = _clamp(p.get('high_cut', 20000), 1000, 20000)
        output_db = _clamp(p.get('output_db', 0), -24, 24)
        if low_cut > 20:
            filters.append(f"highpass=f={low_cut:.1f}")
        if high_cut < 20000:
            filters.append(f"lowpass=f={high_cut:.1f}")
        if not output_db:
            continue
        filters.append(f"volume={(10 ** (output_db / 20)):.4f}")
    return ','.join(filters)

def catalog() -> dict[str, list[dict[str, str]]]:
    """Return UI-ready effect metadata without coupling this module to Qt."""
    groups = {'object': MOTION_EFFECTS, 'video': VIDEO_EFFECTS, 'transition': TRANSITIONS, 'audio': AUDIO_EFFECTS}
    return {name: [{'id': row.id, 'name': row.name, 'description': row.description} for row in rows] for name, rows in groups.items()}
