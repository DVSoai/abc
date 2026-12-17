"""Virtual videos. Plain v1 is readable by the original decode_project."""
import bisect
import hmac
import json
import math
import os
import re
import struct
from pathlib import Path
import sys
import tempfile
import zlib

LIMIT = 8 * 1024 * 1024
MAGIC = b"RNCX\x01"
VIDEO = {".mp4", ".mkv", ".mov", ".avi", ".webm", ".ts", ".flv", ".m4v", ".mts", ".m2ts", ".wmv", ".mpeg", ".mpg", ".3gp", ".3g2"}
INVALID = "Tệp ghép ảo không hợp lệ hoặc bị hỏng."


def transform(body, key, nonce):
    result = bytearray()
    for pos in range(0, len(body), 32):
        salt = b"RNCX-stream\0" + nonce + (pos // 32).to_bytes(8, "big")
        block = hmac.digest(key, salt, "sha256")
        result.extend(a ^ b for a, b in zip(block, body[pos:pos + 32]))
    return bytes(result)


def project_key():
    # Only explicit owner-supplied project keys. No installation or cache lookup.
    value = os.getenv("RINACHI_RNV_KEY_HEX", "").strip()
    filename = os.getenv("RINACHI_RNV_KEY_FILE", "").strip()
    if not value and filename:
        path = Path(filename)
        if not path.is_absolute() or len(path.drive) != 2 or not path.is_file():
            raise ValueError("Chọn tệp khóa dự án cục bộ bằng đường dẫn đầy đủ.")
        with path.open("rb") as stream:
            raw = stream.read(257)
        if len(raw) == 32:
            return raw
        try:
            value = raw.decode("ascii").strip()
        except UnicodeError:
            raise ValueError("Cần khóa dự án thô 32 byte hoặc 64 ký tự hex. Tệp đóng gói không dùng trực tiếp được.") from None
        if not value or len(raw) > 256:
            raise ValueError("Tệp khóa dự án trống hoặc không hợp lệ.")
    try:
        key = bytes.fromhex(value)
    except ValueError:
        raise ValueError("Khóa dự án cần 64 ký tự hex.") from None
    if key and len(key) != 32:
        raise ValueError("Khóa định dạng dự án cần đúng 32 byte.")
    return key


def encode(data):
    key = project_key()
    if not key:
        return data
    nonce = os.urandom(16)
    body = transform(zlib.compress(data), key, nonce)
    header = MAGIC + nonce
    return header + hmac.digest(key, header + body, "sha256") + body


def decode(data):
    if data.startswith(MAGIC):
        if len(data) <= 53:
            raise ValueError(INVALID)
        key = project_key()
        if len(key) != 32:
            raise ValueError("Thiếu khóa dự án RNCX. Cấu hình RINACHI_RNV_KEY_FILE hoặc RINACHI_RNV_KEY_HEX.")
        nonce, tag, body = data[5:21], data[21:53], data[53:]
        if not body or not hmac.compare_digest(tag, hmac.digest(key, data[:21] + body, "sha256")):
            raise ValueError("Sai khóa định dạng hoặc tệp RNCX đã thay đổi.")
        compressed = transform(body, key, nonce)
        inflater = zlib.decompressobj()
        data = inflater.decompress(compressed, LIMIT * 4 + 1)
        if len(data) > LIMIT * 4 or not inflater.eof or inflater.unused_data:
            raise ValueError(INVALID)
    return json.loads(data.decode("utf-8-sig"))


def local(value):
    if not isinstance(value, str) or any(ord(c) < 32 for c in value):
        raise ValueError(INVALID)
    path = Path(value).expanduser()
    if not path.is_absolute() or len(path.drive) != 2 or ":" in value[2:] or path.suffix.lower() not in VIDEO:
        raise ValueError("Chỉ nhận đường dẫn tuyệt đối tới video cục bộ.")
    return path


def check_video(path, size):
    if re.search(r"\.(part|partial|crdownload)(\.|$)", path.name, re.I):
        raise ValueError("Tệp media đang tải dở. Hãy chờ tải xong.")
    if path.suffix.lower() not in {".mp4", ".mov", ".m4v", ".3gp", ".3g2"}:
        return
    known = {b"moof", b"free", b"mdat", b"moov", b"wide", b"sidx", b"skip", b"styp", b"ftyp", b"uuid"}
    offset, found = 0, set()
    with path.open("rb") as stream:
        while offset < size:
            stream.seek(offset)
            header = stream.read(8)
            if not offset and (len(header) < 8 or header[4:] not in known):
                return
            if len(header) < 8:
                raise ValueError("Video MP4 bị cắt giữa chừng.")
            length, kind = struct.unpack(">I4s", header)
            minimum = 8
            if length == 1:
                length = int.from_bytes(stream.read(8), "big")
                minimum = 16
            elif not length:
                length = size - offset
            if length < minimum or length > size - offset:
                raise ValueError("Video MP4 bị cắt giữa chừng.")
            found.add(kind)
            offset += length
    if not {b"moov", b"mdat"} <= found:
        raise ValueError("Video MP4 thiếu dữ liệu hình hoặc chỉ mục.")


def verify(row, legacy=False):
    p = local(row.get("path"))
    stat = p.stat()
    stamp = (row.get("stamp", 0) - 621355968000000000) * 100 if legacy else row.get("mtime_ns")
    if not p.is_file() or stat.st_size != row.get("size") or stat.st_mtime_ns != stamp:
        raise ValueError("Tập gốc đã thay đổi, hãy ghép lại: " + p.name)
    check_video(p, stat.st_size)
    return p


def inspect(p):
    from timeline_project import probe
    stat = p.stat()
    kind, length, audio, width, height, _ = probe(p)
    if kind != "video":
        raise ValueError("Nguồn không có hình: " + p.name)
    return dict(path=str(p), duration=length / 1000, size=stat.st_size, mtime_ns=stat.st_mtime_ns,
                width=width, height=height, has_audio=audio)


def create(dest, files):
    if dest.suffix.lower() != ".rnv" or not isinstance(files, list) or not 2 <= len(files) <= 20000:
        raise ValueError("Cần 2 đến 20.000 tập để tạo .rnv.")
    if dest.exists():
        raise FileExistsError("Tệp đích đã tồn tại.")
    rows = [inspect(local(p)) for p in files]
    data = json.dumps(dict(format="rinachi_virtual_video", version=1, title=dest.stem, sources=rows),
                      ensure_ascii=False, separators=(",", ":")).encode()
    if len(data) > LIMIT * 4:
        raise ValueError("Danh sách quá lớn.")
    data = encode(data)
    if len(data) > LIMIT:
        raise ValueError("Danh sách tập vượt 8 MiB.")
    with tempfile.NamedTemporaryFile(dir=dest.parent, delete=False) as f:
        tmp = Path(f.name)
        try:
            f.write(data)
            f.close()
            for row in rows:
                verify(row)
            tmp.rename(dest)  # Windows refuses to replace an existing destination
        finally:
            f.close()
            tmp.unlink(missing_ok=True)


def load(path):
    with Path(path).open("rb") as f:
        data = f.read(LIMIT + 1)
    if len(data) > LIMIT:
        raise ValueError(INVALID)
    try:
        obj = decode(data)
        legacy = obj["format"] == "rinachi-clone-playlist-1"
        if not legacy and (obj["format"] != "rinachi_virtual_video" or obj["version"] != 1):
            raise ValueError(INVALID)
        rows = obj["sources"]
        if not isinstance(rows, list) or not 2 <= len(rows) <= 20000:
            raise ValueError(INVALID)
        starts, total = [], 0.
        for i, row in enumerate(rows):
            p = verify(row, legacy)
            if legacy:
                rows[i] = row = inspect(p)
            row["path"] = str(p)
            duration = float(row["duration"])
            if not math.isfinite(duration) or duration <= 0 or not math.isfinite(total + duration):
                raise ValueError(INVALID)
            starts.append(total)
            row.update(start=total, duration=duration)
            total += duration
        return dict(sources=rows, starts=starts, duration=total)
    except (KeyError, AttributeError, TypeError, OverflowError, RecursionError, zlib.error) as e:
        raise ValueError(INVALID) from e


def source_at(data, seconds):
    index = max(0, bisect.bisect_right(data["starts"], seconds) - 1)
    row = data["sources"][index]
    return index, max(0., min(row["duration"], seconds - row["start"]))


def expand(path):
    return [Path(r["path"]) for r in load(path)["sources"]]


if __name__ == "__main__":
    try:
        action, name = sys.argv[1:]
        if action == "create":
            create(Path(name), json.loads(sys.stdin.buffer.read().decode("utf-8-sig")))
        elif action == "expand":
            print(json.dumps(list(map(str, expand(name)))))
        elif action == "play":
            from rnv_player import show
            show(Path(name), load(name))
    except (OSError, ValueError, RuntimeError) as exc:
        sys.exit(str(exc))
