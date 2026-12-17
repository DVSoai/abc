# Rinachi Studio 1.0.0.197 · CapCut TTS

Đã so SHA-256 của tệp đang cài và bản lưu trong Desktop/vi. Cả hai có mã `e91e76d664302bf7aa2e472b4714fc145a74f1d9f7847bb509dc352d8822d957`.

## Phạm vi

Đọc tĩnh 2.386 mục Python trong PYZ và 12 mục mã ở lớp ngoài, tổng cộng 44.657 đối tượng mã gồm hàm, lớp và mô-đun. Sáu mục namespace/dữ liệu và một mục dữ liệu ngoài được ghi riêng. 24 mô-đun có chuỗi CapCut. Các điểm gọi gián tiếp còn xuất hiện trong mô-đun khác. Tệp nhị phân ngoài EXE, mã phía dịch vụ và phiên tài khoản đang chạy nằm ngoài phạm vi lần đọc này.

- [modules.csv](modules.csv) liệt kê từng mục đã duyệt. Cột topics ghi chuỗi tìm thấy, kể cả tên hàm và hằng chuỗi.
- [references.csv](references.csv) có 996 dòng tham chiếu được lọc theo chủ đề. definition là khai báo. IMPORT là nhập tên. LOAD là vị trí nạp tên hoặc giá trị, cần xem hàm bao quanh để hiểu nhánh chạy. Các dòng đánh dấu lựa chọn CapCut đã lược giá trị. Mô-đun kết nối trực tiếp chỉ liệt kê hai hàm danh mục và tổng hợp ở bảng CSV. Các bước xử lý phiên được tóm tắt bên dưới.

## Đường đi của dữ liệu

Các số dòng dưới đây lấy từ bảng dòng của mã Python. Tên mô-đun bắt đầu bằng features trừ preferences và preferences_dialog.

| Chức năng | Hàm và dòng | Hành vi đọc được |
|---|---|---|
| Thiết lập chung | preferences_dialog._add_tts 1464, _add_narration_voice 2791, _connect_shared_fields 2931–2955 | Các nhóm dùng chung phần kết nối. _form_values đọc địa chỉ ở 3275. |
| Giọng nam nữ | preferences_dialog._active_cast_presets 1796, _refresh_cast_presets 1805, _save_gender_pair 1829 | Phạm vi lựa chọn giọng có xét địa chỉ dịch vụ. |
| Tải danh mục | preferences_dialog 3027, tts.page 648, subtitle_editor.voice_dialog 97 | Cùng dẫn đến tts.capcut.list_capcut_voices. |
| Chọn dịch vụ | tts.capcut._configured_url 36–37, cached_voices 40–42, list_capcut_voices 59–62 | Đọc capcut_url. Khi để trống có thể nạp direct_voices ngay trên máy. Thấy 21 giọng chỉ xác nhận danh mục. |
| Nghe thử | tts.page._preview_tts_sample 904, 958, 960 | Dùng câu mẫu cố định, chạy tác vụ tạo WAV tạm qua synthesize_speech. Không thấy kiểm tra Credit trực tiếp trong handler này. |
| Tạo tệp | tts.page._submit_export.operation 1195, 1199, 1203, 1208 | Kiểm tra tác vụ, tổng hợp SRT hoặc văn bản, rồi có bước tính Credit. Nhánh run.operation có các điểm tương ứng ở 865, 869, 875, 879. |
| SRT | tts.srt_speech.synthesize_input 45–49 | Gọi synthesize_speech cho nội dung phụ đề. |
| Tổng hợp | tts.jobs.synthesize_speech 990, 1053–1066, tts.capcut.download_capcut_speech 100–105 | Đọc cấu hình nguồn, phân nhánh trực tiếp hoặc dịch vụ riêng. Nhánh trực tiếp tới download_direct_speech. |
| Xử lý âm thanh | tts.jobs._text_chunks 740, tts.audio_validation.pcm_info 8, decode_take 22, download_and_decode 40 | Chia đoạn, kiểm tra và giải mã âm thanh, ghép WAV. |
| Auto | automation.app_nodes.execute_app_node 195, automation.v2.operations._speech 167 | Một nhánh gọi tổng hợp trực tiếp, một nhánh đi qua render_text_voiceover. |
| Edit Video | video_editor.voiceover.dialog._generate_audio 528, video_editor.voiceover.renderer.render_one 263 | Tạo lồng tiếng rồi gọi synthesize_speech. |
| Review phim | video_editor.film_review.pacing 76, film_review.renderer.render_film_review 430 | Đo nhịp có điểm gọi tổng hợp. Dựng lời dẫn có điểm gọi render_text_voiceover. |
| Các nơi dùng chung | fast_edit.pipeline.generate 131, subtitle_editor.document._render_audio 173, story_translation.production_speech.render_speech 61 | Fast Edit và Phụ đề gọi render_text_voiceover. Dịch truyện gọi synthesize_speech. Nguồn thực tế tùy lựa chọn. |

## Phiên dịch vụ và tài khoản

Trong tts.capcut_direct, _get_token đọc phiên tạm hoặc yêu cầu phiên qua HTTPS thuộc miền CapCut. _write_stream nhận phiên để tổng hợp. Không thấy tham số tài khoản Rinachi hoặc lệnh đọc phiên đăng nhập Rinachi trong _get_token và hàm vận chuyển open_response. Trong system_tools.credit_usage, check_task và charge_task dùng xác thực tài khoản Rinachi. Đây là hai chức năng riêng trong mã ứng dụng.

Kết quả tĩnh chưa xác nhận quyền dùng máy chủ cho một ứng dụng mới, chính sách phía dịch vụ, yêu cầu đăng nhập khi khởi động ứng dụng hay giao dịch thực của một lần xuất. Các lời gọi động và mô-đun nạp thêm có thể nằm ngoài kết quả tìm theo tên. Chưa có WAV thật do clone tổng hợp trong lần rà soát này.
