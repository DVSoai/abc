# Các hàm dựng lại từ hai mô-đun CapCut trong r.exe của Rinachi Studio.
# Các tên ngoài hàm do mô-đun gốc cung cấp.

def _configured_url(value):
    return endpoint_url(load_preferences()["capcut_url"] if value is None else value)


def direct_voices():
    return [
        {"id": voice, "name": name, "locale": locale, "gender": gender,
         "label": f"{name} · {locale}"}
        for voice, name, locale, gender in _VOICES
    ]


def download_direct_speech(worker, text_parts, voice_id, output):
    if voice_id not in {voice[0] for voice in _VOICES}:
        raise ValueError("Chọn giọng trong danh sách CapCut TTS trực tiếp.")
    with output.open("wb") as audio:
        for text in text_parts:
            _write_chunk(worker, text, voice_id, audio)
