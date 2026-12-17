"""Local CapCut voice catalog reconstructed from r.exe bytecode."""

_VOICES = (
    ('BV074_streaming', 'Cô Gái Hoạt Ngôn', 'vi-VN', 'Female'),
    ('BV075_streaming', 'Thanh Niên Tự Tin', 'vi-VN', 'Male'),
    ('BV562_streaming', 'Mai', 'vi-VN', 'Female'),
    ('BV421_vivn_streaming', 'Nhỏ Ngọt Ngào', 'vi-VN', 'Female'),
    ('BV075_streaming_vibrato_dsp', 'Việt Méo', 'vi-VN', 'Male'),
    ('BV074_streaming_dsp', 'Giọng Bé', 'vi-VN', 'Female'),
    ('BV560_streaming', 'Alex Đại Đế', 'vi-VN', 'Male'),
    ('BV075_streaming_demon_dsp', 'Kenny Đại Đế', 'vi-VN', 'Male'),
    ('BV075_streaming_robot_dsp', 'Robot VN', 'vi-VN', 'Male'),
    ('multi_female_yangguangnv_uranus_bigtts', 'Ban Mai', 'vi-VN', 'Female'),
    ('multi_female_richgirl_uranus_bigtts', 'Review Phim 1', 'vi-VN', 'Female'),
    ('multi_female_xyf04auto_uranus_bigtts', 'Review Phim 2', 'vi-VN', 'Female'),
    ('multi_female_daqi_uranus_bigtts', 'Review Phim 3', 'vi-VN', 'Female'),
    ('multi_female_stokie_uranus_bigtts', 'Review Phim 4', 'vi-VN', 'Female'),
    ('multi_female_quanweinv_uranus_bigtts', 'Bản Tin 1', 'vi-VN', 'Female'),
    ('multi_female_sisi_uranus_bigtts', 'Bản Tin Nữ', 'vi-VN', 'Female'),
    ('multi_female_xinwenjieshuo_uranus_bigtts', 'Bản Tin 2', 'vi-VN', 'Female'),
    ('multi_female_kiwi_uranus_bigtts', 'Sunny Idol', 'vi-VN', 'Female'),
    ('multi_female_peiqi_uranus_bigtts', 'Giọng Gái Mới Lớn', 'vi-VN', 'Female'),
    ('BV510_streaming', 'English', 'en-US', ''),
    ('BV029_streaming', 'American Female', 'en-US', 'Female'),
)


def direct_voices():
    """Return a fresh catalog in the original declaration order."""
    return [
        {"id": voice_id, "name": name, "locale": locale, "gender": gender, "label": f"{name} · {locale}"}
        for voice_id, name, locale, gender in _VOICES
    ]


if __name__ == "__main__":
    import json
    import sys
    from pathlib import Path

    Path(sys.argv[1]).write_text(json.dumps(direct_voices(), ensure_ascii=False), encoding="utf-8")
