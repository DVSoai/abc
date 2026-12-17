# Đối chiếu 85 mô-đun Edit Video

Phạm vi lấy từ kho bytecode của Rinachi Studio v1.0.0.188. Chỉ mục có **85 mô-đun** và **2,141 đối tượng mã**.
Mỗi dòng bên dưới là một mô-đun trong kho. Một tính năng trên màn hình có thể đi qua nhiều mô-đun.
Đường dẫn clone ghi ở đầu nhóm là điểm bắt đầu kiểm tra. Chỉ các dòng ghi kết quả thử mới có bằng chứng cho thao tác được nêu.

Đã đi qua Văn bản, Phụ đề, Cắt khung và Sóng nhạc. Đã bổ sung 40 mẫu chuyển cảnh và 17 mẫu vào/ra. Đã thêm 18 thẻ Hiệu ứng và Bộ lọc, thêm 5 mẫu phối màu toàn dự án. Còn đối chiếu thiết kế logo và các nhánh khác. Dữ liệu dự án, preview và MP4 là ba điểm cần kiểm tra khi sửa tính năng.

## Văn bản

Điểm vào của clone: `editor/studio_editor.py`, `editor/timeline_render.py`, `editor/title_presets.json`.

| Mô-đun | Đối tượng mã | Đối chiếu chức năng |
| --- | ---: | --- |
| `text_styles` | 8 | Đã thử bảng Văn bản, điều khiển Nâng cao và kết xuất chữ trong clone. |
| `title_templates` | 3 | Đã thử 10 mẫu, click, kéo thả, lưu và xuất. |

## Trình chỉnh sửa và dự án

Điểm vào của clone: `editor/studio_editor.py`, `editor/timeline_project.py`, `src/UI/VideoProjects.cs`.

| Mô-đun | Đối tượng mã | Đối chiếu chức năng |
| --- | ---: | --- |
| `editor_v2` | 590 | Đã thử Văn bản, Cắt khung kéo góc, cắt đều bằng Ctrl, Vừa khung và nút Phụ đề tự động. Còn các tab và nhánh khác. |
| `project_workspace` | 88 | Đã thử lưu/mở, danh sách và lưới. Còn đối chiếu mọi thao tác với bản gốc. |
| `compact_workspace` | 24 | Cần đối chiếu mã và đường chạy. |
| `editor_shell` | 104 | Cần đối chiếu mã và đường chạy. |
| `editor_resolutions` | 2 | Cần đối chiếu mã và đường chạy. |
| `layer_model` | 45 | Cần đối chiếu mã và đường chạy. |
| `page` | 2 | Cần đối chiếu mã và đường chạy. |
| `project_help` | 4 | Cần đối chiếu mã và đường chạy. |
| `parameter_control` | 18 | Cần đối chiếu mã và đường chạy. |

## Timeline, preview và media

Điểm vào của clone: `editor/animation_curves.py`, `editor/timeline_widget.py`, `editor/timeline_preview.py`.

| Mô-đun | Đối tượng mã | Đối chiếu chức năng |
| --- | ---: | --- |
| `animation_curves` | 20 | Đã thử Bézier ở các lượt trước và keyframe phát sáng lượt này. Cần xác minh toàn bộ thuộc tính. |
| `audio_visualizer` | 15 | Đã thử thẻ chọn nguồn, kéo mẫu, tắt tiếng, đổi nguồn, preview và MP4. |
| `waveform_presets` | 13 | Đã đối chiếu danh mục đủ 13 mẫu và vẽ 13 ảnh thẻ. Đã kiểm thử phổ thay đổi theo audio trong preview và MP4. |
| `keyframe_panel` | 90 | Cần đối chiếu mã và đường chạy. |
| `keyframe_workspace` | 2 | Cần đối chiếu mã và đường chạy. |
| `layer_timeline` | 83 | Đã thử kéo thả, mép clip, timeline nhiều lớp. Cần kiểm tra từng công cụ và phím tắt. |
| `media_cache` | 14 | Cần đối chiếu mã và đường chạy. |
| `media_to_layer` | 22 | Cần đối chiếu mã và đường chạy. |
| `memory_cache` | 10 | Cần đối chiếu mã và đường chạy. |
| `native_media` | 20 | Cần đối chiếu mã và đường chạy. |
| `preview_proxy` | 18 | Cần đối chiếu mã và đường chạy. |
| `seek_requests` | 8 | Cần đối chiếu mã và đường chạy. |

## Hiệu ứng và lớp phủ

Điểm vào của clone: `editor/effects_engine.py`, `editor/video_overlays.py`, `editor/overlay_dialogs.py`.

| Mô-đun | Đối tượng mã | Đối chiếu chức năng |
| --- | ---: | --- |
| `auto_subtitle_cover` | 13 | Cần đối chiếu mã và đường chạy. |
| `effect_artwork` | 3 | Đã dùng atlas gốc, cắt và kiểm tra đủ 18 ảnh thẻ. |
| `effects_engine` | 46 | Cần đối chiếu mã và đường chạy. |
| `logo_art` | 4 | Cần đối chiếu mã và đường chạy. |
| `logo_dialog` | 15 | Cần đối chiếu mã và đường chạy. |
| `overlay_dialog_ui` | 6 | Cần đối chiếu mã và đường chạy. |
| `overlay_frames` | 14 | Cần đối chiếu mã và đường chạy. |
| `overlay_tools` | 51 | Cần đối chiếu mã và đường chạy. |
| `project_logo` | 7 | Cần đối chiếu mã và đường chạy. |
| `subtitle_cover` | 18 | Cần đối chiếu mã và đường chạy. |
| `watermark` | 7 | Cần đối chiếu mã và đường chạy. |
| `watermark_workspace` | 15 | Cần đối chiếu mã và đường chạy. |

## Phụ đề và hội thoại

Điểm vào của clone: `editor/subtitle_tracks.py`, `src/UI/SubtitleStudio.cs`.

| Mô-đun | Đối tượng mã | Đối chiếu chức năng |
| --- | ---: | --- |
| `auto_subtitles` | 1 | Mô-đun khởi tạo gói. Kiểm tra đường nạp cùng nhóm tương ứng. |
| `auto_subtitles.dialog` | 29 | Đã mở bản gốc. Clone có nguồn âm thanh hoặc layer và tùy chọn timeline/SRT. Còn thiếu chọn từng clip. |
| `auto_subtitles.pipeline` | 6 | Đã chạy Whisper có sẵn và xuất SRT, thử Gemini bằng phản hồi mô phỏng. |
| `auto_subtitles.settings_ui` | 11 | Cần đối chiếu mã và đường chạy. |
| `caption_sequences` | 9 | Cần đối chiếu mã và đường chạy. |
| `dialogue_progress` | 6 | Cần đối chiếu mã và đường chạy. |
| `dialogue_translation` | 29 | Cần đối chiếu mã và đường chạy. |
| `language_detection` | 10 | Cần đối chiếu mã và đường chạy. |
| `subtitle_cues` | 7 | Đã thử nhập/xuất SRT. Còn đối chiếu timing, ngắt dòng và định dạng. |

## Review phim, lồng tiếng và thu âm

Điểm vào của clone: `editor/timeline_review.py`, `editor/review_dialog.py`, `editor/timeline_voice.py`, `editor/timeline_recording.py`.

| Mô-đun | Đối tượng mã | Đối chiếu chức năng |
| --- | ---: | --- |
| `film_review` | 1 | Mô-đun khởi tạo gói. Kiểm tra đường nạp cùng nhóm tương ứng. |
| `film_review.context_dialog` | 7 | Cần đối chiếu mã và đường chạy. |
| `film_review.context_documents` | 5 | Cần đối chiếu mã và đường chạy. |
| `film_review.dialog` | 10 | Có thử luồng Review/Gemini trước đây. Còn đối chiếu mọi hộp thoại và xuất dịch vụ thật. |
| `film_review.renderer` | 26 | Cần đối chiếu mã và đường chạy. |
| `film_review.settings` | 3 | Cần đối chiếu mã và đường chạy. |
| `generated_speech` | 10 | Cần đối chiếu mã và đường chạy. |
| `speech_dialog_layout` | 17 | Cần đối chiếu mã và đường chạy. |
| `speech_phrasing` | 6 | Cần đối chiếu mã và đường chạy. |
| `timeline_recorder` | 18 | Cần đối chiếu mã và đường chạy. |
| `voiceover` | 1 | Mô-đun khởi tạo gói. Kiểm tra đường nạp cùng nhóm tương ứng. |
| `voiceover.acoustics` | 12 | Cần đối chiếu mã và đường chạy. |
| `voiceover.dialog` | 53 | Có luồng lồng tiếng. Chưa xác minh CapCut tạo giọng trực tiếp. |
| `voiceover.presets` | 8 | Cần đối chiếu mã và đường chạy. |
| `voiceover.reconnect` | 10 | Cần đối chiếu mã và đường chạy. |
| `voiceover.renderer` | 23 | Cần đối chiếu mã và đường chạy. |
| `voiceover.settings_ui` | 10 | Cần đối chiếu mã và đường chạy. |
| `voiceover.source_selection` | 18 | Cần đối chiếu mã và đường chạy. |
| `voiceover.voice_cast` | 21 | Cần đối chiếu mã và đường chạy. |

## Xuất và biến đổi

Điểm vào của clone: `editor/export_dialog.py`, `editor/export_options.py`, `editor/export_presets.py`, `editor/timeline_render.py`.

| Mô-đun | Đối tượng mã | Đối chiếu chức năng |
| --- | ---: | --- |
| `audio_export` | 14 | Đã đối chiếu MP3 của lớp Lồng tiếng trên dự án mẫu. Còn các trường hợp khác. |
| `export_audio_disk` | 6 | Cần đối chiếu mã và đường chạy. |
| `export_inputs` | 11 | Cần đối chiếu mã và đường chạy. |
| `export_memory` | 6 | Cần đối chiếu mã và đường chạy. |
| `export_preferences` | 3 | Cần đối chiếu mã và đường chạy. |
| `export_visual_disk` | 2 | Cần đối chiếu mã và đường chạy. |
| `file_identity` | 14 | Cần đối chiếu mã và đường chạy. |
| `layer_exporter` | 45 | Đã thử nhiều đường xuất, gồm MP4 chữ. Còn kiểm tra các tổ hợp lớp và hiệu ứng. |
| `transform_advanced` | 7 | Cần đối chiếu mã và đường chạy. |
| `transform_dialog` | 20 | Cần đối chiếu mã và đường chạy. |
| `transform_loudness` | 5 | Cần đối chiếu mã và đường chạy. |
| `transform_number` | 10 | Cần đối chiếu mã và đường chạy. |
| `transform_presets` | 6 | Đã xuất 12 tổ hợp màu và tiếng ở lượt trước. Còn đánh giá theo từng nguồn và codec. |
| `transform_profile` | 12 | Cần đối chiếu mã và đường chạy. |
| `transform_settings` | 5 | Cần đối chiếu mã và đường chạy. |
| `window_export` | 32 | Cần đối chiếu mã và đường chạy. |
| `workflow_bubble` | 6 | Cần đối chiếu mã và đường chạy. |
| `workflow_progress` | 47 | Cần đối chiếu mã và đường chạy. |

## Tải gói và trình sửa cũ

Điểm vào của clone: `editor/editor_host.py`, `editor/project.py`.

| Mô-đun | Đối tượng mã | Đối chiếu chức năng |
| --- | ---: | --- |
| `legacy_editor` | 96 | Cần xác định bản v188 còn gọi luồng cũ ở đâu để xác minh dữ liệu dự án cũ. |
| `legacy_exporter` | 9 | Cần xác định luồng xuất cho dự án cũ. |
| `legacy_timeline` | 15 | Cần xác định cách đọc và thao tác trên timeline đời cũ. |
| `features.video_editor` | 1 | Mô-đun khởi tạo gói. Kiểm tra đường nạp cùng nhóm tương ứng. |




