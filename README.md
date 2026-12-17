# Rinachi Studio-clone

Project C# WinForms cho Windows. Mở Rinachi Studio-clone.sln trong Visual Studio có .NET Framework 4.8 Developer Pack, hoặc chạy build.ps1 bằng PowerShell trên máy này. Tệp chạy nằm trong bin/Release. Bản build bằng build.ps1 đã được chạy thử. Chuyển mã video cần ffmpeg.exe trên PATH, TTS cần ít nhất một giọng đọc Windows.

Rinachi Studio-clone chạy từ thư mục riêng trên Windows. Giữ bố cục thư mục khi giải nén, gồm `bin`, `editor` và `assets`. Edit Video dùng Python với các gói trong `editor/requirements.txt` cùng FFmpeg và FFprobe. Clip, cấu hình dự án và icon được đọc từ gói clone hoặc từ tệp người dùng chọn. Model Whisper được đọc từ `AI/models` hoặc thư mục tài nguyên đã cấu hình trong clone.

## Mã nguồn
- src/UI: khung cửa sổ, giao diện tối, thanh điều hướng và trang giọng đọc.
- src/Features/Voice: tác vụ, quy tắc chọn tên đầu ra và tổng hợp giọng Windows.
- src/Features/Subtitles: mở, sửa, kiểm tra mốc thời gian và lưu SRT.
- src/Features/Media: chuyển mã video H.264 và âm thanh AAC sang MP4.
- src/Tests: kiểm thử tích hợp; chuẩn bị thư mục trống có video input.mp4 và chạy EXE với hai đối số --test và đường dẫn thư mục.
- So-sanh: ảnh bản gốc và bản clone; ảnh 00 là ảnh TTS gốc người dùng đã gửi.

## Đối chiếu
Edit Video mở trình biên tập Qt trong cửa sổ chính. Thiết lập chung lưu cấu hình Review phim, giọng đọc, STT, tài nguyên và máy chủ MCP. Trung tâm tài nguyên hiển thị các model đang dùng và kiểm tra các tệp cần thiết. Xem `HUONG-DAN-BAN-DUNG-LAI.md` để biết các luồng đã triển khai.

## Mô hình AI đang chạy
STT đọc tệp audio hoặc video. Whisper Base chạy trên CPU để tạo SRT có mốc thời gian hoặc chép lời tiếng Việt dạng TXT. Silero VAD xuất các khoảng có giọng nói dạng TSV. Runtime đi kèm nằm trong `AI`, dữ liệu thử trong `AI/examples`. FFmpeg và FFprobe cần có trên PATH.

## So sánh Whisper Base
Hai ứng dụng được chạy từ giao diện với cùng tệp voice.wav. Ứng dụng gốc lưu mốc thời gian trong original-whisper.txt. Bản clone lưu văn bản thuần trong clone-whisper-ui.txt. Nội dung lời khớp hoàn toàn. Bản clone dùng CPU, cố định tiếng Việt và dùng model sẵn có trong bộ nhớ đệm của Rinachi khi thư mục AI/models/whisper-base chưa có trọng số. Project không tải model khi chạy. Phép thử chỉ dùng một câu ngắn.

TTS có nguồn Windows và giọng Việt Microsoft Edge. CapCut Web hoặc URL dịch vụ riêng là lựa chọn giọng trong Review phim. Giọng Edge dùng gói `edge-tts` trong Python chạy trình biên tập.

## Tải video
Tải tệp trực tiếp từ URL HTTP/HTTPS. Các trang video cần tích hợp nguồn riêng. Kiểm thử với máy chủ cục bộ đã đối chiếu SHA-256 và xác nhận trang HTML bị từ chối.
"# abc" 
