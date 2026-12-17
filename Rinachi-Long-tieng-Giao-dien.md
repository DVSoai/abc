# Thiết lập chung · Giao diện Lồng tiếng

Kết quả vòng kiểm kê tiếp theo, bao gồm các điểm đã xác minh và còn bỏ ngỏ, nằm trong [Checklist Lồng tiếng](Rinachi-Long-tieng-Checklist.md).

Sáu ảnh của bản gốc được dùng để rà soát bố cục và điều khiển. Bản clone sử dụng ô chọn và ô nhập nền tối bo góc, mũi tên nhỏ, kiểu hiển thị khi lấy tiêu điểm và ô ghi chú có gợi ý. Ô ghi chú cuộn bằng con lăn hoặc phím.

| Mục | Bản mới |
|---|---|
| Cục bộ | Bốn thẻ VieNeu, Chatterbox, Piper, Kokoro. Chọn độc lập với nguồn dịch, có ngôn ngữ, giọng mặc định và tệp giọng mẫu cho model hỗ trợ. Trình dựng đọc các lựa chọn này và tìm tài nguyên theo cấu hình riêng của clone. |
| Trực tuyến | Hai tab con Dịch thuật và Lồng tiếng. Chuyển tab không tự đổi cấu hình nguồn. |
| Nhịp lồng tiếng | Hai ô số đặt cạnh nhau. Tốc độ 50–150% và khoảng nghỉ 0–1.000 ms. Nút Về nhịp tự nhiên trả về 100% và 500 ms. |
| Luồng dịch Web | Chọn 1–4 trình duyệt ẩn và 1–4 tab mỗi trình duyệt cho các lô dịch lời thoại đủ lớn. Mỗi trình duyệt dùng hồ sơ riêng của clone. Hồ sơ bổ sung cần mở để đăng nhập trước khi dùng. Nút mặc định khôi phục 4 × 4. |
| Dịch thuật, ngữ cảnh | Thêm ngôn ngữ đích, hồ sơ ngữ cảnh, phong cách thoại, mức biên soạn, ghi chú và thuật ngữ. Rà soát bằng nguồn AI có hỗ trợ là tùy chọn. Khi lượt rà soát lỗi, dùng bản dịch nháp đã hợp lệ. |
| Phân vai | Hai giọng CapCut vi-VN vẫn khớp theo mã giọng độc lập của clone. Ô chọn cùng giao diện tối với các tab khác. |

Đã thử mở và lưu các tab WinForms, khôi phục nhịp và giới hạn phiên Web, gửi ghi chú/phong cách/thuật ngữ trong yêu cầu giả lập, và chạy bốn câu qua hai hồ sơ Chromium, hai tab mỗi trình duyệt, với trang cục bộ. Kiểm thử Qt xác nhận đưa đúng model, giọng mặc định, ngôn ngữ và tệp mẫu vào bộ gọi TTS cục bộ. Chưa tổng hợp bằng model cục bộ hoặc tài khoản Web thật trong lượt này. Giới hạn Web trong bản này áp dụng cho luồng dịch lời thoại, chưa nối sang Review phim hoặc Fast Edit. Không tải model.
