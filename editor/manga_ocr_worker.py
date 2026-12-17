"""Run the installed Manga page detector and OCR 48px on the CPU."""

import asyncio
import os
from pathlib import Path
import sys
from types import ModuleType


def configure_runtime(runtime):
    sys.path.insert(0, str(runtime / "site"))
    source = runtime / "source" / "manga_translator"
    for suffix in ("", "detection", "ocr", "inpainting"):
        name = ".".join(filter(None, ("manga_translator", suffix)))
        package = ModuleType(name)
        package.__package__ = name
        package.__path__ = [str(source / suffix)]
        sys.modules[name] = package

    import torch
    torch.set_num_threads(min(4, os.cpu_count() or 1))


def read_image(image):
    import numpy as np
    from PIL import Image, ImageOps

    with Image.open(image) as opened:
        if opened.width * opened.height > 50_000_000:
            raise ValueError("Ảnh vượt 50 triệu điểm ảnh.")
        return np.asarray(ImageOps.exif_transpose(opened).convert("RGB")).copy()


def local_model(model_class, directory):
    class LocalModel(model_class):
        @property
        def model_dir(self):
            return str(directory)

        async def download(self, *args, **kwargs):
            raise RuntimeError(f"Thiếu model trong {directory.name}. Hãy kiểm tra Tài nguyên.")

    return LocalModel()


def reading_order(rows, direction):
    left_to_right = 1 if direction == "ltr" else -1
    bands = []
    for region in sorted(rows, key=lambda row: row.xyxy[1]):
        _, top, _, bottom = region.xyxy
        if bands:
            _, first_top, _, first_bottom = bands[-1][0].xyxy
            if top - first_top <= min(24, (first_bottom - first_top) / 2, (bottom - top) / 2):
                bands[-1].append(region)
                continue
        bands.append([region])
    return [region for band in bands for region in sorted(band, key=lambda row: left_to_right * row.xyxy[0])]


async def detect_text(rgb, detector_model, ocr_model, detection_size=1536, direction="rtl"):
    import torch
    from manga_translator.config import OcrConfig
    from manga_translator.detection.default import DefaultDetector
    from manga_translator.ocr.model_48px import Model48pxOCR

    detector = local_model(DefaultDetector, detector_model)
    await detector.load("cpu")
    try:
        with torch.inference_mode():
            rows, mask, _ = await detector.detect(rgb, detection_size, .5, .7, 2.3, False, False, False)
    finally:
        await detector.unload()
    if not rows:
        return [], mask
    ocr = local_model(Model48pxOCR, ocr_model)
    try:
        await ocr.load("cpu")
        with torch.inference_mode():
            rows = await ocr.recognize(rgb, rows, OcrConfig())
    finally:
        await ocr.unload()
    rows = reading_order((row for row in rows if row.text and row.text.strip()), direction)
    return rows, mask


async def read_page(image, runtime, detector_model, ocr_model, size=1536, direction="rtl"):
    configure_runtime(runtime)
    rows, _ = await detect_text(read_image(image), detector_model, ocr_model, size, direction)
    return "\n".join(row.text.strip() for row in rows)


if __name__ == "__main__":
    os.environ.update(HF_HUB_OFFLINE="1", TRANSFORMERS_OFFLINE="1", TORCH_FORCE_WEIGHTS_ONLY_LOAD="1")
    print(asyncio.run(read_page(*(Path(arg).resolve() for arg in sys.argv[1:5]),
                                int(sys.argv[5]) if len(sys.argv)>5 else 1536,
                                sys.argv[6] if len(sys.argv)>6 else "rtl")))
