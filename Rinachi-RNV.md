# Tệp ghép ảo .rnv · Rinachi Studio 1.0.0.190

Đã đọc bytecode của Desktop/vi/r.exe, SHA-256 E91E76D664302BF7AA2E472B4714FC145A74F1D9F7847BB509DC352D8822D957. Số dưới đây là dòng nguồn trong đối tượng mã, không phải offset vật lý của EXE.

| Điểm kiểm tra | Hàm | Kết luận |
|---|---|---|
| Đường dẫn | features.collections.video_library.MergeDialog.__init__ 178–190, pick_output 226 | first = Path(records[0]['path']). generated_path(first.parent, stem, '.rnv'). Mặc định cùng thư mục tập đầu tiên, tên dạng Tên bộ - Ghép 3 tập.rnv, có thể thêm (2) khi trùng hoặc chọn nơi lưu khác. Không có thư mục .rnv cố định. |
| Ghi | VideoLibraryPage.configure_merge 1021 → features.download.virtual_video.create_virtual_video 43–66 | Kiểm tra ít nhất hai nguồn, thông tin video và thay đổi tệp. Gọi project_file.encode_project, ghi joined.rnv trong thư mục làm việc tạm, đổi tên sang đích sau khi kiểm tra lại. |
| Dữ liệu | create_virtual_video 57, 60 | format = rinachi_virtual_video, version = 1, title theo tên đích, sources theo thứ tự. Mỗi tập có path, duration, size, mtime_ns, width, height, has_audio. Không chứa khung hình hay âm thanh. |
| Đọc | features.download.virtual_video.load_virtual_video 15–36 → project_file.decode_project 52 | Kiểm tra định dạng, phiên bản, kích thước tối đa 8 MiB và tối đa 20.000 tập. Khi kiểm tra nguồn sẽ đối chiếu dung lượng, mốc sửa và tệp còn tồn tại. start của mỗi tập, starts và tổng duration được tính khi đọc. project_file.encode_project 44 dùng nén, khóa nội bộ và xác thực dữ liệu. |
| Kho | VideoLibraryPage.virtual_merge_completed 1051, collections.library._library_video_stat 124, media_catalog.catalog_records 8 | Ghi nhận kết quả, lập chỉ mục, liên hệ tập gốc. |
| Phát và tua | collections.virtual_player.VirtualVideoPlayer.__init__ 34, seek 207, toggle_play 237, download.virtual_video.source_at 38 | Ánh xạ mốc thời gian chung sang tập và thời gian trong tập. |
| Sử dụng khác | download.virtual_input.info 13, source_at_time 31, fast_edit.pipeline.describe 13, video_editor.film_review.visual_scenes._source 77 | Các nhánh này trực tiếp đọc hoặc tra mốc khi đầu vào là video ghép ảo. Còn có tham chiếu ở Auto, xem trước, phụ đề, nhập và xuất dự án. Danh sách tham chiếu không đồng nghĩa mọi nhánh đều hỗ trợ .rnv. Xem Minh-chung-Chuong-manga/RNV-index.txt. |

Bản clone dùng JSON rinachi-clone-playlist-1 với path, size, stamp. Chưa tương thích hoàn toàn với tệp gốc. Không dùng khóa, cache hoặc chương trình gốc. Nên giữ các tập gốc và đường dẫn của chúng. Có thể chọn ghép MP4 thật để di chuyển video độc lập. Không phát hiện .rnv trong phạm vi kiểm tra thư mục dữ liệu Rinachi Studio và cấp đầu Downloads. Chưa thử phát một .rnv mã hóa của người dùng.
