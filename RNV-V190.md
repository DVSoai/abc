# Kho · Ghép ảo RnvV190

Tham chiếu r.exe 1.0.0.190, SHA-256 E91E76D664302BF7AA2E472B4714FC145A74F1D9F7847BB509DC352D8822D957. Chỉ dùng bytecode tham chiếu trong kiểm thử. Báo cáo này cập nhật phần kết luận cũ trong Rinachi-RNV.md.

- Kho → chọn các video → Ghép video → Ghép ảo. Giữ nguyên đường dẫn, dung lượng và ngày sửa của các tập. Mặc định tạo JSON UTF-8 chuẩn rinachi_virtual_video v1 có đường dẫn tuyệt đối, thời lượng, kích thước, mốc sửa nano giây, chiều rộng, chiều cao và cờ âm thanh. Không chứa dữ liệu video. Đường dẫn đọc được ở dạng văn bản.
- Đã chạy project_file.decode_project (52), features.download.virtual_video.load_virtual_video (15) với check_sources=True và media.check_media_container trên hai MP4 do FFmpeg tạo. Tệp từ EXE clone được chấp nhận. source_at (38) khớp ở −1, 0, 0.99, 1, 1.05, 2.5, 100 giây. Không chạy giao diện r.exe.
- RNCX v1 như create_virtual_video (43) → project_file.encode_project (44). Đã thử hai chiều với bytecode và khóa tạm 32 byte, phát hiện sửa dữ liệu. Đọc và ghi gói này cần biến môi trường RINACHI_RNV_KEY_HEX chứa khóa định dạng hợp lệ do chủ dự án cung cấp. Chưa kiểm chứng bằng khóa thực tế của bản cài. Không gọi trình nạp tài nguyên của bản gốc. Đọc được JSON đời cũ của clone. Từ chối nguồn đã đổi ngày, URL, tham chiếu lồng nhau.
- Đã thử Qt ngoài màn hình với âm thanh tắt ở trình phát thử. Phát liên tục qua ranh giới 1 giây, tạm dừng, tua 400 → 1500 → 200 ms, kiểm tra màu và vị trí cục bộ rồi phát tiếp. Chưa nghe qua loa.
- Edit Video mở .rnv thành các clip liên tiếp. Nhập trong Media đưa từng nguồn vào thư viện. Đã thử lưu, nạp lại dự án dài 2500 ms, xác minh hai khung hình ở 250 và 1300 ms. Giới hạn timeline 24 giờ. Chỉ thử hai MP4 H.264/AAC trên máy hiện tại.
- Chạy EXE trong bin/RnvV190 cùng thư mục dự án đầy đủ, Python có PySide6 và FFmpeg/ffprobe. Chưa thử máy sạch. Không tải model.
