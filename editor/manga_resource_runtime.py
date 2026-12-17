"""Prepare and probe the isolated Manga CPU resource installation."""

from pathlib import Path, PurePosixPath
import json
import os
import runpy
import shutil
import stat
import sys
import zipfile


def unpack(archive, target, prefix=""):
    size = 0
    with zipfile.ZipFile(archive) as source:
        for entry in source.infolist():
            if entry.is_dir():
                continue
            parts = PurePosixPath(entry.filename).parts
            if (not parts or any(part in ("..", ".", "/") or ":" in part or "\\" in part for part in parts)
                    or stat.S_ISLNK(entry.external_attr >> 16) or (prefix and parts[0] != prefix)):
                raise ValueError(f"Tệp lưu trữ không hợp lệ: {entry.filename}")
            size += entry.file_size
            if size > 250_000_000:
                raise ValueError("Gói Manga vượt giới hạn giải nén.")
            path = target.joinpath(*parts[bool(prefix):])
            path.parent.mkdir(parents=True, exist_ok=True)
            with source.open(entry) as item, path.open("xb") as output:
                shutil.copyfileobj(item, output)


def prepare(root, revision):
    unpack(root / "python.zip", root / "python")
    unpack(root / "source.zip", root / "source", "manga-image-translator-" + revision)


def probe(root):
    site = root / "site"
    sys.path[:0] = [str(site), str(root / "source")]
    os.environ["HF_HUB_OFFLINE"] = "1"
    os.environ["TRANSFORMERS_OFFLINE"] = "1"
    import cv2
    import ctranslate2
    import sentencepiece
    import torch
    import torchvision
    from importlib.util import find_spec

    if torch.version.cuda or find_spec("manga_translator") is None:
        raise RuntimeError("Bộ Manga CPU chưa sẵn sàng.")
    (root / "ready.json").write_text(json.dumps({
        "torch": torch.__version__, "torchvision": torchvision.__version__, "opencv": cv2.__version__,
        "ctranslate2": ctranslate2.__version__, "sentencepiece": sentencepiece.__version__,
    }), encoding="utf-8")


if __name__ == "__main__":
    mode, location, *args = sys.argv[1:]
    root = Path(location)
    if mode == "unpack":
        prepare(root, args[0])
    elif mode == "unpack-python":
        unpack(root / "python.zip", root / "python")
    elif mode == "probe-python":
        if sys.version_info[:3] != (3, 12, 10):
            raise RuntimeError("Bộ Python cục bộ sai phiên bản.")
        (root / "ready.json").write_text(json.dumps({"python": sys.version.split()[0]}), encoding="utf-8")
    elif mode == "probe":
        probe(root)
    elif mode == "pip":
        sys.path.insert(0, str(root / "pip-25.1.1-py3-none-any.whl"))
        sys.argv[:] = ["pip", "--isolated", *args]
        runpy.run_module("pip", run_name="__main__")
    else:
        raise ValueError("Thao tác chuẩn bị Manga không hợp lệ.")
