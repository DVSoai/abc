# Kho manga · 13/12/2026

Đã đọc bytecode r.exe trước khi sửa. Bản MangaShelfV190 chứa cả Kho và Kho manga.

| Tham chiếu | Clone | Kiểm thử |
|---|---|---|
| library_hub.show_manga_library, offline_ui.OfflineLibrary.set_records | Nút Kho manga mở Thư viện trên máy của Tải manga, một bìa mỗi bộ, tìm theo tên. | Qua bộ thử từ thanh chính với 2 bộ, 4 chương. |
| library.inventory, is_complete, chapter_files | Hỗ trợ chapter.json và thư mục ảnh clone. Chương có manifest phải hoàn tất và đủ số trang mới bật đọc. Thư mục cũ thiếu manifest coi ảnh hiện có là đủ. | Kiểm tra cấu trúc phẳng, lồng, sắp chương 2 trước 10, trang 1/2/10, khóa chương tải dở. Chưa xác minh mọi định dạng metadata của nhà cung cấp. |
| OfflineLibrary.open_book, filter, sync_actions, show_menu | Lưới chương, tìm kiếm, trạng thái chương, đọc và xuất CBZ. | Đọc thử, trở về bộ, xuất và mở lại CBZ đủ 3 trang. Chưa thử chọn đường dẫn của Windows. |
| reader_ui.ReaderPane, MangaReader.configure | Vừa trang, vừa chiều rộng, thu phóng, ảnh nhỏ, chọn trang/chương, lưu vị trí theo chương. | Đã thử trang sau, mở lại đúng trang 2/3, thay chương, bấm ảnh nhỏ và phóng to. Vẫn đọc từng trang, chưa cuộn liền chương và chưa có ngăn tìm chương trong trình đọc. |

Chưa có tải tiếp chương dở, hàng đợi tải và dựng/dịch nguyên chương từ Kho. Nút dịch chỉ mở công cụ Dịch truyện cho một trang, chưa chạy OCR hoặc dịch thật. Chưa so cửa sổ gốc trực tiếp do phiên tham chiếu yêu cầu cập nhật. Không tải model. Ảnh thử dùng trang màu tự tạo.
