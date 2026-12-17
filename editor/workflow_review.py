"""Build a narrated Edit Video project for the Review phim AI workflow node."""
from dataclasses import asdict
import json
import os
from pathlib import Path
import sys
from types import SimpleNamespace

from studio_preferences import preference
from subtitle_tracks import parse_srt, timestamp
from timeline_project import TimelineProject
from timeline_review import ReviewOptions, ReviewScript, finish_review, prepare_review, review_defaults, review_profile_notes, review_timing
from dubbing_local_voice import ENGINES


def create(request):
    stage = Path(request["stage"])
    destination = Path(request["destination"])
    video = Path(request["video"])
    run = request["options"]
    online = run["Writer"] == "gemini"
    key = os.environ.get("GEMINI_API_KEY", "").strip() if online else ""
    model = os.environ.get("RINACHI_REVIEW_GEMINI_MODEL") or preference("review-model")
    if online and (not key or not model):
        raise ValueError("Review phim AI cần khóa GEMINI_API_KEY và tên model Gemini trong Thiết lập chung.")
    engine = run["Engine"]
    direct = engine == "capcut-direct"
    if direct:
        engine = "capcut"
    if engine not in ("windows", "edge", "google", "capcut", "capcut-web", *ENGINES):
        raise ValueError("Để chạy Auto hãy chọn giọng Windows, Edge, Google hoặc CapCut TTS.")
    voice = run["Voice"].split("\t", 1)[0].strip()
    capcut_url = preference("review-capcut-url") if engine == "capcut" and not direct else ""
    if engine == "capcut" and (not voice or (not direct and not capcut_url)):
        raise ValueError("Hãy lưu URL dịch vụ và chọn mã giọng CapCut TTS trước khi chạy Auto.")
    if engine in ("google", "edge") and not voice:
        raise ValueError("Hãy chọn mã giọng của nguồn TTS đã chọn.")
    mode, provider = review_defaults() if run["Writer"] == "shared-review" else ("", "")
    context = run["Context"] or (review_profile_notes(run["Style"]) if mode else "")
    timing = review_timing()
    timing["voice_speed"] = run["Speed"]
    options = ReviewOptions("subtitle", "", run["Character"],
                            "\n".join(filter(None, (context, run["Plot"]))), voice, run["Language"],
                            engine, False, stage, model=model, api_key=key, capcut_url=capcut_url,
                            pace=run["Pace"], style=run["Style"], genre=run["Genre"],
                            tone=run["Tone"], writer_mode=mode, writer_provider=provider, configured_pacing=bool(mode),
                            reference_audio=preference("review-reference") if preference("review-reference-enabled")=="1" else "",
                            **timing)
    project = TimelineProject("Review phim AI · " + video.stem)
    video_track = project.add_track()
    video_track.name = "Video nguồn"
    clip = project.import_clip(video, video_track, 0)
    checkpoint = stage / ".review-script.json"
    imported = request.get("imported")
    if imported:
        if engine != "capcut-web":
            raise ValueError("Chỉ nhập tệp audio ở chế độ CapCut Web.")
        script = ReviewScript(**json.loads(checkpoint.read_text(encoding="utf-8")))
    else:
        captions = [SimpleNamespace(start=start, text=words)
                    for start, _, words in parse_srt(Path(request["captions"])) if start < clip.duration]
        if not captions:
            raise ValueError("Không có lời thoại SRT trong thời lượng video.")
        script = prepare_review(captions, options, clip.duration, lambda _: None)
        if engine == "capcut-web":
            checkpoint.write_text(json.dumps(asdict(script), ensure_ascii=False), encoding="utf-8")
            return script.words
    start, generated = finish_review(script, options, lambda _: None, Path(imported) if imported else None)[0]
    checkpoint.unlink(missing_ok=True)
    audio = stage / "Review-phim.wav"
    generated.replace(audio)
    generated.parent.rmdir()
    voice_track = project.add_track()
    voice_track.name = "Lời dẫn review"
    narration = project.import_clip(audio, voice_track, start)
    narration.path = str(destination / audio.name)
    if clip.has_audio:
        clip.base["volume"] = 0.2
    (stage / "Loi-dan.txt").write_text(script.words + "\n", encoding="utf-8-sig")
    # The narration is synthesized as a single take. Spread captions over its actual duration.
    words = script.words.split()
    groups = [words[index:index + 10] for index in range(0, len(words), 10)]
    subtitle_track = project.add_track()
    subtitle_track.name = "Phụ đề review"
    cues = []
    position = 0
    for index, group in enumerate(groups, 1):
        first = start + round(position * narration.duration / len(words))
        position += len(group)
        last = start + round(position * narration.duration / len(words))
        text = " ".join(group)
        if last > first:
            cues.append(f"{index}\n{timestamp(first)} --> {timestamp(last)}\n{text}")
            project.add_text(text, "Arial", "#ffffff", last - first, subtitle_track, first)
    (stage / "Review-phim.srt").write_text("\n\n".join(cues) + "\n", encoding="utf-8-sig")
    project.save(stage / "Review-phim.rncclone")


if __name__ == "__main__":
    try:
        words = create(json.loads(sys.stdin.read().lstrip("\ufeff")))
        if words is not None:
            print(words)
    except Exception as error:
        sys.exit(str(error))
