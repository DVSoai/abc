from concurrent.futures import CancelledError
from contextlib import ExitStack, contextmanager
from dataclasses import replace
from errno import EINVAL, EPIPE
from functools import lru_cache
from hashlib import file_digest
import json
from math import hypot, isfinite, pi, sin
import os
from pathlib import Path
import subprocess
from tempfile import NamedTemporaryFile, TemporaryDirectory, TemporaryFile
from uuid import uuid4

from PySide6.QtCore import QPointF, QRectF, Qt
from PySide6.QtGui import QColor, QFont, QFontMetricsF, QImage, QImageReader, QPainter, QPainterPath, QTextLayout, QTextOption

from animation_curves import expression
from editor_catalog import TEXT_STYLES
from effects_engine import MOTION_EFFECTS, apply_preview_image_effects, build_audio_filter_chain, ease, evaluate_object_effect, evaluate_transition
from export_options import ExportOptions
from project import seconds
from project_logo import logo_bounds, paint_logo
from timeline_project import CROP_RATIOS, DEFAULTS, ffmpeg_tool, probe, property_value
from video_overlays import chroma_frame, cover_frame, watermark_position
from waveform_audio import SpectrumCache, spectrum_for
from waveform_presets import waveform_image

EXPORT_FORMATS = {
    ".mp4": ("MP4 · tương thích rộng (*.mp4)", ("libx264", "-preset", "veryfast"), "aac"),
    ".mov": ("MOV · biên tập (*.mov)", ("libx264", "-preset", "veryfast"), "aac"),
    ".mkv": ("MKV · linh hoạt (*.mkv)", ("libx264", "-preset", "veryfast"), "aac"),
    ".webm": ("WebM · web (*.webm)", ("libvpx-vp9", "-b:v", "0", "-deadline", "good", "-cpu-used", "4"), "libopus"),
}


def load_image(path):
    reader = QImageReader(path)
    reader.setAutoTransform(True)
    return reader.read()


def source_video_frame(path, position):
    result = subprocess.run([
        ffmpeg_tool("ffmpeg"), "-v", "error", "-ss", seconds(position), "-i", path,
        "-map", "0:V:0", "-frames:v", "1", "-vf", "scale=w='min(960,iw)':h=-1",
        "-f", "image2pipe", "-c:v", "png", "pipe:1",
    ], capture_output=True, timeout=6, creationflags=subprocess.CREATE_NO_WINDOW)
    return QImage.fromData(result.stdout)


def apply_filter(clip, image, show_cover=True):
    if clip.cover is not None and show_cover:
        image = cover_frame(image, clip.cover)
    if clip.chroma is not None:
        image = chroma_frame(image, clip.chroma)
    if not clip.filters:
        return image
    return apply_preview_image_effects(image, [{"effect_id": key, "params": params}
                                                for key, params in clip.filters.items()])


def waveform_frame(project, clip, position, analyzer):
    spectrum = spectrum_for(project, clip.waveform, position, analyzer)
    return apply_filter(clip, waveform_image(clip.waveform, spectrum))


def text_font(clip, local, width):
    font = QFont(clip.font_family)
    if clip.watermark is not None:
        font.setItalic(clip.watermark.italic)
    font.setPixelSize(max(1, round(property_value(clip, "font_size", local) * width / 1280)))
    font.setWeight(QFont.Weight(round(property_value(clip, "font_weight", local) / 100) * 100))
    return font


def text_style(clip):
    return TEXT_STYLES.get(clip.style, {}) | clip.text_effects


def title_layout(clip, local, width, height):
    font = text_font(clip, local, width)
    if clip.logo is not None:
        box = logo_bounds(width)
        return font, box, box, 0, []
    metrics = QFontMetricsF(font)
    extent = QRectF(-width * .45, 0, width * .9, height * 10)
    flags = Qt.AlignmentFlag.AlignHCenter.value | Qt.TextFlag.TextWrapAnywhere.value
    bounds = metrics.boundingRect(extent, flags, clip.text)
    spacing = clip.text_effects.get("line_spacing", 1)
    lines = []
    if spacing != 1:
        option = QTextOption()
        option.setWrapMode(QTextOption.WrapMode.WrapAnywhere)
        for paragraph in clip.text.split("\n"):
            utf16 = paragraph.encode("utf-16-le")
            layout = QTextLayout(paragraph, font)
            layout.setTextOption(option)
            layout.beginLayout()
            line = layout.createLine()
            while line.isValid():
                line.setLineWidth(extent.width())
                start = line.textStart() * 2
                text = utf16[start:start + line.textLength() * 2].decode("utf-16-le")
                lines.append((text, line.naturalTextWidth()))
                line = layout.createLine()
            layout.endLayout()
            if not paragraph:
                lines.append(("", 0))
        bounds.setWidth(max((advance for _, advance in lines), default=1))
        bounds.setHeight(metrics.height() + max(0, len(lines) - 1) * metrics.lineSpacing() * spacing)
    return font, QRectF(-bounds.width() / 2, -bounds.height() / 2, bounds.width(), bounds.height()), extent, flags, lines


def paint_text(painter, clip, local, width, height):
    if clip.logo is not None:
        paint_logo(painter, logo_bounds(width), clip.logo, clip.text, clip.font_family)
        return
    font, bounds, extent, flags, lines = title_layout(clip, local, width, height)
    factor = width / 1280
    painter.setFont(font)
    painter.setRenderHint(QPainter.RenderHint.TextAntialiasing)
    flags = Qt.AlignmentFlag.AlignHCenter.value | Qt.TextFlag.TextWrapAnywhere.value
    extent = QRectF(-width * .45, 0, width * .9, height * 10)
    bounds = painter.boundingRect(extent, flags, clip.text)
    align = {"left": Qt.AlignmentFlag.AlignLeft, "right": Qt.AlignmentFlag.AlignRight}
    if clip.text_align in align:
        line_width = min(width * .9, max(1, bounds.width()))
        extent.setLeft(-line_width / 2)
        extent.setWidth(line_width)
        flags = align[clip.text_align].value | Qt.TextFlag.TextWrapAnywhere.value
    extent.translate(0, -bounds.height() / 2)
    if lines:
        metrics = QFontMetricsF(font)
        line_step = metrics.lineSpacing() * clip.text_effects["line_spacing"]
        baseline = bounds.top() + metrics.ascent()
        def draw_text(dx=0, dy=0):
            for index, (line, advance) in enumerate(lines):
                left = {"left": bounds.left(), "right": bounds.right() - advance}.get(clip.text_align, -advance / 2)
                painter.drawText(QPointF(left + dx, baseline + index * line_step + dy), line)
    else:
        def draw_text(dx=0, dy=0):
            painter.drawText(extent.translated(dx, dy), flags, clip.text)

    if clip.watermark is not None and clip.watermark.background:
        color = QColor(clip.watermark.background_color)
        color.setAlphaF(clip.watermark.background_opacity)
        inset = 9 * factor
        background = QRectF(-bounds.width() / 2, -bounds.height() / 2, bounds.width(), bounds.height())
        background.adjust(-inset, -inset / 2, inset, inset / 2)
        painter.setPen(Qt.PenStyle.NoPen)
        painter.setBrush(color)
        painter.drawRoundedRect(background, inset, inset)
    style = text_style(clip)
    intensity = property_value(clip, "glow_intensity", local)
    if intensity:
        glow = QColor(style.get("glow_color", "#B398FF"))
        glow.setAlphaF(intensity / 500)
        painter.setPen(glow)
        radius = property_value(clip, "glow_blur", local) * factor * .35
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, 1), (1, -1), (-1, -1)):
            draw_text(dx * radius, dy * radius)
    painter.setPen(QColor(style.get("shadow", "#20222a")))
    draw_text(style.get("shadow_dx", 1) * factor, style.get("shadow_dy", 1) * factor)
    outline = property_value(clip, "outline_width", local) if style.get("outline_enabled", True) else 0
    weight = property_value(clip, "text_stroke", local)
    for size, color in ((outline + weight if outline else 0, style.get("outline", "#090A0E")), (weight, clip.color)):
        if size:
            painter.setPen(QColor(color))
            stroke = size * factor
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                draw_text(dx * stroke, dy * stroke)
    painter.setPen(QColor(clip.color))
    draw_text()


def clip_transform(clip, local, motion=(0, 0, 1, 0, 1)):
    x, y, scale, rotation, opacity = (
        property_value(clip, key, local) for key in ("x", "y", "scale", "rotation", "opacity"))
    if clip.watermark is not None:
        x, y = watermark_position(clip.id, clip.watermark, local, x, y)
        if not clip.watermark.visible:
            opacity = 0.
    dx, dy, zoom, angle, alpha = motion
    for animation in clip.motions:
        offset = local - animation.start
        if 0 <= offset <= animation.duration:
            progress = offset / animation.duration
            values = evaluate_object_effect(animation.effect, 1 - progress if animation.reverse else progress,
                                            animation.params)
            dx, dy = dx + values["x"], dy + values["y"]
            zoom, alpha = zoom * values["scale"], alpha * values["opacity"]
            angle += values["rotation"]
    return x + dx, y + dy, scale * zoom, rotation + angle, opacity * alpha


def crop_rectangles(clip, source_width, source_height, width, height):
    left, right, top, bottom = (value / 100 for value in clip.crop_edges)
    sw = source_width * (1 - left - right)
    sh = source_height * (1 - top - bottom)
    aspect = CROP_RATIOS[clip.crop]
    crop_w, crop_h = (min(sw, sh * aspect), min(sh, sw / aspect)) if aspect else (sw, sh)
    source = QRectF(source_width * left + (sw - crop_w) / 2,
                    source_height * top + (sh - crop_h) / 2, crop_w, crop_h)
    base_w, base_h = (crop_w, crop_h) if aspect else (source_width, source_height)
    ratio = min(width / base_w, height / base_h)
    visible = QRectF(-crop_w * ratio / 2, -crop_h * ratio / 2, crop_w * ratio, crop_h * ratio)
    return source, visible


def draw_clip(painter, clip, position, frame_at, width, height, motion=(0, 0, 1, 0, 1)):
    if clip.kind == "audio":
        return
    local = position - clip.start
    x, y, scale, rotation, opacity = clip_transform(clip, local, motion)
    painter.save()
    try:
        painter.translate(x * width, y * height)
        painter.rotate(rotation)
        painter.scale(scale, scale)
        painter.setOpacity(opacity)
        if clip.kind == "text":
            paint_text(painter, clip, local, width, height)
        else:
            frame = frame_at(clip, local)
            if frame is None or frame.isNull():
                return
            source, visible = crop_rectangles(clip, frame.width(), frame.height(), width, height)
            painter.drawImage(visible, frame, source)
    finally:
        painter.restore()


def wipe_path(direction, t, width, height):
    path = QPainterPath()
    rects = {
        "left": QRectF(width * (1 - t), 0, width * t, height),
        "right": QRectF(0, 0, width * t, height),
        "up": QRectF(0, height * (1 - t), width, height * t),
        "down": QRectF(0, 0, width, height * t),
        "split_wipe": QRectF(width * (1 - t) / 2, 0, width * t, height),
    }
    if direction in rects:
        path.addRect(rects[direction])
    elif direction == "diagonal_wipe":
        path.moveTo(0, 0)
        path.lineTo(2 * t * width, 0)
        path.lineTo(0, 2 * t * height)
        path.closeSubpath()
    else:
        radius = hypot(width, height) * .5
        center = QPointF(width / 2, height / 2)
        if direction == "iris_out":
            ellipse = QPainterPath()
            ellipse.addEllipse(center, radius * (1 - t), radius * (1 - t))
            path.addRect(QRectF(0, 0, width, height))
            path = path.subtracted(ellipse)
        else:
            path.addEllipse(center, radius * t, radius * t)
    return path


def draw_transition(painter, outgoing, incoming, edge, position, frame_at, width, height):
    start, _ = edge.bounds(incoming)
    progress = min(1, max(0, (position - start) / edge.duration)) ** edge.params.get("curve", 1)
    frame = evaluate_transition(edge.effect, progress)
    zoom = edge.params.get("zoom", 0) * sin(pi * frame.progress)
    fade = edge.params.get("fade", 1)
    out_motion = (frame.outgoing_x, frame.outgoing_y, frame.outgoing_scale + zoom,
                  frame.outgoing_rotation, frame.outgoing_opacity ** fade)
    in_motion = (frame.incoming_x, frame.incoming_y, frame.incoming_scale + zoom,
                 frame.incoming_rotation, frame.incoming_opacity ** fade)
    if edge.effect in {effect.id for effect in MOTION_EFFECTS}:
        motion = evaluate_object_effect(edge.effect, progress, edge.params)
        in_motion = (motion["x"], motion["y"], motion["scale"] + zoom, motion["rotation"],
                     frame.incoming_opacity ** fade)
    wipe = frame.wipe if frame.wipe != "parallax" else ""
    if edge.effect in {"split_wipe", "diagonal_wipe"}:
        wipe = edge.effect
    if edge.effect.startswith("slide_"):
        wipe = edge.effect.removeprefix("slide_")
    if edge.centered and edge.effect in {"iris_in", "iris_out"}:
        twist = edge.params.get("twist_degrees", 360) * (1 - frame.progress)
        in_motion = (*in_motion[:3], twist, in_motion[4])
    outgoing_time = min(outgoing.end - 1, max(position, outgoing.start))
    incoming_time = min(incoming.end - 1, max(position, incoming.start))
    if wipe:
        draw_clip(painter, outgoing, outgoing_time, frame_at, width, height, (*out_motion[:4], 1))
        painter.save()
        try:
            painter.setClipPath(wipe_path(wipe, frame.progress, width, height))
            draw_clip(painter, incoming, incoming_time, frame_at, width, height, (*in_motion[:4], 1))
        finally:
            painter.restore()
        return
    layer = QImage(width, height, QImage.Format.Format_ARGB32_Premultiplied)
    layer.fill(Qt.GlobalColor.black if edge.effect == "fade_black" else Qt.GlobalColor.transparent)
    blend = QPainter(layer)
    render_frame = frame_at
    if edge.effect == "blur_dissolve":
        def render_frame(clip, local):
            image = frame_at(clip, local)
            if image is None or image.isNull():
                return image
            radius = 13 * frame.progress * (1 - frame.progress)
            return apply_preview_image_effects(image, [{"effect_id": "gaussian_blur", "params": {"radius": radius}}])
    try:
        blend.setRenderHint(QPainter.RenderHint.SmoothPixmapTransform)
        draw_clip(blend, outgoing, outgoing_time, render_frame, width, height, out_motion)
        if frame.outgoing_opacity < 1 and frame.incoming_opacity < 1 and edge.effect != "fade_black":
            blend.setCompositionMode(QPainter.CompositionMode.CompositionMode_Plus)
        draw_clip(blend, incoming, incoming_time, render_frame, width, height, in_motion)
        if edge.effect == "flash_white":
            flash = QColor("#ffffff")
            flash.setAlphaF(max(0, 1 - 5 * abs(frame.progress - .5)))
            blend.setCompositionMode(QPainter.CompositionMode.CompositionMode_SourceOver)
            blend.fillRect(0, 0, width, height, flash)
    finally:
        blend.end()
    painter.drawImage(0, 0, layer)


def compose(project, position, frame_at, resolution=None):
    width, height = resolution or (project.width, project.height)
    canvas = QImage(width, height, QImage.Format.Format_RGBA8888)
    canvas.fill(0xff000000)
    painter = QPainter(canvas)
    try:
        painter.setRenderHint(QPainter.RenderHint.SmoothPixmapTransform)
        for track, clips, edge in project.presentation_tracks(position):
            if not track.visible:
                continue
            if len(clips) == 2:
                outgoing, incoming = clips
                draw_transition(painter, outgoing, incoming, edge, position, frame_at, width, height)
            else:
                draw_clip(painter, clips[0], position, frame_at, width, height)
    finally:
        painter.end()
    if project.color_settings != (0., 1., 1.):
        return apply_preview_image_effects(canvas, (), *project.color_settings, max_width=None)
    return canvas


def fade_envelopes(project, clip):
    entering = project.transition_into(clip)
    leaving = project.transition_from(clip)
    if entering and not entering.centered:
        yield (0, entering.duration, 0, 1)
    if leaving and not leaving.centered:
        yield (clip.duration - leaving.duration, clip.duration, 1, 0)


def transition_gain(project, clip, local):
    gain = 1.
    for start, end, first, last in fade_envelopes(project, clip):
        gain *= first + (last - first) * ease((local - start) / (end - start))
    return gain


def clip_audio_filters(clip, mix_rate=48000, *, export_gain=None, layer_mp3=False):
    duration = seconds(clip.duration)
    effects = build_audio_filter_chain(list(clip.audio_effects), clip.duration / 1000,
                                       params=clip.audio_effects, tuning=clip.audio_tuning)
    rate = []
    if clip.speed != 1 or export_gain is not None:
        speed = clip.speed
        if speed < .5:
            rate.append("atempo=0.5")
            speed *= 2
        elif speed > 2:
            rate.append("atempo=2")
            speed /= 2
        rate.append(f"atempo={speed:.6f}")
    time_filters = ",".join(rate) + "," if rate else ""
    clip_seconds = clip.duration / 1000
    fades = []
    fade_in = min(clip_seconds, clip.audio_tuning.get("fade_in", 0))
    fade_out = min(clip_seconds, clip.audio_tuning.get("fade_out", 0))
    if fade_in:
        fades.append(f"afade=t=in:st=0:d={fade_in:.3f}")
    if fade_out:
        fades.append(f"afade=t=out:st={clip_seconds - fade_out:.3f}:d={fade_out:.3f}")
    if layer_mp3:
        return (f"aresample={mix_rate},aformat=sample_fmts=fltp:channel_layouts=stereo,"
                f"{time_filters}asetpts=PTS-STARTPTS,volume='{export_gain}':eval=frame,{effects}"
                + "".join(f",{fade}" for fade in fades))
    if export_gain is not None:
        return (f"{time_filters}atrim=duration={duration},asetpts=PTS-STARTPTS"
                + "".join(f",{fade}" for fade in fades)
                + f",volume='{export_gain}':eval=frame,{effects},aresample={mix_rate},aformat=channel_layouts=stereo")
    return (f"asetpts=PTS-STARTPTS,aresample=44100,aformat=channel_layouts=stereo,{time_filters}{effects},"
            f"aresample={mix_rate},apad=whole_dur={duration},atrim=duration={duration}"
            + "".join(f",{fade}" for fade in fades))


@contextmanager
def ffmpeg_process(executable, args, stdin=None, stdout=None):
    with TemporaryFile() as errors:
        process = subprocess.Popen([executable, "-hide_banner", "-loglevel", "error", "-nostdin", *args],
                                   stdin=stdin, stdout=stdout, stderr=errors,
                                   creationflags=subprocess.CREATE_NO_WINDOW)
        try:
            yield process
        finally:
            if process.poll() is None:
                process.kill()
            process.wait()
            for stream in (process.stdin, process.stdout):
                if stream is not None:
                    try:
                        stream.close()
                    except OSError as error:
                        if error.errno not in (EINVAL, EPIPE):
                            raise

        # A caller that consumes the stream to EOF or closes stdin checks the status here.
        if process.returncode and not getattr(process, "partial_read", False):
            errors.seek(0)
            raise RuntimeError(errors.read().decode("utf-8", "replace").strip() or "FFmpeg gặp lỗi.")


class Decoder:
    def __init__(self, executable, project, clip, stack):
        from timeline_project import probe
        _, _, _, width, height, _ = probe(Path(clip.path))
        scale = min(1.0, project.width / width, project.height / height)
        self.width, self.height = max(1, round(width * scale)), max(1, round(height * scale))
        self.clip, self.index, self.image = clip, -1, None
        self.raw, self.cover_active = None, None
        self.fps = project.fps
        self.process = stack.enter_context(ffmpeg_process(executable, [
            "-ss", seconds(clip.trim), "-i", clip.path, "-map", "0:V:0", "-an",
            "-filter_threads", "1", "-vf", f"fps={self.fps},scale={self.width}:{self.height}",
            "-pix_fmt", "rgba", "-f", "rawvideo", "-threads", "1", "pipe:1",
        ], stdout=subprocess.PIPE))
        self.process.partial_read = True
        self.frame_size = self.width * self.height * 4

    def read(self, local_ms, cover_active=True):
        index = int(local_ms * self.fps / 1000 + 1e-6)
        while self.index < index:
            pixels = self.process.stdout.read(self.frame_size)
            if len(pixels) != self.frame_size:
                self.process.wait()
                if self.raw is None or self.process.returncode:
                    raise RuntimeError(f"Không giải mã được khung hình từ {Path(self.clip.path).name}.")
                self.index = index
                break
            self.index += 1
            image = QImage(pixels, self.width, self.height, self.width * 4, QImage.Format.Format_RGBA8888)
            self.raw = image.copy()
            self.image = None
        if self.raw is not None and (self.image is None or cover_active != self.cover_active):
            self.image = apply_filter(self.clip, self.raw, cover_active)
            self.cover_active = cover_active
        return self.image


def render_video(executable, project, destination, encoder_args=None, picture_filters=(), progress=None):
    decoders, stills = {}, {}
    spectrum = SpectrumCache()

    def frame_at(clip, local):
        if clip.waveform is not None:
            return waveform_frame(project, clip, clip.start + local, spectrum)
        if clip.kind == "image":
            if clip.id not in stills:
                source = load_image(clip.path)
                if source.isNull():
                    raise RuntimeError(f"Không đọc được ảnh {Path(clip.path).name}.")
                stills[clip.id] = apply_filter(clip, source)
            return stills[clip.id]
        if clip.id not in decoders:
            stack = ExitStack()
            try:
                decoders[clip.id] = (Decoder(executable, project, clip, stack), stack)
            except BaseException:
                stack.close()
                raise
        cover_active = clip.cover is None or clip.cover.active_at(project, clip.start + local)
        return decoders[clip.id][0].read(clip.source_position(local) - clip.trim, cover_active)

    count = (project.duration * project.fps + 999) // 1000
    with ffmpeg_process(executable, [
        "-y", "-f", "rawvideo", "-pix_fmt", "rgba", "-video_size", f"{project.width}x{project.height}",
        "-framerate", str(project.fps), "-i", "pipe:0", "-an", "-c:v",
        *(encoder_args or EXPORT_FORMATS[".mp4"][1]), "-pix_fmt", "yuv420p",
        *(["-vf", ",".join(picture_filters)] if picture_filters else []),
        *(["-movflags", "+faststart"] if destination.suffix.lower() in {".mp4", ".mov"} else []),
        str(destination),
    ], stdin=subprocess.PIPE) as encoder:
        try:
            for index in range(count):
                if progress is not None:
                    progress(index, count)
                position = index * 1000 / project.fps
                active_ids = {clip.id for track, clips, _ in project.presentation_tracks(position)
                              if track.visible for clip in clips}
                for clip_id in decoders.keys() - active_ids:
                    decoders.pop(clip_id)[1].close()
                for clip_id in stills.keys() - active_ids:
                    del stills[clip_id]
                canvas = compose(project, position, frame_at)
                encoder.stdin.write(canvas.constBits())
            encoder.stdin.close()
            encoder.wait()
        except OSError as error:
            if error.errno not in (EINVAL, EPIPE):
                raise
            try:
                encoder.wait(timeout=3)
            except subprocess.TimeoutExpired:
                raise error
            if not encoder.returncode:
                raise
        finally:
            for _, stack in decoders.values():
                stack.close()


def metadata_args(target, source_index, export_id):
    source = str(source_index)
    flags = ["-map_metadata", source, "-map_chapters", source]
    if source_index < 0:
        flags += ["-map_metadata:s", "-1"]
    if target.suffix.lower() in {".mp4", ".mov"}:
        flags += ["-movflags", "+faststart+use_metadata_tags" if export_id or source_index >= 0 else "+faststart"]
    if export_id:
        flags += ["-metadata", f"rinachi_export_uuid={export_id}"]
    return flags


@lru_cache(maxsize=4)
def has_rubberband(executable):
    result = subprocess.run([executable, "-hide_banner", "-filters"], capture_output=True, text=True,
                            encoding="utf-8", errors="replace", creationflags=subprocess.CREATE_NO_WINDOW)
    return result.returncode == 0 and any("rubberband" in row.split()[:2] for row in result.stdout.splitlines())


def source_audio_filters(executable, clip, options, mix_rate):
    filters = []
    pitch = options.pitch
    if pitch and options.pitch_method == "rubberband" and has_rubberband(executable):
        formant = "preserved" if options.preserve_formants else "shifted"
        filters.append(f"rubberband=tempo=1:pitch={2 ** (pitch / 12):.9f}:formant={formant}:pitchq=quality:channels=together")
        pitch = 0
    basic = {"pitch": pitch, "bass_db": options.bass_db, "treble_db": options.treble_db}
    if any(basic.values()):
        filters.extend(("aresample=44100", build_audio_filter_chain([], clip.duration / 1000, tuning=basic)))
    filters.append(f"aresample={mix_rate}")
    if options.mid_gain:
        filters.append(f"equalizer=f={options.mid_frequency}:t=q:w={options.mid_q}:g={options.mid_gain}")
    if options.highpass:
        filters.append(f"highpass=f={options.highpass}")
    if options.lowpass:
        filters.append(f"lowpass=f={options.lowpass}")
    if options.deess:
        filters.append(f"deesser=i={options.deess}:m=.5:f=.5")
    if options.compression_ratio > 1:
        filters.append(f"acompressor=threshold=-18dB:ratio={options.compression_ratio}:attack=20:release=250")
    if options.stereo_width == 0:
        filters.append("pan=stereo|c0=.5*c0+.5*c1|c1=.5*c0+.5*c1")
    elif options.stereo_width != 1:
        filters.append(f"stereotools=slev={options.stereo_width}")
    if options.source_peak:
        filters.append(f"alimiter=limit={10 ** (options.source_peak / 20):.8f}:level=disabled:latency=1")
    return ",".join(filters)


def loudness_filter(executable, mix, options):
    target = f"loudnorm=I={options.target_lufs}:TP={options.target_peak}:LRA={options.target_lra}"
    result = subprocess.run([executable, "-hide_banner", "-nostdin", "-nostats", "-v", "info", "-i", str(mix),
                             "-af", target + ":print_format=json", "-f", "null", "-"],
                            capture_output=True, encoding="utf-8", errors="replace",
                            creationflags=subprocess.CREATE_NO_WINDOW)
    if result.returncode:
        raise RuntimeError(result.stderr.strip())
    start, end = result.stderr.rfind("{"), result.stderr.rfind("}")
    if not 0 <= start < end:
        raise RuntimeError("FFmpeg không trả về thông số chuẩn hóa âm lượng.")
    stats = json.loads(result.stderr[start:end + 1])
    measures = {"measured_I": "input_i", "measured_TP": "input_tp", "measured_LRA": "input_lra",
                "measured_thresh": "input_thresh", "offset": "target_offset"}
    # A silent or ungated mix cannot be normalized against finite measurements.
    if not all(isfinite(float(stats[key])) for key in measures.values()):
        return []
    measured = "".join(f":{name}={stats[key]}" for name, key in measures.items())
    return ["-af", target + measured + ":linear=true"]


def audio_mix_graph(executable, project, audible, graph, options, mix_rate, first_input, *, layer_mp3=False):
    inputs, filters = [], []
    for index, clip in enumerate(audible, first_input):
        inputs += ["-ss", seconds(clip.trim), "-t", seconds(clip.source_length), "-i", clip.path]
        gain = expression(clip.keys.get("volume", []), clip.base.get("volume", DEFAULTS["volume"]))
        gain = f"clip({gain},0,2)"
        for start, end, first, last in fade_envelopes(project, clip):
            envelope = expression([{"time": start / 1000, "value": first, "easing": "ease_in_out"},
                                   {"time": end / 1000, "value": last}], first)
            gain = f"({gain})*({envelope})"
        tuning = ""
        layer_gain = project.find_track(clip.track).gain
        if clip.kind == "video":
            layer_gain *= options.source_gain / 100
            tuning = "," + source_audio_filters(executable, clip, options, mix_rate)
        # Time-stretch and pitch filters can return a different sample count or timestamps.
        # Rebuild the clock before applying a sample-accurate delay on the timeline.
        clip_samples = round(clip.duration * mix_rate / 1000)
        start_samples = round(clip.start * mix_rate / 1000)
        clip_filters = clip_audio_filters(clip, mix_rate, export_gain=gain, layer_mp3=layer_mp3)
        gain_filter = f"volume={layer_gain:.6f},"
        if layer_mp3:
            # The original MP3 procedure materializes each clip as 16-bit PCM before mixing.
            clip_filters += f",{gain_filter}aformat=sample_fmts=s16"
            gain_filter = ""
        filters.append(f"[{index}:a:0]{clip_filters}{tuning},"
                       f"apad=whole_len={clip_samples},atrim=end_sample={clip_samples},asetpts=N/SR/TB,"
                       f"{gain_filter}adelay={start_samples}S:all=1[a{index}]")
    sources = "".join(f"[a{i}]" for i in range(first_input, first_input + len(audible)))
    # The original mastering pass keeps the limiter's look-ahead before loudness analysis.
    limiter = f"alimiter=limit={0.98 if layer_mp3 else 0.95}:level=disabled"
    if not options.normalize_output:
        limiter += ":latency=1"
    limiter += ","
    clock = ",asetpts=N/SR/TB" if layer_mp3 else ""
    filters.append(f"{sources}amix=inputs={len(audible)}:normalize=0,"
                   f"{limiter}apad=whole_dur={seconds(project.duration)}{clock}[out]")
    graph.write_text(";\n".join(filters), encoding="ascii")
    return inputs


def mux(executable, project, audible, video, target, directory, audio_codec, options, source, export_id):
    mix_rate = 44100 if options.audio_preset or options.normalize_output or options.sample_rate == 44100 else 48000
    graph = directory / "audio.txt"
    inputs = audio_mix_graph(executable, project, audible, graph, options, mix_rate, 1)
    audio_args = ["-b:a", f"{options.audio_kbps}k"] if options.audio_kbps else []
    if options.sample_rate or options.normalize_output:
        audio_args += ["-ar", str(options.sample_rate or 48000)]
    if options.channels:
        audio_args += ["-ac", str(options.channels)]
    input_args = ["-i", str(video), *inputs]
    audio_map = "[out]"
    graph_args = ["-/filter_complex", str(graph)]
    source_index = len(audible) + 1
    if options.normalize_output:
        mixed = directory / "mixed.w64"
        channels = ["-ac", str(options.channels)] if options.channels else []
        with ffmpeg_process(executable, [
            "-y", *input_args, *graph_args, "-map", audio_map, *channels,
            "-c:a", "pcm_f32le", "-t", seconds(project.duration), str(mixed),
        ]) as process:
            process.wait()
        input_args = ["-i", str(video), "-i", str(mixed)]
        source_index = 2
        audio_map = "1:a:0"
        graph_args = loudness_filter(executable, mixed, options)
    with ffmpeg_process(executable, [
        "-y", *input_args, *(["-i", source] if source else []), *graph_args,
        "-map", "0:v:0", "-map", audio_map, "-c:v", "copy", "-c:a", audio_codec, *audio_args,
        "-t", seconds(project.duration), *metadata_args(target, source_index if source else -1, export_id), str(target),
    ]) as process:
        process.wait()


def export_layer_mp3(project, track_id, target, cancelled):
    project.validate()
    track = project.find_track(track_id)
    audible = [clip for clip in project.clips if clip.track == track_id and clip.kind == "audio" and clip.has_audio and not clip.muted
               and track and track.visible and not track.muted and track.gain > 0]
    if not audible:
        raise ValueError("Layer đã chọn không có âm thanh đang bật.")
    if target.exists():
        raise FileExistsError("Tệp MP3 đã tồn tại. Chọn tên khác.")
    executable = ffmpeg_tool("ffmpeg")
    with NamedTemporaryFile(prefix=".rinachi-mp3-", suffix=".mp3", dir=target.parent, delete=False) as file:
        temporary = Path(file.name)
    try:
        with TemporaryDirectory(prefix=".rinachi-mp3-", dir=target.parent, ignore_cleanup_errors=True) as folder:
            graph = Path(folder) / "audio.txt"
            inputs = audio_mix_graph(executable, project, audible, graph, ExportOptions(), 44100, 0, layer_mp3=True)
            args = ["-y", *inputs, "-/filter_complex", str(graph), "-map", "[out]", "-t", seconds(project.duration),
                    "-c:a", "libmp3lame", "-b:a", "192k", "-ar", "44100", str(temporary)]
            with ffmpeg_process(executable, args) as process:
                while process.poll() is None:
                    if cancelled.wait(.05):
                        raise RuntimeError("Đã hủy xuất MP3.")
        if cancelled.is_set():
            raise RuntimeError("Đã hủy xuất MP3.")
        os.rename(temporary, target)
    finally:
        temporary.unlink(missing_ok=True)
    return target



def encoding_args(suffix, options):
    codec = options.effective_codec(suffix)
    if codec == "vp9":
        args = ["libvpx-vp9", "-deadline", "good", "-cpu-used", "4"]
    elif codec == "hevc":
        args = ["libx265", "-preset", "veryfast", "-x265-params", "log-level=error"]
        if suffix in (".mp4", ".mov"):
            args += ["-tag:v", "hvc1"]
    else:
        args = ["libx264", "-preset", "veryfast"]
    if options.rate_control == "bitrate":
        args += ["-b:v", f"{options.video_kbps}k"]
    else:
        crf = options.crf + 8 if codec == "vp9" and options.rate_control == "legacy" else options.crf
        args += (["-b:v", "0"] if codec == "vp9" else []) + ["-crf", str(crf)]
    return args


def available_gpu_encoder(executable, project, suffix, options):
    codec = options.effective_codec(suffix)
    providers = ("qsv",) if codec == "vp9" else ("nvenc", "qsv", "amf")
    for provider in providers:
        args = [f"{codec}_{provider}"]
        if options.rate_control == "bitrate":
            args += (["-rc", "vbr"] if provider in ("nvenc", "amf") else []) + ["-b:v", f"{options.video_kbps}k"]
        elif provider == "nvenc":
            args += ["-rc", "vbr", "-b:v", "0", "-cq", str(max(1, options.crf))]
        elif provider == "qsv":
            args += ["-global_quality", str(max(1, options.crf))]
        else:
            args += ["-rc", "cqp", "-qp_i", str(options.crf), "-qp_p", str(options.crf)]
        if codec == "hevc" and suffix in (".mp4", ".mov"):
            args += ["-tag:v", "hvc1"]
        try:
            result = subprocess.run([
                executable, "-nostdin", "-v", "error", "-f", "lavfi", "-i",
                f"color=size={project.width}x{project.height}:rate={project.fps}", "-frames:v", "1",
                "-pix_fmt", "yuv420p", "-c:v", *args, "-f", "null", "-",
            ], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=4, creationflags=subprocess.CREATE_NO_WINDOW)
            if result.returncode == 0:
                return args
        except (OSError, subprocess.TimeoutExpired):
            continue
    return None


def copy_source(project):
    if len(project.clips) != 1:
        raise ValueError("Đóng gói nguyên bản cần một clip video nguyên vẹn và không có lớp phủ.")
    clip = project.clips[0]
    track = project.find_track(clip.track)
    if (project.color_settings != (0., 1., 1.) or clip.kind != "video" or not track.visible or track.muted or track.gain != 1
            or clip.start != 0 or clip.trim != 0 or clip.speed != 1 or clip.keys or clip.filters or clip.motions
            or clip.effect or clip.cover or clip.chroma or clip.crop or any(clip.crop_edges)
            or clip.audio_effects or clip.audio_tuning or clip.muted
            or any(value != DEFAULTS.get(key) for key, value in clip.base.items())):
        raise ValueError("Clip đã chỉnh sửa. Hãy chọn Mã hóa lại timeline.")
    _, duration, has_audio, _, _, _ = probe(Path(clip.path))
    if clip.duration != duration or has_audio != clip.has_audio:
        raise ValueError("Clip đã cắt hoặc tách tiếng. Hãy chọn Mã hóa lại timeline.")
    return clip.path


def remux_video(executable, video, target, source, export_id, include_audio=False):
    use_extra_source = source and source != video
    args = ["-y", "-i", video]
    if use_extra_source:
        args += ["-i", source]
    maps = ["-map", "0:v:0"] + (["-map", "0:a:0?"] if include_audio else [])
    with ffmpeg_process(executable, [
        *args, *maps, "-c", "copy", *metadata_args(target, 1 if use_extra_source else 0 if source else -1, export_id),
        str(target),
    ]) as process:
        process.wait()


def export_timeline(project, destination, options=None, *, update=None, cancel=None):
    def notify(stage, percent, message=""):
        if cancel is not None and cancel.is_set():
            raise CancelledError("Đã hủy xuất video.")
        if update is not None:
            update(stage, percent, message)

    notify(0, 5, "Đang kiểm tra dự án, layer và media.")
    project.validate()
    options = options or ExportOptions()
    suffix = destination.suffix.lower()
    options.validate(suffix)
    width, height = options.size(project.width, project.height)
    project = replace(project, width=width, height=height, fps=options.fps or project.fps)
    if not project.clips:
        raise ValueError("Thêm media trước khi xuất video.")
    if destination.exists():
        raise FileExistsError("Hãy chọn tên tệp xuất mới.")
    report = destination.with_suffix(destination.suffix + ".checksums.txt")
    if options.checksums and report.exists():
        raise FileExistsError("Báo cáo checksum đã tồn tại. Hãy chọn tên xuất mới.")
    for clip in project.clips:
        if clip.kind != "text" and clip.waveform is None and not Path(clip.path).is_file():
            raise FileNotFoundError(f"Không tìm thấy {Path(clip.path).name}")
    executable = ffmpeg_tool("ffmpeg")
    audio_codec = EXPORT_FORMATS[suffix][2]
    audible = [clip for clip in project.clips if clip.has_audio and not clip.muted and not project.find_track(clip.track).muted
               and not (clip.kind == "video" and (options.mute_source or options.source_gain == 0))]
    source = None if options.strip_metadata else next(
        (clip.path for clip in sorted(project.clips, key=lambda clip: clip.start) if clip.kind == "video"), None)
    export_id = str(uuid4()) if options.write_uuid else None
    original = copy_source(project) if options.mode == "copy" else None
    hardware = (available_gpu_encoder(executable, project, suffix, options)
                if options.prefer_gpu and not original else None)
    video_args = encoding_args(suffix, options)
    picture_filters = options.picture_filters(project.width, project.height)

    def frame_progress(index, count):
        notify(1, 15 + 75 * index // count)

    def render_to(path):
        notify(1, 15, "Đang kết xuất khung hình và hiệu ứng.")
        if hardware:
            try:
                render_video(executable, project, path, hardware, picture_filters, frame_progress)
                return
            except (OSError, RuntimeError, subprocess.SubprocessError):
                # The encoder may pass initialization and fail once it receives the full timeline.
                pass
        render_video(executable, project, path, video_args, picture_filters, frame_progress)
    # Reserve the output beside the destination so Windows gives it the destination folder's ACL.
    with NamedTemporaryFile(prefix=".rinachi-", suffix=suffix, dir=destination.parent, delete=False) as file:
        result = Path(file.name)
    try:
        with TemporaryDirectory(prefix=".rinachi-", dir=destination.parent, ignore_cleanup_errors=True) as folder:
            directory = Path(folder)
            if original:
                notify(2, 94, "Đang đóng gói video nguyên bản.")
                remux_video(executable, original, result, source, export_id, include_audio=True)
            elif audible or source or export_id:
                video = directory / ("video" + suffix)
                render_to(video)
                notify(2, 92, "Đang đóng gói hình ảnh và âm thanh.")
                if audible:
                    mux(executable, project, audible, video, result, directory, audio_codec, options, source, export_id)
                else:
                    remux_video(executable, str(video), result, source, export_id)
            else:
                render_to(result)
            notify(2, 98, "Đang lưu tệp đầu ra.")
            if options.checksums:
                with result.open("rb") as file:
                    sha256 = file_digest(file, "sha256").hexdigest()
                    file.seek(0)
                    md5 = file_digest(file, "md5").hexdigest()
                staged_report = directory / "checksums.txt"
                staged_report.write_text(f"Tệp: {destination.name}\nUUID: {export_id or '—'}\n"
                                         f"SHA-256: {sha256}\nMD5: {md5}\n", encoding="utf-8")
            notify(2, 99)
            os.rename(result, destination)
            if options.checksums:
                try:
                    os.rename(staged_report, report)
                except OSError:
                    destination.unlink()
                    raise
    finally:
        result.unlink(missing_ok=True)
