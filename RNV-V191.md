# Ghép ảo RnvV191

Đã cập nhật ứng dụng gốc lên 1.0.0.191 với sự đồng ý của người dùng. Desktop\vi\r.exe không mở được một mình. Bản cài chạy qua Launcher với tiến trình RinachiStudio.exe. Phần bytecode dưới đây dùng r.exe 1.0.0.190 có SHA-256 E91E76D664302BF7AA2E472B4714FC145A74F1D9F7847BB509DC352D8822D957.

| Hướng | Thao tác | Kết quả |
|---|---|---|
| Clone → gốc 191 | Kho → Đã ghép → Clone | Nhận JSON v1 484 byte. Trình phát GHÉP ẢO hiện tập 1/2 đỏ, sau đó tập 2/2 xanh. |
| Clone → gốc 191 | Tạo dự án → chọn Clone → Edit Video → Tạo và mở | Mở Clone.rnc, Media hiện VIDEO · Clone.rnv 00:00:02. Thời lượng hiển thị theo giây. |
| Gốc 191 → clone | Ghép ảo Tap_001 rồi Tap_002 bằng Kho gốc, mở bằng bộ đọc clone | Original.rnv 364 byte có đầu RNCX 01. Chưa giải mã được do thiếu khóa định dạng hợp lệ. Chưa phát, tua hoặc nhập được tệp này trong clone. |
| Clone → clone | Player Qt và Edit Video ngoài màn hình | Phát qua mốc 1 giây, tạm dừng, tua 400, 1500, 1000, 200 ms, tiếp tục phát. Nhập Media, mở dự án, lưu và nạp lại 2 clip dài 1000 + 1500 ms. Khung hình tại 250 ms đỏ, 1300 ms xanh. Chưa đo âm thanh. Clone tách tập trên timeline. |
| Bytecode 190 | project_file.decode_project, encode_project, features.download.virtual_video.load_virtual_video, source_at | Đọc JSON clone thành công, so 7 mốc. RNCX hai chiều và phát hiện sửa dữ liệu với khóa thử ngẫu nhiên. Kết quả này không chứng minh đã đọc được Original.rnv. |
| Kiểm tra nguồn | media.check_media_container | Đồng nhất từ chối 3 mẫu MP4 bị cắt, thiếu chỉ mục hoặc tải dở. Sửa tua khi tạm dừng trong cùng tập. Thêm .3gp, .m2ts, .mpeg và .mpg vào danh sách Kho. |

Khóa định dạng 32 byte cần khớp với khóa mà project_file.py lấy qua release_text.read_internal_text khi mở gói RNCX. Nếu chủ dự án có bản khóa định dạng gốc, clone hỗ trợ truyền qua RINACHI_RNV_KEY_HEX gồm 64 ký tự hex. Không lưu khóa trong EXE hoặc báo cáo. Mặc định clone ghi JSON v1. Chạy cùng thư mục dự án, Python có PySide6 và FFmpeg. Không gọi app gốc, không tự đọc khóa từ bản cài, chưa thử máy sạch.

Giữ các MP4 ở nguyên vị trí để dùng lại mẫu. Bản sao .rnv trong Minh-chung-RnvV191 vẫn trỏ tới các tập đã dùng lúc ghép.

- Clone.rnv dùng C:\Users\MarshalDev\Documents\Codex\2026-12-08\a\work\RNV191
- Original.rnv dùng C:\Users\MarshalDev\AppData\Local\Rinachi Studio\Output\Hongguo\RNV Test 191 [9919191919191919191]
- Dự án do bản gốc tạo tại C:\Users\MarshalDev\Documents\Codex\2026-12-08\a\work\qt-render-fixtures\Clone.rnc
