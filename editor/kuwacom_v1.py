"""Optional, explicitly configured local kuwacom v1 server for the clone."""
import json
import os
from urllib.parse import urlsplit


def local_server():
    value = os.getenv("RINACHI_KUWACOM_V1", "").strip()
    if not value:
        return None
    parsed = urlsplit(value)
    if (parsed.scheme != "http" or parsed.hostname != "127.0.0.1"
            or not parsed.port or value.rstrip("/") != f"http://127.0.0.1:{parsed.port}"):
        raise ValueError("Máy chủ kuwacom phải dùng http://127.0.0.1 và cổng cục bộ.")
    return value.rstrip("/")


def resolve_type(rows, speaker):
    if not isinstance(rows, list) or not all(isinstance(x, dict) for x in rows):
        raise RuntimeError("Danh mục v1 không hợp lệ.")
    matches = [x.get("type") for x in rows if x.get("id") == speaker]
    if not matches:
        raise RuntimeError(f"Máy chủ v1 thiếu {speaker}. Chưa gửi văn bản.")
    kind = matches[0]
    if (len(matches) != 1 or type(kind) is not int or kind < 0
            or sum(x.get("type") == kind for x in rows) != 1):
        raise RuntimeError("Mã giọng v1 không xác định duy nhất. Chưa gửi văn bản.")
    return kind


async def export(server, speaker, text, target, progress):
    import aiohttp
    from capcut_stream import LIMIT, Retry, assemble, chunks
    async with aiohttp.ClientSession(cookie_jar=aiohttp.DummyCookieJar(),
            timeout=aiohttp.ClientTimeout(total=115, sock_connect=5)) as session:
        async def fetch(route, params, limit):
            try:
                async with session.get(server + route, params=params, allow_redirects=False) as response:
                    if response.status != 200:
                        exc = Retry if response.status in (429, 502, 503, 504) else RuntimeError
                        raise exc(f"Máy chủ v1 trả lỗi HTTP {response.status}.")
                    buf = bytearray()
                    async for block in response.content.iter_chunked(65536):
                        if len(buf) + len(block) > limit:
                            raise RuntimeError("Phản hồi v1 vượt giới hạn.")
                        buf.extend(block)
                    return bytes(buf)
            except (aiohttp.ClientError, TimeoutError):
                raise Retry("Không nhận được phản hồi từ máy chủ v1 cục bộ.") from None

        async def take(part):
            try:
                rows = json.loads(await fetch("/v1/models", {}, 1024 * 1024))
            except (ValueError, UnicodeError):
                raise RuntimeError("Không đọc được danh mục v1.") from None
            kind = resolve_type(rows, speaker)
            data = await fetch("/v1/synthesize", dict(type=kind, text=part, method="buffer",
                                pitch=10, speed=10, volume=10), LIMIT)
            if data[:4] != b"RIFF" or data[8:12] != b"WAVE":
                raise Retry("Máy chủ v1 không trả WAV.")
            return data
        await assemble(target, chunks(text), take, progress)

