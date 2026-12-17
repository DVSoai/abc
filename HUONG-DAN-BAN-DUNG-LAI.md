# Rinachi Studio · Bản dựng lại

Bản kiểm thử nội bộ cho Windows. Bản dựng dùng khung WinForms của clone và bộ biên tập Qt mới cho mục **Edit Video**.

## Mở trên máy hiện tại

Trong thư mục project clone, chạy `bin\Recovered\Rinachi Studio-clone.exe`. Vào **Edit Video** và chọn **Tạo dự án** để nhập clip, hoặc **Mở từ tệp** để mở dự án `.rncclone`.

## Timeline và keyframe

- Chọn **+ Lớp** hoặc chọn một lớp có sẵn rồi bấm **+ Media** để thêm video, ảnh hay âm thanh tại đầu phát. Nếu khoảng đó đã có clip, ứng dụng đặt media vào lớp trên cùng mới. Kéo clip để đổi thời điểm hoặc chuyển sang lớp khác. Dùng **Lớp lên**, **Lớp xuống**, **Ẩn hình** và **Tắt tiếng** để điều khiển từng lớp.
- Chọn clip rồi bấm trên thước thời gian để đặt đầu phát. Dùng **Tách clip**, **Bỏ trước đầu phát** hoặc **Bỏ sau đầu phát** để cắt. Có thể hoàn tác bằng Ctrl+Z.
- Chọn thuộc tính trong bảng bên phải, đặt giá trị và bấm **Đặt keyframe**. Lặp lại ở thời điểm thứ hai để tạo chuyển động. Mục **Nội suy** đặt đường cong từ mốc hiện tại sang mốc kế tiếp. X và Y là vị trí tâm quy đổi theo kích thước khung hình. Giá trị 0,5 nằm giữa khung. Âm lượng 1 là mức gốc. Bấm một mốc trong danh sách để chuyển đầu phát tới mốc đó.
- Chọn **Văn bản → Văn bản tự do** để thêm tiêu đề hoặc chú thích nhiều dòng. Nhấp đúp vào một trong sáu mẫu để đặt mẫu trên timeline. Chọn **Chỉnh nội dung chữ** trong tab **Cấu hình** để sửa chữ, font, màu hoặc đổi giữa 12 kiểu chữ gốc. Cỡ chữ và độ đậm có thể đặt keyframe như vị trí, tỷ lệ, góc xoay và độ mờ.
- Để chuyển cảnh, đặt hai clip video hoặc ảnh liền nhau trong cùng lớp. Chọn clip thứ hai, mở tab **Hiệu ứng**, chọn kiểu và thời lượng rồi bấm **Áp dụng**. Hai clip chồng lên nhau trong khoảng chuyển cảnh. Clip thứ hai và các clip sau nó trong cùng lớp dịch sớm tương ứng. Bấm **Bỏ chuyển cảnh** để khôi phục điểm cắt.
- Để chỉnh Bézier, tạo hai keyframe, chọn mốc đầu và bấm **Đường cong…**. Kéo hai tay nắm hoặc nhập X1, Y1, X2, Y2. Đường cong áp dụng từ mốc đang chọn đến mốc kế tiếp.
- Chọn **Chuyển cảnh → Vào / ra** hoặc **Hiệu ứng** để chọn hiệu ứng chuyển động. Chọn **Bộ lọc màu** hoặc **Âm thanh** để thêm và chỉnh tham số trên clip. Có thể xếp nhiều bộ lọc và hiệu ứng tiếng. Danh sách đã áp dụng nằm trong tab **Hiệu ứng** của bảng bên phải.
- Tab **Phụ đề** nhập tệp SRT vào vị trí đầu phát và xuất các lớp chữ ra SRT. Tab **Cắt khung** cắt giữa clip hình theo tỷ lệ 1:1, 9:16 hoặc 16:9.
- **Watermark** thêm một lớp chữ thương hiệu, có thể chỉnh vị trí, độ mờ, nền và chọn cố định, nhảy vị trí hoặc trôi. Chọn lớp watermark đã có rồi mở lại cùng nút để sửa.
- **Che Sub** áp dụng cho clip video đang chọn. Kéo khung quanh phụ đề dính vào video rồi chọn một trong bảy cách che. Vùng che dùng trong cả preview và bản xuất.
- **Thu âm** cho chọn micro, hiện mức tín hiệu và thêm WAV tại đầu phát sau khi dừng ghi. **Lồng tiếng** tạo WAV từ lớp chữ hiện tại, toàn bộ lớp chữ hoặc lời nhập mới. Cả hai lưu tệp cạnh dự án trong thư mục có đuôi .media. Lồng tiếng dùng giọng Windows cục bộ đang có trên máy.
- **Lưu** ghi timeline, keyframe và hiệu ứng vào tệp .rncclone phiên bản 3. Bản dựng này mở được tệp phiên bản 1 và 2. **Xuất video** có MP4, MOV, MKV và WebM, độ phân giải theo dự án hoặc HD đến UHD, FPS theo dự án hoặc 24, 30, 60 và 120, cùng ba mức chất lượng. MP4, MOV và MKV dùng H.264/AAC. WebM dùng VP9/Opus. Hãy chọn tên tệp mới.

## Build từ mã nguồn

Giải nén toàn bộ gói trước khi chạy. Gói có mã nguồn và tệp thực thi. Các mô hình AI và công cụ tải video được dùng từ project clone trên máy này. Chúng nằm ngoài gói ZIP.

Máy khác cần .NET Framework 4.8, Python Windows, ffmpeg.exe và ffprobe.exe có trong PATH. Cài dependency của trình biên tập vào môi trường riêng khi cần.

```powershell
python -m venv .venv
& .\.venv\Scripts\python.exe -m pip install -r editor\requirements.txt
.\build.ps1 -Configuration Recovered
```

Mở `bin\Recovered\Rinachi Studio-clone.exe` sau khi build. Giữ thư mục `editor` cùng cấu trúc project để ứng dụng tìm thấy trình biên tập.

## Phạm vi kiểm tra

- Khung WinForms đã build và kiểm tra WAV, SRT và chuyển mã MP4.
- Kiểm thử hồi quy dùng hai lớp video, một lớp ảnh và một lớp âm thanh. Các thao tác kiểm tra gồm phát, tạm dừng, tua, kéo và tách clip, hoàn tác, nội suy keyframe, lưu, mở lại và xuất MP4.
- Kiểm thử Windows đối chiếu chữ tiếng Việt và Bézier giữa preview và MP4, đồng thời kiểm tra âm thanh ở đoạn chồng clip. Danh mục được kiểm tra gồm 23 chuyển cảnh giữa hai clip, 17 chuyển động, 18 bộ lọc hình ảnh, 18 hiệu ứng âm thanh và sáu mẫu chữ. Kiểm thử xuất đọc lại MP4, MOV, MKV và WebM để xác nhận codec, khung hình và thời lượng. Điều chỉnh thông số hiệu ứng âm thanh tạo bản xem trước riêng trước khi phát.
- Đối chiếu với bản gốc dựa trên màn hình Edit Video có sẵn và dữ liệu editor_shell, effects_engine, title_templates, text_styles, layer_exporter. Mẫu chữ dùng lại nội dung, màu, font và thông số của bản gốc. Cách vẽ viền, bóng và vùng chuyển cảnh có thể cho kết quả khác ở từng điểm ảnh.
- Lượt này kiểm thử bảy cách che, watermark trong preview và video xuất, bộ ghi WAV bằng PCM tổng hợp, lồng tiếng bằng SAPI và xuất thực tế bốn định dạng. Bản MP4 mẫu là 1280 × 720 ở 30 FPS. Các bản còn lại dùng 60 FPS, 120 FPS và 24 FPS.
- Bản gốc có quy trình lồng tiếng riêng và vùng che có thể được giới hạn theo đoạn nguồn. Bản clone dùng giọng Windows và áp dụng một vùng che do người dùng chọn cho từng clip. Chưa có tỷ lệ tương đương tổng thể đã đo.
- Edit Video mở ngay trong cửa sổ chính của clone. Thanh **Chức năng** bên trái vẫn hiện để chuyển sang Dịch truyện và các mục khác. Editor tạm dừng phát khi rời trang. Khi quay lại **Edit Video**, đầu phát và thay đổi chưa lưu vẫn còn. Nút **Quay về** đóng editor và mở danh sách dự án.
- Timeline dùng thước thời gian, màu theo loại clip, hình đại diện video và icon trên từng layer. Nút **Khóa** chặn sửa clip trong layer. Có thể ẩn hình, tắt tiếng hoặc xóa layer trên timeline. Chọn tên layer để đổi tên, chỉnh gain tổng và đưa layer lên hoặc xuống.
- Chọn clip để chỉnh bằng thanh trượt và ô số trong **Chi tiết**. Với video và âm thanh, chỉnh tốc độ làm thay đổi thời lượng trên timeline và giữ đoạn nguồn. Thanh công cụ có sao chép, cắt, dán, nhân bản, tách âm, bắt dính và **Toàn bộ**. Dùng **Logo** để thêm ảnh thương hiệu.
- Trong **Review phim**, chọn **Layer phụ đề** hoặc **Âm thanh gốc**, chọn lớp và đánh dấu các clip muốn xử lý. Nguồn âm thanh dùng Whisper Base trong thư mục `AI` hoặc bộ nhớ đệm của bản gốc. Phần ngữ cảnh có thể nhập trực tiếp hoặc mở từ Word DOCX và TXT UTF-8.
- **Cục bộ** dùng tóm tắt trích chọn. **Gemini API** gửi bản chép lời và ngữ cảnh để viết lời dẫn. Nhập khóa trong hộp thoại hoặc đặt `GEMINI_API_KEY`, rồi bấm **Tải model Gemini** để chọn model hỗ trợ viết lời dẫn. Khóa đã nhập dùng cho lần chạy hiện tại.
- Với tài khoản CapCut Pro, chọn **CapCut Web · dùng tài khoản Pro**. Sau khi viết xong lời dẫn, cửa sổ tiếp theo cho sao chép lời dẫn, mở CapCut và chọn tệp audio bạn vừa tải về. Rinachi tự đưa tệp vào timeline. Với dịch vụ riêng tương thích `GET /v2/speakers` và `POST /v2/synthesize`, chọn **CapCut TTS · URL dịch vụ riêng**, nhập URL gốc hoặc đặt `RINACHI_CAPCUT_TTS_URL`, rồi tải danh sách giọng tiếng Việt. Lời dẫn được gửi sang dịch vụ đã chọn.
- Có thể chọn giọng Windows có sẵn hoặc Microsoft Edge TTS khi Python dùng để chạy Edit Video đã cài `edge-tts`. Chọn Edge TTS sẽ gửi lời dẫn lên dịch vụ đọc.
- **Tạo review phim** thêm lớp âm thanh riêng tại đầu clip nguồn đầu tiên, giữ giọng đọc trong thời lượng dự án, và tạo WAV cùng TXT trích dẫn nếu đã bật tùy chọn. Có thể nghe lại ngay trên timeline và dùng **Hoàn tác** để gỡ lớp vừa thêm.
- Bản nội bộ chưa có đăng nhập, xác thực hạn dùng thử hoặc kết nối trang admin. Để đưa lên bản thương mại cần thông tin giao tiếp của hệ thống hiện có cho tài khoản thường, bao gồm đăng nhập và kiểm tra gói còn hạn.
- **Thiết lập chung** có tám nhóm. Trang **Review phim** tách thiết lập cục bộ, trực tuyến, nhịp lời dẫn và thể loại/ngữ cảnh. **Về mặc định** áp dụng cho nhóm đang xem sau khi bấm **Lưu cài đặt**.
- **Tải tài nguyên** mở Trung tâm tài nguyên. Có thể mở từng nhóm, xem chi tiết từng model và chọn những gói cần tải. Rinachi kiểm tra dung lượng trống và yêu cầu xác nhận trước khi ghi tệp. Whisper Base, Small, Medium và model Piper VAIS1000 có luồng tải xác minh mã băm. Whisper Base dùng lại cache nếu tương thích. Mục Phụ đề cho chọn model Whisper để STT và Review phim sử dụng khi nhận dạng. Piper có thể tải model, còn phát giọng cần bộ chạy riêng. Các mục dịch truyện và các nguồn giọng chưa tích hợp có trang chi tiết và liên kết tới nguồn dự án.
- **Giọng đọc Review phim** hỗ trợ Windows, CapCut Web, dịch vụ CapCut riêng, Microsoft Edge TTS và Google Cloud TTS. Google dùng `GOOGLE_TTS_ACCESS_TOKEN` và `GOOGLE_TTS_PROJECT`. Nhịp review điều chỉnh lượng lời dẫn. Gemini dùng phong cách kể và thể loại khi viết.
- **AI MCP** kết nối máy chủ Streamable HTTP, nhận token theo phiên hoặc `RINACHI_MCP_TOKEN`, hiển thị mô tả và schema tham số của công cụ đã chọn. Người dùng xác nhận từng lần gọi.
- **TTS** mở văn bản TXT, chỉnh tốc độ, nghe thử và xếp hàng xuất WAV. Nguồn Windows chạy trên máy. Hai giọng tiếng Việt Hoài My và Nam Minh dùng Edge TTS khi Python có `edge-tts` và máy có kết nối mạng.
- **STT** tạo SRT có mốc thời gian từ Whisper Base. Chọn tự nhận diện hoặc tiếng Việt, Anh, Trung, Nhật, Hàn. Cũng có TXT tiếng Việt theo cách cũ và TSV mốc giọng nói bằng Silero VAD.
