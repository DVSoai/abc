import json
import re

from studio_preferences import preference


DEFAULTS = {
    ("capcut", "vi"): ("BV075_streaming", "BV074_streaming"),
    ("edge", "vi"): ("vi-VN-NamMinhNeural", "vi-VN-HoaiMyNeural"),
}


def scope(engine, language, address=""):
    result = f"{engine}/{language.split('-', 1)[0].casefold()}"
    address = address.strip().rstrip("/")
    return f"{result}/{address}" if engine == "capcut" and address else result


def gender_of(record):
    gender = str(record.get("gender") or "").strip().casefold()
    if gender in ("male", "nam", "m"):
        return "male"
    if gender in ("female", "nữ", "f"):
        return "female"
    description = str(record.get("description") or "").strip().casefold()
    if re.match(r"^(male|nam)\b", description):
        return "male"
    if re.match(r"^(female|nữ)\b", description):
        return "female"
    return ""


def role_voices(records, engine, language, role):
    if engine == "chatterbox":
        return []
    language = language.split("-", 1)[0].casefold()
    unique = {}
    for item in records:
        identifier = item.get("id")
        locale = (item.get("language") or "").split("-", 1)[0].casefold()
        if identifier and not identifier.startswith("__vieneu_style__:") and (not locale or locale == language):
            unique.setdefault(identifier, item)
    return [item for item in unique.values() if gender_of(item) == role]


def preferred_voice(records, engine, language, address, role, draft):
    locale = language.split("-", 1)[0].casefold()
    index = 0 if role == "male" else 1
    location = scope(engine, language, address)
    pair = None
    try:
        pairs = json.loads(preference("voiceover-cast-presets") or "{}")
        if isinstance(pairs, dict):
            pair = pairs.get(location)
    except (ValueError, TypeError):
        pass
    saved = pair[index] if isinstance(pair, list) and len(pair) == 2 else ""
    if not saved and preference("voiceover-cast-engine") == engine and (
        location == "edge/vi" or engine == "windows"
    ):
        saved = preference("voiceover-" + role)
    default = DEFAULTS.get((engine, locale), ("", ""))[index]
    for candidate in (draft, saved, default):
        if candidate:
            for row in records:
                if candidate in (row["id"], row.get("cast_reference")):
                    return row["id"]
    return records[0]["id"] if records else ""
