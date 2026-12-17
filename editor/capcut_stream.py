"""Independent TTS worker. The optional WebSocket adapter is a clone contract,
not an implementation of an undocumented CapCut authentication protocol."""
import asyncio
import io
import json
import os
from pathlib import Path
import re
import subprocess
from tempfile import TemporaryDirectory
from urllib.parse import urlsplit
import wave

from capcut_voice_catalog import direct_voices

LIMIT = 128 * 1024 * 1024


class Retry(Exception):
    pass


class Expired(Retry):
    pass


def chunks(text, limit=240):
    text = text.strip()
    if not text or not 1 <= limit or len(text) > 100000:
        raise ValueError("Nhập từ 1 đến 100.000 ký tự.")
    if len(text) <= limit:
        return [text]
    result = []
    for sentence in re.split(r"(?<=[.!?。！？])\s+", text):
        sentence = sentence.strip()
        while len(sentence) > limit:
            pos = sentence.rfind(" ", 0, limit + 1)
            cut = pos if pos > limit // 2 else limit
            result.append(sentence[:cut].strip())
            sentence = sentence[cut:].strip()
        if sentence:
            result.append(sentence)
    return result


def check_wav(file, exact=False):
    try:
        with wave.open(file, "rb") as source:
            ch, width, rate, frames, kind, _ = source.getparams()
            if kind != "NONE" or not frames or rate < 8000 or (exact and (ch, width, rate) != (1, 2, 24000)):
                raise Retry("Định dạng PCM không hợp lệ.")
            count = 0
            active = False
            while True:
                data = source.readframes(16384)
                if not data:
                    break
                count += len(data)
                active = active or any(data)
            if count != frames * width * ch or not active:
                raise Retry("WAV thiếu dữ liệu hoặc không có tiếng.")
            return frames
    except (EOFError, wave.Error) as error:
        raise Retry("Không đọc được WAV.") from error


def pcm(data):
    if not 44 < len(data) <= LIMIT:
        raise Retry("Dung lượng âm thanh không hợp lệ.")
    if data.startswith(b"RIFF"):
        frames = check_wav(io.BytesIO(data))
        with wave.open(io.BytesIO(data), "rb") as source:
            if source.getparams()[:3] == (1, 2, 24000):
                return source.readframes(frames)
    try:
        out = subprocess.run(["ffmpeg", "-nostdin", "-v", "error", "-xerror", "-protocol_whitelist",
                              "pipe", "-i", "pipe:0", "-vn", "-ac", "1", "-ar", "24000",
                              "-fs", str(LIMIT), "-f", "s16le", "pipe:1"], input=data, capture_output=True,
                             timeout=60, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
    except subprocess.TimeoutExpired as error:
        raise Retry("Giải mã quá thời gian.") from error
    if out.returncode or len(out.stdout) >= LIMIT or len(out.stdout) % 2 or not any(out.stdout):
        raise Retry("Không giải mã được đoạn giọng.")
    return out.stdout


async def stream_take(session, url, token, speaker, text):
    import aiohttp
    headers = {"Authorization": "Bearer " + token} if token else {}
    async with session.ws_connect(url, headers=headers, heartbeat=15, max_msg_size=4*1024*1024) as ws:
        await ws.send_json({"speaker": speaker, "text": text, "format": "wav"})
        buffer = bytearray()
        async for msg in ws:
            if msg.type == aiohttp.WSMsgType.BINARY and not msg.data.lstrip().startswith(b"{"):
                if len(buffer) + len(msg.data) > LIMIT:
                    raise ValueError("Âm thanh vượt 128 MiB.")
                buffer.extend(msg.data)
            elif msg.type in (aiohttp.WSMsgType.TEXT, aiohttp.WSMsgType.BINARY):
                try:
                    event = json.loads(msg.data)
                except (ValueError, UnicodeError):
                    if msg.type == aiohttp.WSMsgType.TEXT:
                        raise Retry("Thông báo WebSocket không hợp lệ.") from None
                    if len(buffer) + len(msg.data) > LIMIT:
                        raise ValueError("Âm thanh vượt 128 MiB.")
                    buffer.extend(msg.data)
                    continue
                if not isinstance(event, dict):
                    raise ValueError("Phản hồi phiên không hợp lệ.")
                if event.get("type") == "done":
                    if event.get("speaker") != speaker or event.get("bytes") != len(buffer):
                        raise Retry("Thiếu âm thanh hoặc sai ID giọng.")
                    return bytes(buffer)
                if event.get("type") == "expired":
                    raise Expired("Phiên cấp cho ứng dụng đã hết hạn.")
                if event.get("type") != "progress":
                    raise RuntimeError("Dịch vụ từ chối tạo giọng.")
        raise Retry("Mất kết nối khi nhận âm thanh.")


async def assemble(target, parts, receive, progress=None, timeout=120, delay=.5):
    target = Path(target)
    with TemporaryDirectory(dir=target.parent, prefix="capcut-") as directory:
        tmp = Path(directory)/"joined.wav"
        with wave.open(str(tmp), "wb") as output:
            output.setparams((1, 2, 24000, 0, "NONE", "not compressed"))
            for index, part in enumerate(parts, 1):
                for attempt in range(3):
                    if progress:
                        progress(index, len(parts), attempt + 1)
                    try:
                        data = await asyncio.wait_for(receive(part), timeout)
                        raw = await asyncio.to_thread(pcm, data)
                        break
                    except (Retry, asyncio.TimeoutError) as error:
                        if attempt == 2:
                            detail = str(error) or "Quá thời gian chờ."
                            raise RuntimeError(f"Đoạn {index}/{len(parts)} lỗi sau 3 lần thử. {detail}") from error
                        await asyncio.sleep(delay * 2**attempt)
                output.writeframesraw(raw)
        check_wav(str(tmp), exact=True)
        await asyncio.sleep(0)
        os.replace(tmp, target)


async def synthesize(service, speaker, text, target, progress=None):
    if not speaker or not text.strip():
        raise ValueError("Chọn giọng và nhập lời đọc.")
    if service:
        from review_providers import capcut_audio
        async def private(part):
            return await asyncio.to_thread(capcut_audio, service, speaker, part)
        return await assemble(target, [text], private, progress, timeout=185)
    if speaker not in {v["id"] for v in direct_voices()}:
        raise ValueError("Chọn giọng trong danh mục CapCut.")
    url = os.getenv("RINACHI_TTS_ADAPTER_WSS", "").strip()
    endpoint = os.getenv("RINACHI_TTS_SESSION_HTTPS", "").strip()
    path = os.getenv("RINACHI_TTS_APP_GRANT_FILE" if endpoint else "RINACHI_TTS_ADAPTER_TOKEN_FILE", "")
    parsed = urlsplit(url)
    if parsed.scheme != "wss" or not parsed.hostname or parsed.username or parsed.password or parsed.query or parsed.fragment or not path:
        if not url:
            raise RuntimeError("URL trống. Bản này chưa tích hợp máy chủ CapCut trực tiếp và chưa cấu hình máy chủ trung gian. Chưa gửi yêu cầu mạng.")
        if not path:
            raise RuntimeError("Thiếu cấu hình tệp xác thực cho máy chủ trung gian. Chưa gửi yêu cầu mạng.")
        raise RuntimeError("Địa chỉ WebSocket của máy chủ trung gian không hợp lệ. Chưa gửi yêu cầu mạng.")
    try:
        import aiohttp
    except ImportError:
        raise RuntimeError("Thiếu thư viện aiohttp cho kết nối trực tiếp.") from None
    async with aiohttp.ClientSession(timeout=aiohttp.ClientTimeout(total=120, sock_connect=15),
                                     cookie_jar=aiohttp.DummyCookieJar()) as session:
        from clone_session import CloneSession, read_grant
        issuer = CloneSession(session, url, endpoint, os.getenv("RINACHI_TTS_APP_ID", ""), path) if endpoint else None

        async def receive(part):
            token = None
            try:
                token = await issuer.get() if issuer else read_grant(path)
                return await stream_take(session, url, token, speaker, part)
            except Expired:
                if issuer:
                    issuer.invalidate(token)
                raise
            except aiohttp.WSServerHandshakeError as error:
                if issuer and error.status == 401:
                    issuer.invalidate(token)
                if error.status in (401, 429, 503):
                    raise Retry(f"Kết nối bị từ chối ({error.status}).") from None
                raise RuntimeError(f"Lỗi kết nối giọng ({error.status}).") from None
            except aiohttp.ClientError:
                raise Retry("Lỗi kết nối dịch vụ giọng.") from None
        await assemble(target, chunks(text), receive, progress)
