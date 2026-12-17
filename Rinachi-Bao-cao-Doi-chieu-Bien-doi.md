# Đối chiếu Biến đổi video và Chi tiết / Layer

Dự án Edit Video mẫu có một video, hai clip âm thanh và một lớp chữ. Bản gốc Rinachi Studio v1.0.0.188 và clone xuất MP4 H.264/AAC, 640 × 360, 30 FPS bằng CPU. Khi đổi màu, bộ âm thanh giữ ở Cân bằng nhẹ. Khi đổi âm thanh, màu giữ ở Hoàn thiện nhẹ.

Đã đo **12/12 tổ hợp** có tệp đầu ra từ cả hai bản. Cặp mặc định dùng chung cho hai nhóm.

| Mẫu | Khung hình gốc / clone | Sai lệch RGB trung bình / 255 | PSNR (dB) | Gốc / clone (LUFS) | Đỉnh thực gốc / clone (dBTP) | Tương quan sóng |
| --- | --- | --- | --- | --- | --- | --- |
| Hoàn thiện nhẹ + Cân bằng nhẹ | 180 / 180 | 2.177 | 26.45 | -16.11 / -16.09 | -0.93 / -0.89 | 0.481 |
| Trung tính | 180 / 180 | 2.080 | 27.08 | -16.11 / -16.09 | -0.93 / -0.89 | 0.481 |
| Dịu màu | 180 / 180 | 2.401 | 27.34 | -16.11 / -16.09 | -0.93 / -0.89 | 0.481 |
| Đậm màu | 180 / 180 | 2.447 | 25.88 | -16.11 / -16.09 | -0.93 / -0.89 | 0.481 |
| Đen trắng | 180 / 180 | 2.475 | 26.59 | -16.11 / -16.09 | -0.93 / -0.89 | 0.481 |
| Điện ảnh ấm | 180 / 180 | 2.372 | 26.33 | -16.11 / -16.09 | -0.93 / -0.89 | 0.481 |
| Trong trẻo lạnh | 180 / 180 | 2.353 | 26.38 | -16.11 / -16.09 | -0.93 / -0.89 | 0.481 |
| Tự nhiên | 180 / 180 | 2.177 | 26.45 | -16.10 / -16.13 | -0.91 / -0.84 | 0.483 |
| Ấm nhẹ | 180 / 180 | 2.177 | 26.45 | -16.12 / -16.09 | -0.91 / -0.88 | 0.486 |
| Lời thoại rõ | 180 / 180 | 2.177 | 26.45 | -16.11 / -16.11 | -0.98 / -0.87 | 0.482 |
| Giọng trầm | 180 / 180 | 2.177 | 26.45 | -16.11 / -16.11 | -0.95 / -0.91 | 0.496 |
| Giọng sáng | 180 / 180 | 2.177 | 26.45 | -16.10 / -16.10 | -0.93 / -1.01 | 0.470 |

Sai lệch RGB tính trên video đã giải mã, gồm nền clip, chữ và vùng che phụ đề. Tương quan so sánh dạng sóng sau khi căn mức trễ trong khoảng ±100 ms. Chỉ số này có thể giảm khi pha âm khác nhau dù độ lớn và cao độ gần nhau. Phép đo dùng một dự án mẫu. Kết quả còn phụ thuộc nguồn và bộ mã hóa.

## Sửa và kiểm thử

- Đối chiếu chuỗi lọc hình của bản gốc. Clone dùng lọc bilateral để giảm nhiễu trước hiệu chỉnh màu, dùng thông số làm nét và tối viền đã quan sát, và tắt dithering ở hiệu ứng tối viền.
- Chỉnh chế độ Tái tạo nền của Che Sub để trộn thêm ảnh từ dải lân cận. Với cặp mặc định trong phép đo trước khi thống nhất bộ lọc màu, sai lệch RGB giảm từ 2,579 xuống 2,187.
- Bảng Chi tiết / Layer hiển thị âm lượng theo phần trăm trên một ô toàn chiều ngang, căn đều nút khóa, ẩn, tắt tiếng và nút đổi thứ tự.
- Đã thử đổi tên, khóa, ẩn, tắt tiếng, chỉnh 125%, từ chối 250%, đổi thứ tự, lưu và mở lại, xóa và hoàn tác trên bản sao dự án. Không có cuộn ngang trong vùng thử.
- Hồi quy xuất H.265/AAC, VP9/Opus, MOV 60 FPS, đóng gói nguyên bản, metadata và checksum đã qua.
- Không tải model.
