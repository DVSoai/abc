# CapCut TTS · CapCutStream191

Luồng nội bộ đã qua kiểm thử với mock, CapCut thật đang bị chặn ở bước xác thực.

Mốc bytecode là r.exe SHA-256 e91e76d664302bf7aa2e472b4714fc145a74f1d9f7847bb509dc352d8822d957, đã đối chiếu với engine kèm 1.0.0.191. Chưa mở lại giao diện gốc 192. Launcher yêu cầu cập nhật, người dùng đang cập nhật riêng. Hai WAV có sẵn do bản gốc 190 tạo. Không dùng thêm Credit Flow, không tải model. Mã clone không gọi app gốc.

| Trạng thái | Module, hàm gốc | Bytecode | Quan sát gốc | File clone và kết quả | Còn thiếu và bằng chứng |
|---|---|---|---|---|---|
| REAL_TESTED | capcut_direct._VOICES, direct_voices 55 | Danh mục tĩnh theo thứ tự khai báo | Dữ liệu từ r.exe | editor/capcut_voice_catalog.py, src/UI/TtsCatalog.cs, so sánh toàn bộ tuple bằng nhau, 19 vi-VN và 2 en-US | Chưa so màn 192. tts191.py, stream_ui.cs |
| IMPLEMENTED | page._apply_preferences 503, _engine_changed 536, refresh_voices 622, loaded, failed, _populate_voices | Nạp lựa chọn, khóa khi tải, hiển thị trạng thái | Chưa mở lại | src/UI/TextToSpeechStudio.cs, thử Tải giọng, hai ID, giữ lựa chọn, phục hồi nhãn cũ trong hồ sơ tách riêng | Cần so trực quan và mở lại EXE với hồ sơ người dùng. stream_ui.cs |
| MOCK_TESTED | capcut._configured_url 36, list_capcut_voices 59, download_capcut_speech 100 | URL trống dùng danh mục trực tiếp, có URL dùng speakers và synthesize | Chưa chạy dịch vụ riêng thật | src/UI/ReviewSettings.cs, editor/review_providers.py, studio_tts.py, giữ ID máy chủ, không chuyển giọng | check_capcut_catalog_service.py kiểm tra GET, 4 POST cho nghe và tạo tệp với hai ID thử |
| BLOCKED | capcut_direct._get_token 60 | Có lưu phiên và xác thực phản hồi gồm data.token và data.app_key | WAV gốc chứng minh từng có đầu ra, không xác minh luồng token hiện tại | editor/capcut_stream.py báo thiếu kết nối nếu chưa được cấp quyền. Không dùng cấu hình app gốc | Chưa có giao thức được nhà cung cấp xác nhận, định danh app mới hay quyền cho BV074_streaming, BV075_streaming. Chưa triển khai tự xin token CapCut. |
| MOCK_TESTED | capcut_direct._write_stream 93, _write_chunk 165, download_direct_speech 179 | Nhận audio WebSocket, giới hạn bộ đệm, ghép PCM | Chưa kiểm tra phiên thật | editor/capcut_stream.py nhận khung nhị phân, kiểm tra kết thúc, số byte và ID, giới hạn 128 MiB, đọc lại phiên khi thử lại | test_cap191.py thử WebSocket loopback hai ID, mất kết nối và hết phiên. Giao thức thử riêng của clone, chưa thử WSS nhà cung cấp |
| REAL_TESTED | jobs._text_chunks 740, capcut.download_capcut_speech 100 | Trực tiếp giữ nguyên tới 240 ký tự, dài hơn tách dấu câu, cắt khoảng trắng hoặc cứng. Dịch vụ riêng nhận nguyên văn | Đã chạy hàm bytecode | editor/capcut_stream.py, 6 trường hợp bằng kết quả bytecode | tts191.py. Chưa thử đoạn dài qua dịch vụ thật |
| MOCK_TESTED | audio_validation.pcm_info 8, decode_take 22, download_and_decode 40 | Kiểm tra toàn bộ, thử lại riêng đoạn lỗi tối đa 3 lần | Đã đo hai WAV tham chiếu | editor/capcut_stream.py, src/Features/Voice/VoiceWorkbench.cs, FFmpeg, ghi PCM16 mono 24000 Hz, tệp tạm rồi thay sau khi thành công | test_cap191.py xác nhận A B B C, WAV thiếu, im lặng, hủy, timeout, giữ tệp cũ, dọn tạm. Chưa thử mạng thật |
| MOCK_TESTED | page._preview_tts_sample 904, _submit_export 1142, _start_tts_job | Lấy lựa chọn, tạo tệp tạm, phát và xử lý lỗi | Chưa đo lại giao diện gốc | src/UI/TextToSpeechStudio.cs, src/Features/Voice/VoiceJob.cs, SpeechFiles.cs. Nghe thử có thể dừng, báo tiến độ, URL trống không tự mở hộp nhập WAV. Giữ nhập tệp thủ công khi chọn rõ | UI test riêng xác nhận không có phiên, mock xác nhận preview và export. Chưa đo dừng loa hoặc thao tác hộp lưu thật |
| REAL_TESTED | WAV gốc | Định dạng PCM16 | Cô Gái Hoạt Ngôn 55872 mẫu 2,328 s. Thanh Niên Tự Tin 56448 mẫu 2,352 s | test_cap191.py kiểm tra toàn bộ hai tệp, mono 24000 Hz | Chưa có WAV mới từ clone để so giọng, thời lượng hoặc chất lượng |

## Giao thức thử và giới hạn

Nhánh URL trống có bộ nhận WebSocket riêng cho dịch vụ được cấp quyền triển khai đúng giao thức clone. Hai biến cấu hình triển khai là RINACHI_TTS_ADAPTER_WSS và RINACHI_TTS_ADAPTER_TOKEN_FILE. Phiên do dịch vụ ngoài cấp và gia hạn. Cần aiohttp khi dùng WebSocket. Gửi JSON speaker, text, format wav, nhận khối nhị phân và thông báo done có speaker và bytes. Đây là hợp đồng thử, chưa có xác nhận máy chủ CapCut hỗ trợ. Không trỏ vào máy chủ nội bộ của ứng dụng khác. Nhánh dịch vụ riêng /v2/speakers và /v2/synthesize hoạt động độc lập. Chưa thay đổi luồng Review phim hay Auto.

## Đối chiếu GitHub

[kuwacom v1](https://github.com/kuwacom/CapCut-TTS/blob/main/src/services/LegacyCapCutService.ts) có fetchToken, refreshPromise, scheduleRefresh và xử lý buffer/stream. Đã đọc README, README.en và src/configs/env.ts. [K07VN](https://github.com/K07VN/capcut-tts-api/blob/main/capcut_tts_api/client.py) sử dụng mô hình tác vụ và tải kết quả. Voice.json có BV074_streaming và các biến thể, chưa xác nhận BV075_streaming nguyên bản trong danh sách đã đọc. Chưa có bằng chứng Rinachi lấy mã nguồn từ hai dự án. [CapCut](https://www.capcut.com/help/text-to-speech-feature) hướng dẫn tạo giọng trong trình biên tập. Chưa xác minh được quy trình đăng ký API cho hai ID.

Trạng thái TODO dành cho việc chưa bắt đầu, ANALYZED cho phân tích, IMPLEMENTED cho mã đã viết, MOCK_TESTED cho mô phỏng, REAL_TESTED cho dữ liệu hoặc hàm thực đã nêu rõ, BLOCKED cho trở ngại và DONE cho mục đã nghiệm thu đầy đủ. 
## 14/12/2026 · TTS CapCut · 1.0.0.192
- Đã mở Rinachi gốc, TTS → CapCut TTS → Kết nối trực tiếp. Tải giọng trả 21 mục. Chọn Thanh Niên Tự Tin rồi tải lại, giao diện trở về Cô Gái Hoạt Ngôn. Không thử lưu khi đóng bản gốc, không phát sinh lượt xuất tính phí.
- Bytecode 192 so với Desktop/vi/r.exe trùng từng byte ở features.tts.page, jobs, capcut, capcut_direct và audio_validation. capcut_direct có direct_voices, _get_token, _write_stream, _write_chunk, _retry_feedback, download_direct_speech. Tuples 21 giọng khớp ID, tên, locale, giới tính và thứ tự. Không thấy tham chiếu kuwacom hoặc /v1/models trong capcut_direct. Không kết luận nguồn gốc mã.
- Build bin/CapCutKuwacomV1/Rinachi Studio-clone.exe dùng thư mục editor của clone, Python, aiohttp, ffmpeg. Giữ cùng cây dự án. cap192.ps1 kiểm thử UI trên bản biên dịch riêng với hồ sơ tách biệt, kiểm tra ID và lưu, tải lại chỉ đặt lại lựa chọn hiện tại, kiểm thử dịch vụ riêng v2 với WAV mô phỏng thành công.
- URL trống giữ nguyên luồng cũ trừ khi đã đặt RINACHI_KUWACOM_V1 cho dịch vụ cục bộ được phép dạng http://127.0.0.1:8080. Không tự khởi động máy chủ. GET /v1/models kiểm ID duy nhất trước khi gọi GET /v1/synthesize bằng type. Lưu ý máy chủ có thể ghi nội dung query vào log. Không đổi dịch vụ v2. Chỉ áp dụng cho TTS, chưa mở rộng Review/Auto.
- CapCutStream191-tests/test_kuv1.py chạy với editor/studio_tts.py. 16 ID từ https://github.com/kuwacom/CapCut-TTS/blob/main/src/models/capcutLegacySpeakers.ts thiếu BV074_streaming và BV075_streaming. Từ chối cả hai trước khi gửi lời. Mock thêm hai mã và đảo thứ tự, PASS hai WAV thử tạm. Không có máy chủ cấp quyền với hai ID trên máy. Không xác minh âm sắc thật.
- BLOCKED · Luồng nội bộ đã qua kiểm thử với mock, CapCut thật đang bị chặn ở bước xác thực. Chưa có phiên cấp riêng cho clone hoặc dịch vụ được phép có đủ hai mã. Các WAV v190 là của app gốc.

## 14/12/2026 · CapCutDirect192 · thay thế hướng kuwacom v1
- EXE bin/CapCutDirect192/Rinachi Studio-clone.exe. Chạy trong cây Desktop/vi cùng editor, Python, aiohttp và FFmpeg. Worker dùng chung của các bản trong cây này đã thay đổi. Không nạp kuwacom_v1, không tra type hay /v1/models. Không đọc r.exe hoặc phiên gốc. 21 ID từ direct_voices, đã kiểm tra 21 mục trong tài nguyên EXE.
- Tham chiếu bản gốc 192: direct_voices 55, _get_token 60, _write_stream 93, _write_chunk 165, download_direct_speech 179. Tham khảo quản lý phiên từ LegacyCapCutService.ts. Không xác minh được tương thích giao thức trực tiếp của CapCut. Chưa có định danh và cấp phép cho 21 ID.
- Clone dùng hợp đồng thử riêng, KHÔNG phải thông số CapCut. RINACHI_TTS_SESSION_HTTPS và RINACHI_TTS_ADAPTER_WSS cùng máy chủ, RINACHI_TTS_APP_ID và RINACHI_TTS_APP_GRANT_FILE dành cho dịch vụ được cấp quyền của clone. Phản hồi thử access_token, expires_in. Phiên dùng trong một tiến trình tạo giọng, làm mới khi cần. Chưa cấu hình ngoài môi trường thử. Không có dịch vụ thật được cài kèm.
- CapCutStream191-tests/test_sessions192.py kiểm thử HTTPS và WSS loopback, 21/21 ID đúng, khung JSON nhị phân và WAV giả lập, 401, hết hạn và 403. test_cap191.py kiểm thử ngắt kết nối, WAV lỗi, hủy, giữ tệp cũ. direct192.ps1 kiểm thử UI với hồ sơ riêng, URL riêng v2 mô phỏng. Chưa chạy tạo WAV thật trên clone.
- Luồng nội bộ đã qua kiểm thử với mock, CapCut thật đang bị chặn ở bước xác thực.

## Đối chiếu cấp phiên CapCut · 16/12/2026

- Rinachi 192, features.tts.capcut_direct, SHA-256 bắt đầu bằng ce55b1b19b05fc24. Đọc tĩnh bằng Python 3.12. _get_token kiểm tra bộ nhớ đệm ở dòng 61–66, tạo yêu cầu ở dòng 71, đọc data.token và data.app_key qua TLS ở dòng 78–81, lưu cặp giá trị với hạn 600 giây ở dòng 88–89. _write_stream lấy phiên ở dòng 96, mở WebSocket ở dòng 100–101, gửi ở dòng 112 và nhận ở dòng 120. Nhánh lỗi ở dòng 148–149 có xóa phiên đang lưu.
- LegacyCapCutService.ts, fetchToken dòng 135–165, cũng gửi yêu cầu có chữ ký và kiểm tra hai trường phản hồi. refreshToken lưu cặp giá trị và hẹn làm mới theo cấu hình. Chưa xác minh được định danh riêng hay quyền dùng hai giọng từ luồng này.
- Đã chạy editor/studio_tts.py với URL trống cho BV074_streaming và BV075_streaming bằng cấu hình thực của máy. Cả hai dừng trước khi gửi văn bản và không tạo WAV. Chưa có địa chỉ cấp phiên HTTPS, WSS, định danh app và thông tin cấp quyền. Không có phản hồi trực tiếp từ máy chủ CapCut.
- SeeMuseVideo công bố cả hai ID cho gói tts trên sv3. API bên thứ ba dùng khóa riêng và tính phí. Chưa xác minh đầu ra hoặc quyền cung cấp giọng. https://seemusevideo.com/api-docs/models/tts

## Đối chiếu bytecode bản 1.0.0.197 · 16/12/2026

- Đã xác nhận tiến trình Rinachi gốc đang chạy bản 1.0.0.197. Năm mô-đun features.tts.page, jobs, capcut, capcut_direct và audio_validation trùng từng byte với r.exe tham chiếu trong Desktop/vi. Mã băm SHA-256 của capcut_direct bắt đầu bằng ce55b1b19b05fc24. Danh mục 21 giọng khớp toàn bộ.
- Ảnh xác nhận giao diện đang ở CapCut TTS trực tiếp với 21 giọng. Chưa tìm thấy WAV mới tại các thư mục đã kiểm tra. Hai WAV v190 vẫn là mẫu đối chứng.
- Không có thay đổi giao thức TTS trong năm mô-đun đã so sánh. Luồng tạo WAV thật của clone vẫn cần dịch vụ cấp quyền hỗ trợ BV074_streaming và BV075_streaming. Chưa có bản build mới từ lượt đối chiếu này.
### Cập nhật 197 · Nghe thử và ghi WAV
- features.tts.page._preview_tts_sample dòng 904 dùng câu cố định và WAV tạm. Đã sửa câu mẫu CapCut trong TextToSpeechStudio.cs. _submit_export dòng 1142 dùng nội dung người dùng nhập.
- WAV đã đúng PCM mono 24 kHz 16-bit được kiểm tra rồi đọc trực tiếp. Đối chứng hai WAV v190 trước khi triển khai, 55.872 và 56.448 mẫu khớp từng byte. Hai tệp thử cắt ngắn đều bị từ chối.
- Đây là thử nghiệm xử lý tệp có sẵn. Chưa xác minh cấp phiên trực tiếp cho clone, chưa xuất được giọng mới. Chưa thử phát qua giao diện EXE bản này.

## CapCutRoutes197 · Lồng tiếng, Review phim và Auto
- Đã rà tên tham chiếu CapCut trong 22 mô-đun features của bytecode tham chiếu. Các điểm gọi gồm render_text_voiceover, measure_pace, execute_app_node, render_speech và synthesize_speech. Chưa xác minh toàn bộ chức năng của từng mô-đun.
- Đã nối URL trống của Review phim và Lồng tiếng với capcut_stream.synthesize. Auto có tùy chọn CapCut TTS trực tiếp. Hộp thoại Qt thử với hồ sơ riêng, 19 giọng Việt, 2 giọng Anh, chọn giọng nam BV075 và nữ BV074 đúng. Auto đã đọc clip 2 giây và SRT, tới bộ xử lý TTS.
- Lần thử cấu hình thực dừng trước mạng do thiếu kết nối cấp quyền. Chưa có WAV tổng hợp mới. Chưa thử thao tác trực tiếp trên EXE vừa build.
