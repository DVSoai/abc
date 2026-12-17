# Kho manga · Tải tiếp và dịch chương · 13/12/2026

Tham chiếu bytecode r.exe 1.0.0.190. Bản gốc yêu cầu cập nhật ở lần thử trước nên không xác nhận trùng từng điểm ảnh.

| Mục | Bằng chứng gốc | Clone và kết quả |
|---|---|---|
| Kho manga | features.manga_download.offline_ui.OfflineLibrary.sync_actions 220, open_record 254, show_menu 265 | Chương hoàn tất có Đọc chương. Chương dở có Tải tiếp chương. Khi có trang, có Dựng / dịch chương và Xuất CBZ. Đã thử nút và đổi trạng thái. |
| Lưu và tải tiếp | MangaDownloadPage.download_chapters 353, resume_library_chapter 456, library.download_chapter 117–168, persist 135 | Lưu chapter.json sau mỗi trang, page_files từ 1, files theo thứ tự, chữ ký SHA-256 trên các đường dẫn URL nối bằng xuống dòng, bỏ query. Kiểm tra lại ảnh, giữ tệp cũ khi nguồn đổi. Dùng DPAPI của tài khoản Windows để bảo vệ danh sách URL lưu trong clone. Chương cũ thiếu nguồn cần nhập đủ liên kết. Clone tuần tự, dừng sau trang hiện tại. |
| Kết quả tải | Máy chủ HTTP thử 127.0.0.1, ảnh tạo riêng | GET trang 1 thành công, trang 2 lỗi 503. Bấm tải tiếp, chỉ GET trang 2 và 3. Thử khác dừng sau trang đầu, đổi query rồi tải tiếp, bỏ qua trang đã có. Chưa thử máy chủ MangaDex thực hoặc URL hết hạn. |
| Nhập chương | MangaDownloadPage.edit 450–454, ComicWorkspace.import_paths 351 | Mở dự án tên bộ và chương, lưu danh sách 1–500 trang tại .rcomicclone.pages.json. Có thể mở lại qua Dịch truyện. Chương dở chỉ nhập trang hiện có, cần tải đủ trước để dịch toàn bộ. |
| Dịch | EditorWorkflow.__init__, Dịch trang đã chọn và Dịch toàn bộ | Dùng ComicTranslationPage.ProcessMangaPage và ComicSettings. Kết quả PNG có đánh số, dữ liệu nhận dạng và bản dịch JSON nằm trong thư mục .translations cạnh dự án. Tạm dừng sau từng trang, chạy lại cùng cấu hình sẽ bỏ qua kết quả đã có. Sửa trang mở công cụ một trang riêng. Bố cục clone dùng danh sách trang, hình chính và thanh lệnh rút gọn. |
| Phạm vi kiểm thử | WinForms, cấu hình thử | Đã thử mở 3 trang, báo thiếu tài nguyên, luồng mock bấm dịch trang rồi dịch tất cả, ghi 3 ảnh mock và lưu chỉ mục kết quả. Đã thử dừng và tiếp tục với hàm giả lập. Không có model Manga CPU, phát hiện chữ, OCR 48px, LaMa trong thư mục mặc định. Chưa chạy OCR, dịch ngôn ngữ hoặc phục hồi ảnh thật. Không tải model. |

Ảnh minh chứng ở Minh-chung-Chuong-manga. Mock.png là dữ liệu mô phỏng, không phải bản dịch thật.
