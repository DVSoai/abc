"""Keep OCR and image restoration local and render translated text over the clean image."""

import asyncio
import json
import os
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
from manga_ocr_worker import configure_runtime, detect_text, local_model, read_image


def text_mask(rgb, rows, predicted):
    import cv2
    import numpy as np

    height, width = rgb.shape[:2]
    allowed = np.zeros((height, width), dtype=np.uint8)
    boxes = []
    for row in rows:
        points = np.rint(row.pts).astype(np.int32)
        cv2.fillConvexPoly(allowed, points, 255)
        left, top = points.min(axis=0)
        right, bottom = points.max(axis=0)
        pad = max(3, round(min(right - left, bottom - top) * .12))
        boxes.append((max(0, int(left) - pad), max(0, int(top) - pad),
                      min(width, int(right) + pad), min(height, int(bottom) + pad)))
    if predicted is None:
        raise RuntimeError("Model phát hiện chữ không trả mặt nạ.")
    predicted = cv2.resize(predicted, (width, height))
    cutoff = .125 if predicted.max() <= 1 else 32
    kernel = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9))
    mask = cv2.bitwise_and((predicted > cutoff).astype(np.uint8) * 255, cv2.dilate(allowed, kernel))
    mask = cv2.dilate(mask, kernel)
    if not mask.any():
        raise RuntimeError("Mặt nạ chữ trống. Chưa xuất trang đã xóa chữ.")
    return mask, boxes


def blend_restored_background(rgb, clean, mask, boxes):
    import cv2
    import numpy as np

    repaired = np.where(mask[:, :, None] > 0, clean.astype(np.uint8), rgb)
    # A flat speech bubble can otherwise show the inpainted stroke as a slight color shift.
    edge = (cv2.dilate(mask, np.ones((7, 7), dtype=np.uint8)) > 0) & (mask == 0)
    height, width = mask.shape
    for left, top, right, bottom in boxes:
        area = np.s_[max(0, top - 6):min(height, bottom + 6), max(0, left - 6):min(width, right + 6)]
        nearby = rgb[area][edge[area]]
        if len(nearby) < 24:
            continue
        low, median, high = np.percentile(nearby, [5, 50, 95], axis=0)
        if np.max(high - low) <= 4:
            repaired[area][mask[area] > 0] = np.rint(median).astype(np.uint8)
    return repaired


def draw_translation(image, boxes, translations, target, font_size=0):
    from PIL import ImageDraw, ImageFont

    fonts = Path(os.environ.get("WINDIR", r"C:\Windows")) / "Fonts"
    font_name = {"ja": "meiryo.ttc", "zh": "msyh.ttc", "ko": "malgun.ttf"}.get(target, "arial.ttf")
    font_path = fonts / font_name
    if not font_path.is_file():
        raise RuntimeError(f"Thiếu phông chữ Windows {font_name}.")
    draw = ImageDraw.Draw(image)
    for (left, top, right, bottom), text in zip(boxes, translations, strict=True):
        width, height = right - left, bottom - top
        for size in range(font_size or max(6, min(80, height)), 3, -1):
            font = ImageFont.truetype(str(font_path), size)
            words = text.split() if target not in ("ja", "zh") else list(text)
            separator = " " if target not in ("ja", "zh") else ""
            lines = [""]
            for word in words:
                proposed = separator.join(filter(None, (lines[-1], word)))
                if lines[-1] and draw.textlength(proposed, font=font) > width:
                    lines.append(word)
                else:
                    lines[-1] = proposed
            spacing = max(1, size // 10)
            paragraph = "\n".join(lines)
            bounds = draw.multiline_textbbox((0, 0), paragraph, font=font, spacing=spacing, align="center")
            if bounds[2] - bounds[0] <= width and bounds[3] - bounds[1] <= height:
                break
        else:
            raise RuntimeError(f"Bản dịch quá dài để đặt vào vùng chữ: {text}")
        x = left + (width - bounds[2] + bounds[0]) / 2 - bounds[0]
        y = top + (height - bounds[3] + bounds[1]) / 2 - bounds[1]
        draw.multiline_text((x, y), paragraph, font=font, align="center", spacing=spacing, fill="#181818")


def detect_language(text):
    for lower, upper, language in (("\u3040", "\u30ff", "ja"), ("\uac00", "\ud7af", "ko"), ("\u3400", "\u9fff", "zh")):
        if any(lower <= char <= upper for char in text):
            return language
    import py3langid
    return py3langid.classify(text)[0]


async def prepare(request):
    runtime = Path(request["runtime"])
    configure_runtime(runtime)
    import numpy as np
    import torch
    from PIL import Image
    from manga_translator.config import InpainterConfig
    from manga_translator.inpainting.inpainting_lama_mpe import LamaMPEInpainter

    rgb = read_image(request["image"])
    rows, predicted = await detect_text(rgb, Path(request["detector"]), Path(request["ocr"]),
                                        request["detectionSize"], request["readingOrder"])
    originals = [row.text.strip() for row in rows]
    source = request["source"]
    boxes = []
    mask_pixels = 0
    if rows:
        if request["detectLanguage"] and not source:
            source = detect_language(" ".join(originals))
        mask, boxes = text_mask(rgb, rows, predicted)
        mask_pixels = int(np.count_nonzero(mask))
        lama = local_model(LamaMPEInpainter, Path(request["lama"]))
        await lama.load("cpu")
        try:
            with torch.inference_mode():
                clean = await lama.inpaint(rgb, mask, InpainterConfig(inpainting_precision="fp32"),
                                           request["inpaintingSize"])
        finally:
            await lama.unload()
        restored = blend_restored_background(rgb, clean, mask, boxes)
    else:
        restored = rgb
    Image.fromarray(restored).save(request["clean"], format="PNG")
    return {"original": originals, "translated": [], "language": source,
            "regions": boxes, "maskPixels": mask_pixels}


def run(request):
    phase = request["phase"]
    if phase == "prepare":
        return asyncio.run(prepare(request))
    if phase == "translate":
        sys.path.insert(0, str(Path(request["runtime"]) / "site"))
        from local_translation import translate_ct2
        return translate_ct2(request["texts"], Path(request["m2m"]), request["source"], request["target"])
    if phase != "render":
        raise ValueError("Bước xử lý Manga không hợp lệ.")
    from PIL import Image
    sys.path.insert(0, str(Path(request["runtime"]) / "site"))
    with Image.open(request["clean"]) as opened:
        canvas = opened.convert("RGB")
    draw_translation(canvas, request["regions"], request["translated"], request["target"], request["fontSize"])
    canvas.save(request["output"], format="PNG")
    return {}


if __name__ == "__main__":
    os.environ.update(HF_HUB_OFFLINE="1", TRANSFORMERS_OFFLINE="1", TORCH_FORCE_WEIGHTS_ONLY_LOAD="1")
    print(json.dumps(run(json.load(sys.stdin)), ensure_ascii=False))
