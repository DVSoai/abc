# Thiết lập chung · Giọng đọc

Tham chiếu `r.exe` v1.0.0.190, SHA-256 `E91E76D664302BF7AA2E472B4714FC145A74F1D9F7847BB509DC352D8822D957`. Đã trích bytecode `preferences_dialog`, `preferences`, `features.tts.page`, `features.tts.offline_models`, `features.tts.jobs` và `features.voice_clone.profiles`.

Bản gốc đang cài yêu cầu cập nhật v1.0.0.191 trước khi mở. Đã dừng trình cập nhật khi thấy gói 1,57 GB. Chạy `r.exe` tham chiếu cũng không có cửa sổ để thao tác. Bố cục bản gốc trong bảng dưới được xác minh từ bytecode. Bố cục clone được kiểm tra trong cửa sổ Windows và có ảnh.

| Tab | Bằng chứng từ bytecode | Thay đổi và kết quả trên clone |
|---|---|---|
| Cục bộ | `PreferencesDialog._add_tts`, `_voice_provider_cards`, `_fill_tts_voices` và `offline_models.LOCAL_CHOICES` tạo bốn thẻ VieNeu, Chatterbox, Piper, Kokoro. Ngôn ngữ Chatterbox chỉ bật khi chọn model tương ứng. VieNeu và Chatterbox có mục ngẫu nhiên. | Bốn thẻ theo thứ tự, ô tối bo góc và trạng thái nguồn. Danh mục VieNeu gồm preset và phong cách của clone. Đã thử bật/tắt điều khiển phụ thuộc, xác nhận mã preset ngẫu nhiên tới bộ tổng hợp giả lập. Giữ lựa chọn Windows cho cấu hình cũ. |
| Cục bộ → Hồ sơ giọng clone | `_add_clone_option`, `_sync_clone_parameters` và `_fill_tts_voices` cho chọn model clone, ngôn ngữ và hồ sơ. | Đã tạo hồ sơ bằng WAV mẫu, lưu và mở lại. Màn TTS chính hiển thị đúng hồ sơ vừa lưu. Hồ sơ lưu trong cấu hình riêng của clone và dùng tệp mẫu người dùng chọn. Chưa tổng hợp giọng clone qua model thật. |
| Trực tuyến | `_add_tts`, `_online_voices`, `_add_capcut_connection` và `_connect_shared_fields` tạo các thẻ CapCut, Edge và Google, tải giọng và đồng bộ tùy chọn dịch vụ CapCut giữa Giọng đọc, Lồng tiếng và Review phim. `_load_edge_voices` gọi bước đồng ý trước khi tải. | Đã kiểm tra 21 giọng CapCut mặc định đúng thứ tự, chọn và lưu hai ID Việt, tải danh mục qua `/v2/speakers` giả lập và dùng lại catalog với URL tương ứng. Đã thử đồng bộ URL và công tắc với Lồng tiếng và Review phim khi lưu. Clone có xác nhận trước khi kết nối Edge TTS lần đầu. Với URL trống, clone dùng danh mục tham chiếu và luồng nhập audio CapCut Web. Chưa xác minh tổng hợp bằng dịch vụ thật hoặc việc chia sẻ bộ nhớ đệm giọng giữa ba mục. |
| Tốc độ đọc | `_add_slider` và `_reset_tts_defaults` đặt khoảng 50–150%, mặc định 100%. `features.tts.page` dùng giá trị khi tạo giọng. | Chỉnh thanh trượt, đưa phần xuất tệp về màn TTS, thử lưu 125% và mở lại. Hai WAV từ cùng câu bằng giọng Windows và FFmpeg cho thấy bản 125% dài khoảng 79,5% bản 100%. |

Bài thử dùng cấu hình tạm, giọng Windows có sẵn, dữ liệu CapCut giả lập và FFmpeg. Không tải model. EXE chỉ dùng mã, danh mục và cấu hình của clone khi chạy.
