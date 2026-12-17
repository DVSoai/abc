from base64 import b64decode
import json
import os
import re
import sys
from urllib.error import HTTPError, URLError
from urllib.parse import urlencode, urlsplit
from urllib.request import HTTPRedirectHandler, Request, build_opener


GEMINI_API = "https://generativelanguage.googleapis.com/v1beta/models"
MAX_AUDIO_BYTES = 64 * 1024 * 1024
CAPCUT_CAST = {
    "male": ("BV075_streaming", "Thanh Niên Tự Tin"),
    "female": ("BV074_streaming", "Cô Gái Hoạt Ngôn"),
}


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


def request_data(url, label, *, key=None, headers=None, payload=None, limit=2 * 1024 * 1024, timeout=20):
    headers = dict(headers or {})
    if key:
        headers["x-goog-api-key"] = key
    data = None
    if payload is not None:
        data = json.dumps(payload, ensure_ascii=False).encode("utf-8")
        headers["Content-Type"] = "application/json"
    try:
        with build_opener(NoRedirect()).open(Request(url, data=data, headers=headers), timeout=timeout) as response:
            body = response.read(limit + 1)
    except HTTPError as error:
        guidance = {400: "Kiểm tra cấu hình và tham số.", 401: "Kiểm tra thông tin truy cập.",
                    403: "Kiểm tra quyền của khóa hoặc dịch vụ.", 404: "Kiểm tra model hoặc URL dịch vụ.",
                    429: "Đã chạm giới hạn của dịch vụ. Hãy thử lại sau."}
        detail = guidance.get(error.code, "Hãy kiểm tra dịch vụ và thử lại.")
        raise RuntimeError(f"{label} trả lỗi HTTP {error.code}. {detail}") from None
    except (URLError, TimeoutError):
        raise RuntimeError(f"Không kết nối được với {label}.") from None
    if len(body) > limit:
        raise RuntimeError(f"Phản hồi từ {label} quá lớn.")
    return body


def response_json(body, label):
    try:
        return json.loads(body)
    except (ValueError, UnicodeError):
        raise RuntimeError(f"{label} trả về dữ liệu không hợp lệ.") from None


def gemini_models(key):
    models = []
    query = {"pageSize": 100}
    while True:
        page = response_json(request_data(f"{GEMINI_API}?{urlencode(query)}", "Gemini", key=key), "Gemini")
        for model in page.get("models", []):
            name = model.get("name", "").removeprefix("models/")
            if name.startswith("gemini-") and "generateContent" in model.get("supportedGenerationMethods", ()) and not any(
                    part in name for part in ("-image", "-tts", "-live", "-audio", "-robotics", "-embedding")):
                models.append(name)
        if not page.get("nextPageToken"):
            break
        query["pageToken"] = page["nextPageToken"]
    if not models:
        raise RuntimeError("Không tìm thấy model Gemini viết lời dẫn khả dụng cho khóa này.")
    return sorted(set(models), key=lambda name: ("flash" not in name, "preview" in name, name))


def gemini_text(key, model, instructions, source):
    if not re.fullmatch(r"[a-zA-Z0-9._-]+", model):
        raise ValueError("Tên model Gemini không hợp lệ.")
    payload = {"systemInstruction": {"parts": [{"text": instructions}]},
               "contents": [{"role": "user", "parts": [{"text": source}]}]}
    data = response_json(request_data(f"{GEMINI_API}/{model}:generateContent", "Gemini", key=key,
                                      payload=payload, timeout=90), "Gemini")
    candidate = (data.get("candidates") or [{}])[0]
    parts = candidate.get("content", {}).get("parts", [])
    words = "\n".join(part.get("text", "").strip() for part in parts if not part.get("thought")).strip()
    if not words or candidate.get("finishReason") == "MAX_TOKENS":
        raise RuntimeError("Gemini không trả về lời dẫn hoàn chỉnh. Hãy đổi model hoặc chọn ít clip hơn.")
    return words


def capcut_service_url(value):
    value = value.strip().rstrip("/")
    parts = urlsplit(value)
    port = parts.port
    if (
        parts.scheme not in ("http", "https") or not parts.hostname or port == 0
        or parts.username is not None or parts.password is not None or parts.fragment or parts.query
        or any(character.isspace() or ord(character) < 32 for character in value)
    ):
        raise ValueError("Nhập URL gốc của dịch vụ CapCut TTS, ví dụ http://127.0.0.1:8080.")
    return value


def tag_capcut_voice(item):
    if item["language"] == "vi-VN":
        for role, (identifier, title) in CAPCUT_CAST.items():
            if item["id"].casefold() == identifier.casefold() or item["name"].casefold() == title.casefold():
                item.update(gender=role, cast_reference=identifier)
                break
    return item


def capcut_voices(service, include_english=False):
    url = capcut_service_url(service)
    catalog = response_json(request_data(f"{url}/v2/speakers", "CapCut TTS"), "CapCut TTS")
    if not isinstance(catalog, list):
        raise RuntimeError("URL này không trả về danh sách giọng theo API CapCut TTS /v2/speakers.")
    voices = []
    for entry in catalog:
        if not isinstance(entry, dict):
            continue
        locale = str(entry.get("language") or entry.get("locale") or "").replace("_", "-").lower()
        if locale in ("vi", "vi-vn", "vietnamese", "tiếng việt"):
            language = "vi-VN"
        elif include_english and locale in ("en", "en-us", "english", "tiếng anh"):
            language = "en-US"
        else:
            continue
        voice = entry.get("speaker") or entry.get("id")
        name = entry.get("name")
        if voice and isinstance(name, str) and name.strip():
            item = {"name": name.strip(), "id": str(voice), "language": language}
            item["gender"] = str(entry.get("gender") or "").strip()
            item["description"] = str(entry.get("description") or "").strip()
            voices.append(tag_capcut_voice(item))
    if not voices:
        if include_english:
            raise RuntimeError("Dịch vụ CapCut TTS này không trả về giọng tiếng Việt hoặc tiếng Anh Mỹ.")
        raise RuntimeError("Dịch vụ CapCut TTS này không trả về giọng tiếng Việt.")
    return sorted(voices, key=lambda item: ("hoạt ngôn" not in item["name"].casefold(), item["name"].casefold()))


def capcut_audio(service, speaker, words):
    url = capcut_service_url(service)
    audio = request_data(f"{url}/v2/synthesize", "CapCut TTS", limit=MAX_AUDIO_BYTES, timeout=180,
                         payload={"text": words, "speaker": speaker, "method": "buffer"})
    if len(audio) <= 44:
        raise RuntimeError("CapCut TTS trả về tệp âm thanh rỗng.")
    return audio


def google_audio(speaker, words):
    token = os.environ.get("GOOGLE_TTS_ACCESS_TOKEN", "").strip()
    project = os.environ.get("GOOGLE_TTS_PROJECT", "").strip()
    if not token or not project:
        raise ValueError("Google TTS cần GOOGLE_TTS_ACCESS_TOKEN và GOOGLE_TTS_PROJECT.")
    settings = {"input": {"text": words}, "voice": {"name": speaker, "languageCode": "vi-VN"},
                "audioConfig": {"audioEncoding": "LINEAR16", "sampleRateHertz": 24000}}
    audio = response_json(request_data("https://texttospeech.googleapis.com/v1/text:synthesize", "Google TTS",
                                       headers={"Authorization": "Bearer " + token, "x-goog-user-project": project},
                                       payload=settings, limit=MAX_AUDIO_BYTES, timeout=90), "Google TTS")
    try:
        return b64decode(audio.get("audioContent", ""), validate=True)
    except (ValueError, TypeError):
        raise RuntimeError("Google TTS trả về audio không hợp lệ.") from None


if __name__ == "__main__":
    try:
        print(json.dumps(capcut_voices(sys.argv[1], "--tts-catalog" in sys.argv[2:]), ensure_ascii=False))
    except (OSError, ValueError, RuntimeError) as error:
        print(str(error), file=sys.stderr)
        raise SystemExit(1)
