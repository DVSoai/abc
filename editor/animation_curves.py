"""Shared user-authored animation curves for Qt preview and FFmpeg export."""

from bisect import bisect_right
from copy import deepcopy
import math
from functools import lru_cache
EASINGS = {'linear': 'Tuyến tính', 'hold': 'Giữ giá trị', 'ease_in': 'Tăng tốc', 'ease_out': 'Giảm tốc', 'ease_in_out': 'Mượt hai đầu', 'bezier': 'Bézier tùy chỉnh'}
PROPERTIES = {'x': ('Vị trí ngang', -3.0, 4.0, 0.01), 'y': ('Vị trí dọc', -3.0, 4.0, 0.01), 'scale': ('Kích thước', 0.05, 10.0, 0.01), 'rotation': ('Xoay', -3600.0, 3600.0, 1.0), 'opacity': ('Độ mờ', 0.0, 1.0, 0.01), 'volume': ('Âm lượng', 0.0, 2.0, 0.01), 'swirl': ('Xoáy nghệ thuật', 0.0, 1.0, 0.01), 'reveal': ('Hiện dần', 0.0, 1.0, 0.01), 'font_size': ('Cỡ chữ', 12.0, 300.0, 1.0), 'font_weight': ('Độ đậm chữ', 100.0, 900.0, 100.0), 'text_stroke': ('Độ dày nét chữ', 0.0, 8.0, 0.1), 'color_r': ('Màu chữ · sắc đỏ', 0.0, 255.0, 1.0), 'color_g': ('Màu chữ · sắc xanh lá', 0.0, 255.0, 1.0), 'color_b': ('Màu chữ · sắc xanh dương', 0.0, 255.0, 1.0), 'outline_width': ('Độ dày viền', 0.0, 12.0, 0.1), 'glow_intensity': ('Cường độ phát sáng', 0.0, 100.0, 1.0), 'glow_blur': ('Độ lan sáng', 0.0, 40.0, 1.0)}
TEXT_PROPERTIES = ('font_size', 'font_weight', 'text_stroke', 'color_r', 'color_g', 'color_b', 'outline_width', 'glow_intensity', 'glow_blur')

def supported(item):
    visual = ('x', 'y', 'scale', 'rotation', 'opacity', 'swirl', 'reveal') if item.kind in ('image', 'video', 'text') and not item.visualizer else ('x', 'y', 'scale', 'rotation', 'opacity') if item.kind in ('image', 'video', 'text') else ()
    return (*visual, *(('volume',) if item.kind in ('video', 'audio') else ()), *(TEXT_PROPERTIES if item.kind == 'text' and not item.watermark else ()))


def base_value(item, key):
    if key.startswith('color_'):
        from . text_styles import as_qcolor
        color = as_qcolor(item.color)
        return {'color_r': color.red(), 'color_g': color.green(), 'color_b': color.blue()}[key]
    if key in ('outline_width', 'glow_intensity', 'glow_blur'):
        from . text_styles import text_style
        return text_style(item.text_style, item.text_effects)[key]
    return getattr(item, key, 0.0)

def animated_text(item, time):
    if item.kind != 'text' or not any(item.keyframes.get(key) for key in TEXT_PROPERTIES):
        return item
    from copy import copy
    from . text_styles import as_qcolor
    result = copy(item)
    result.text_effects = dict(item.text_effects)
    for key in ('font_size', 'font_weight', 'text_stroke', 'outline_width', 'glow_intensity', 'glow_blur'):
        if item.keyframes.get(key):
            low, high, _ = PROPERTIES[key][1:]
            value = min(high, max(low, evaluate(item.keyframes[key], time, base_value(item, key))))
            if key in ('outline_width', 'glow_intensity', 'glow_blur'):
                result.text_effects[key] = value
            else:
                setattr(result, key, round(value) if key in ('font_size', 'font_weight') else value)
    color = as_qcolor(item.color)
    color.setRgb(*[round(max(0, min(255, evaluate(item.keyframes.get(key, []), time, base_value(item, key))))) for key in ('color_r', 'color_g', 'color_b')], color.alpha())
    result.color = color.name(color.NameFormat.HexArgb)
    return result

def points_for(points):
    clean = {}
    for point in points if isinstance(points, list) else ():
        if not isinstance(point, dict): continue
        try: t, v = float(point['time']), float(point['value'])
        except (KeyError, TypeError, ValueError): continue
        if not math.isfinite(t) or not math.isfinite(v): continue
        safe = {**point, 'time': t, 'value': v}
        if safe.get('easing', 'linear') not in EASINGS:
            safe['easing'] = 'linear'
        if 'bezier' in safe:
            safe['bezier'] = list(controls(safe))
        if 'range' in safe:
            try:
                a, b = map(float, safe['range'])
                if not all(math.isfinite(x) and 0 <= x <= 1 for x in (a, b)):
                    raise ValueError()
                safe['range'] = [a, b]
            except (TypeError, ValueError):
                safe.pop('range', None)
        clean[t] = safe
    return [clean[t] for t in sorted(clean)]

def controls(point):
    value = point.get('bezier', [0.25, 0.1, 0.25, 1.0])
    try:
        if len(value) != 4:
            raise ValueError()
        x1, y1, x2, y2 = map(float, value)
        if not all((math.isfinite(v) for v in (x1, y1, x2, y2))):
            raise ValueError()
        return (min(1, max(0, x1)), min(3, max(-2, y1)), min(1, max(0, x2)), min(3, max(-2, y2)))
    except (TypeError, ValueError):
        return (0.25, 0.1, 0.25, 1.0)

def _bezier_table(point):
    return _cached_bezier(controls(point))

@lru_cache(maxsize=256)
def _cached_bezier(values):
    x1, y1, x2, y2 = values
    def axis(t, a, b):
        return (((((3 * ((1 - t) ** 2)) * t) * a) + ((((3 * (1 - t)) * t) * t) * b)) + (t ** 3))

    values = []
    for i in range(33):
        x = i / 32
        low, high = (0.0, 1.0)
        for _ in range(24):
            middle = ((low + high) / 2)
            if axis(middle, x1, x2) < x:
                low = middle
            else:
                high = middle
        values.append(axis(((low + high) / 2), y1, y2))
    values[0] = 0.0
    values[-1] = 1.0
    return tuple(values)

def raw_ease(point, t):
    kind = point.get('easing', 'linear')
    if kind == 'hold': return 0.0 if t < 1 else 1.0
    if kind == 'ease_in':
        return t * t
    if kind == 'ease_out':
        return (1 - ((1 - t) ** 2))
    if kind == 'ease_in_out':
        return ((t * t) * (3 - (2 * t)))
    if kind == 'bezier':
        table = _bezier_table(point)
        index = min(31, max(0, int((t * 32))))
        return (table[index] + ((table[(index + 1)] - table[index]) * ((t * 32) - index)))
    return t

def ease(point, t):
    t = min(1.0, max(0.0, t))
    if t >= 1:
        return 1.0
    a, b = point.get('range', [0.0, 1.0])
    first, last = raw_ease(point, a), raw_ease(point, b)
    if abs((last - first)) > 1e-12:
        return ((raw_ease(point, (a + ((b - a) * t))) - first) / (last - first))
    return t

def evaluate(points, time, fallback=0.0):
    values = points_for(points)
    if not values:
        return float(fallback)
    index = (bisect_right([p['time'] for p in values], time) - 1)
    if index < 0:
        return values[0]['value']
    if index >= (len(values) - 1):
        return values[-1]['value']
    left, right = values[index:(index + 2)]
    return (left['value'] + ((right['value'] - left['value']) * ease(left, ((time - left['time']) / (right['time'] - left['time'])))))

def _raw_expression(point, t):
    kind = point.get('easing', 'linear')
    if kind == 'hold':
        return f"if(lt({t},1),0,1)"
    if kind == 'ease_in':
        return f"pow({t},2)"
    if kind == 'ease_out':
        return f"(1-pow(1-({t}),2))"
    if kind == 'ease_in_out':
        return f"(pow({t},2)*(3-2*({t})))"
    if kind == 'bezier':
        table = _bezier_table(point)
        result = '1'
        for i in reversed(range(32)):
            segment = f"({table[i]:.10f}+{(table[(i + 1)] - table[i]):.10f}*(({t})*32-{i}))"
            result = f"if(lt({t},{((i + 1) / 32):.8f}),{segment},{result})"
        return result
    return t

def expression(points, fallback, time='t'):
    values = points_for(points)
    if not values:
        return f"{float(fallback):.8f}"
    result = f"{values[-1]['value']:.8f}"
    for left, right in reversed(list(zip(values, values[1:]))):
        t = f"(({time}-{left['time']:.8f})/{(right['time'] - left['time']):.8f})"
        a, b = left.get('range', [0.0, 1.0])
        first, last = raw_ease(left, a), raw_ease(left, b)
        curved = _raw_expression(left, f"({a:.8f}+{(b - a):.8f}*{t})")
        ratio = f"(({curved}-{first:.10f})/{(last - first):.10f})" if abs((last - first)) > 1e-12 else t
        segment = f"({left['value']:.8f}+{(right['value'] - left['value']):.8f}*{ratio})"
        result = f"if(lt({time},{right['time']:.8f}),{segment},{result})"
    return f"if(lt({time},{values[0]['time']:.8f}),{values[0]['value']:.8f},{result})"

def split_curve(points, cut, fallback):
    values = points_for(points)
    if not values:
        return ([], [])
    value = evaluate(values, cut, fallback)
    left = [deepcopy(p) for p in values if p['time'] < (cut - 1e-06)]
    right = [{**deepcopy(p), 'time': round((p['time'] - cut), 6)} for p in values if p['time'] > (cut + 1e-06)]
    boundary = {'time': 0.0, 'value': value}
    for p, q in zip(values, values[1:]):
        if not p['time'] <= cut < q['time']: continue
        boundary = {**deepcopy(p), 'time': 0.0, 'value': value}
        a, b = p.get('range', [0.0, 1.0])
        middle = (a + (((b - a) * (cut - p['time'])) / (q['time'] - p['time'])))
        boundary['range'] = [middle, b]
        if left:
            left[-1]['range'] = [a, middle]
        break
    left.append({'time': round(cut, 6), 'value': value})
    right.insert(0, boundary)
    return (left, right)

def rescale(curves, old_duration, new_duration):
    return {key: [{**deepcopy(p), 'time': (p['time'] * new_duration) / max(1e-06, old_duration)} for p in points_for(points)] for key, points in curves.items()}

def reverse(curves, duration):
    result = {}
    for key, points in curves.items():
        values = points_for(points)
        reversed_points = []
        for i in reversed(range(len(values))):
            p = deepcopy(values[i])
            p['time'] = (duration - p['time'])
            if i:
                origin = values[(i - 1)]
                p['easing'] = origin.get('easing', 'linear')
                p['bezier'] = list(controls(origin))
                a, b = origin.get('range', [0.0, 1.0])
                p['range'] = [b, a]
            reversed_points.append(p)
        result[key] = reversed_points
    return result
