"""Short-lived sessions for an explicitly provisioned clone adapter only."""
import asyncio
import json
import math
import time
from pathlib import Path
from urllib.parse import urlsplit


def valid_token(s):
    return isinstance(s, str) and 0 < len(s) <= 8192 and s.isascii() and s.isprintable() and ' ' not in s


def read_grant(path):
    try:
        value = Path(path).read_text(encoding='utf-8-sig').strip()
    except (OSError, UnicodeError):
        raise RuntimeError("Không đọc được thông tin cấp quyền của clone.") from None
    if not valid_token(value):
        raise RuntimeError("Phiên ứng dụng không hợp lệ.")
    return value


class CloneSession:
    def __init__(self, session, socket, endpoint, app_id, grant_file):
        ws, api = urlsplit(socket), urlsplit(endpoint)
        if (ws.scheme != 'wss' or api.scheme != 'https' or not api.hostname
                or api.netloc != ws.netloc or api.username is not None
                or api.password is not None or api.query or api.fragment
                or not valid_token(app_id) or not grant_file):
            raise RuntimeError("Cần HTTPS cùng máy chủ WSS và định danh được cấp cho clone.")
        self.http, self.endpoint = session, endpoint
        self.app_id, self.grant_file = app_id, grant_file
        self.lock = asyncio.Lock()
        self.value, self.until = None, 0

    def invalidate(self, token):
        if self.value == token:
            self.value, self.until = None, 0

    async def get(self):
        async with self.lock:
            now = time.monotonic()
            if self.value and now < self.until:
                return self.value
            from capcut_stream import Retry
            headers = {'Authorization': 'Bearer ' + read_grant(self.grant_file)}
            async with self.http.post(self.endpoint, headers=headers, json={'app_id': self.app_id},
                                      allow_redirects=False, timeout=15) as resp:
                if resp.status in (429, 502, 503, 504):
                    raise Retry("Máy chủ cấp phiên đang bận.")
                if resp.status != 200:
                    raise RuntimeError(f"Không cấp được phiên clone (HTTP {resp.status}). Chưa gửi lời đọc.")
                buf = bytearray()
                async for block in resp.content.iter_chunked(4096):
                    buf.extend(block)
                    if len(buf) > 32768:
                        raise RuntimeError("Phản hồi cấp phiên quá lớn.")
            try:
                payload = json.loads(buf)
                token, ttl = payload['access_token'], payload['expires_in']
                if (not valid_token(token) or type(ttl) not in (int, float)
                        or not 0 < ttl <= 86400 or not math.isfinite(ttl)):
                    raise ValueError()
            except (KeyError, ValueError, TypeError):
                raise RuntimeError("Phản hồi cấp phiên không hợp lệ.") from None
            self.until = now + ttl - min(30, ttl / 5)
            if self.until <= time.monotonic():
                raise Retry("Phiên đã hết hạn trước khi nhận.")
            self.value = token
            return token

