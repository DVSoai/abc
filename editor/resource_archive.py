"""Extract the verified Kokoro distribution without following archive links."""

from pathlib import Path, PurePosixPath
import shutil
import sys
import tarfile


def extract(source, target, prefix, maximum):
    total = 0
    with tarfile.open(source, mode="r|bz2") as archive:
        for entry in archive:
            if entry.isdir():
                continue
            parts = PurePosixPath(entry.name).parts
            if (not entry.isfile() or len(parts) < 2 or parts[0] != prefix
                    or any(part in ("..", ".") or ":" in part or "\\" in part for part in parts)):
                raise ValueError(f"Tệp lưu trữ không hợp lệ: {entry.name}")
            total += entry.size
            if total > maximum:
                raise ValueError("Gói vượt giới hạn giải nén.")
            path = target.joinpath(*parts[1:])
            path.parent.mkdir(parents=True, exist_ok=True)
            with archive.extractfile(entry) as data, path.open("xb") as output:
                shutil.copyfileobj(data, output)


if __name__ == "__main__":
    extract(Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3], int(sys.argv[4]))
