# Kho · 13/12/2026

Đọc bytecode r.exe 1.0.0.190 trước khi sửa. Chưa đối chứng trực tiếp trên cửa sổ gốc do bản tham chiếu yêu cầu cập nhật.

| Mục | Hàm tham chiếu | Clone và kiểm thử |
|---|---|---|
| Nút Kho, bốn tab | studio_hub, LibraryHubDialog.ensure_panel, change_tab, sync_header | Kiểm tra Video, Âm thanh, Ảnh, Phụ đề. Tìm kiếm riêng từng tab. Đổi nhanh không lấy kết quả của tab trước. Đã kiểm tra bố cục 1320×810, 1000×640. |
| Quét thư mục, dữ liệu | media_index.scan_media, library.scan_videos, matches_library_tab | Đã thử bộ 2 tập, một video lẻ, loại tệp .part.mp4, tách thư mục xuất, nhận MP4 ghép. Nguồn nền tảng suy từ đường dẫn. Trạng thái đã xử lý dựa trên các lần ghép lưu ở clone, chưa bao phủ lịch sử xuất của mọi công cụ. |
| Lưới, danh sách, lọc | library_design.build_library_ui, LibraryDesign.sync_library_design | Đã thử Hongguo, tìm video lẻ, đổi lưới và danh sách, xem poster, quay lại, chọn khoảng 1-2. Chưa xác minh mọi nền tảng. |
| Chọn dự án | VideoLibraryPage.choose_video, create_project | Nút Dự án từ tệp nhận video. Đã thử truyền đường dẫn tệp được chọn. Tạo dự án hai clip bằng shelf_project.py, đọc bằng TimelineProject.load, hai clip có tiếng dài 1000 ms ở 0 và 1000 ms. Chưa thao tác hộp chọn tệp Windows. |
| Ghép | MergeDialog, virtual_video.create_virtual_video, load_virtual_video, project_file.encode_project | Kiểm thử trực tiếp hàm ghép MP4 bằng FFmpeg, FFprobe có hình, tiếng và thời lượng 2,023220 giây. Không kiểm thử kéo thả. Clone dùng nút lên xuống. Thử lưu và đọc danh sách ghép ảo, đúng thứ tự, từ chối tập đã đổi. FFplay chạy với đầu ra giả lập. Định dạng .rnv của clone là JSON riêng, không mở được tệp mã hóa của gốc. Chưa có thanh phát ảo tích hợp tương đương bản gốc. |
| Thư mục, thêm tệp, xóa | MediaLibraryDialog.add_files, VideoLibraryPage.card_menu, confirm_delete | Có lưu tham chiếu, mở thư mục và hộp xác nhận xóa. Chưa thử xóa trên dữ liệu người dùng. |
| Giới hạn | project_mode, media_library | Chưa có lựa chọn Fast Edit đầy đủ. Phát tệp thường bằng ứng dụng Windows. Chưa kiểm tra trên máy sạch. |

Bản build cần thư mục editor, Python, FFmpeg, FFprobe và FFplay cho các chức năng tương ứng. Không đọc thư mục cài đặt gốc. Ảnh do bộ thử WinForms chụp trên dữ liệu mẫu riêng. Không tải model.
