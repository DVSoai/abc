# Thiết lập chung · Lồng tiếng

Đối chiếu theo `preferences_dialog.py` và `preferences.py` trong bytecode của `r.exe`. Các điểm tham chiếu gồm nhóm nguồn AI dịch lời thoại độc lập với nguồn giọng, bật phân vai nam/nữ và hai thanh nhịp đọc 50–150% và 0–1.000 ms. Mặc định nhịp của bản gốc là 100% và 500 ms.

| Mục | Bản clone |
|---|---|
| Nguồn dịch lời thoại | Chọn giữ nguyên lời thoại, trực tuyến hoặc cục bộ. Bản clone mặc định giữ nguyên để duy trì hành vi của cấu hình cũ. Khi bật dịch, thử nguồn ưu tiên trước rồi thử nguồn đã sẵn sàng theo thứ tự trong Cấu hình AI. M2M100 yêu cầu bộ cài sẵn và ngôn ngữ nguồn. Giọng đọc được chọn độc lập. |
| Phân vai nam và nữ | Thiết lập hai giọng mặc định. Edit Video cho đổi giọng theo danh sách của dịch vụ đang chọn. Clone nhận nhãn người nói trong phụ đề, giữ vai cho cùng tên đã xác định và dùng giọng chính khi chưa rõ. Khi dịch bằng nguồn AI có thể sinh văn bản, clone cũng yêu cầu nhãn người nói từ ngữ cảnh. Chưa xác minh độ chính xác của nhận vai trên lời thoại phim thật. |
| Tốc độ và khoảng trống | Thanh tốc độ 50–150% áp dụng trên âm thanh tạo ra. Mỗi câu được dùng thêm tối đa mức đã đặt và dừng trước câu kế tiếp nếu phụ đề có khoảng trống. Với 0 ms, giữ khung lời thoại gốc. Phụ đề gốc giữ mốc và phụ đề theo giọng lồng kết thúc theo độ dài WAV. |

## Kiểm thử

- Bài thử WinForms xác nhận lưu và mở lại các lựa chọn Lồng tiếng. Nút **Về mặc định** trả tốc độ về 100%, khoảng trống về 500 ms và tắt phân vai. Các trang còn lại của Thiết lập chung vẫn mở và lưu được trong bài kiểm thử.
- Bài thử Qt xác nhận đọc đúng nguồn dịch, giọng nam/nữ, tốc độ và khoảng trống từ thiết lập đã lưu. Hai giọng Windows thật đọc ba câu mẫu gồm vai nữ, vai nam và câu dùng giọng chính.
- Cùng một câu mẫu, WAV dài 459 ms khi dùng 0 ms và 970 ms khi dùng thêm tối đa 500 ms. Câu tiếp theo bắt đầu ở mốc 1.000 ms. Đã đọc lại các mốc âm thanh và phụ đề. MP4 thử dựng bằng FFmpeg dài 2.500 ms và có cả luồng hình lẫn tiếng.
- Bài thử API cục bộ kiểm tra cầu nối Python–EXE, ưu tiên LM Studio, chuyển sang Ollama khi gặp lỗi và tuyến API tương thích cho chế độ trực tuyến. Không dùng khóa hoặc tài khoản thật, không tải model.

Chưa đối chiếu trực tiếp bố cục hai cửa sổ trong lượt này. Phần đối chiếu bản gốc dựa trên bytecode.
