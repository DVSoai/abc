# RNCX · bản 1.0.0.191

Chưa mở được Original.rnv thật. SHA-256 CB39744589A08801610FA8D1DAB82246CA5A1B2B6CA15F1FCA5381C6425E0010. Không thử thay tệp bằng danh sách dựng từ tên các tập.

Bytecode của desktop/runtime/.engine/r.exe giống bản tham chiếu trong Desktop/vi (SHA-256 E91E76D664302BF7AA2E472B4714FC145A74F1D9F7847BB509DC352D8822D957). project_file.py dòng 22–30 đọc assets/project_file.key qua release_text.read_internal_text, chuyển chuỗi hex thành 32 byte. Khi có _bundle_loader, internal_text tra dữ liệu nội bộ. Tệp cài đặt 104 byte không phải khóa thô. Chưa xác minh giá trị khóa thực tế.

Clone không đọc thư mục cài gốc. RINACHI_RNV_KEY_HEX ưu tiên hơn RINACHI_RNV_KEY_FILE. Biến thứ hai nhận đường dẫn tuyệt đối đến bản khóa do chủ dự án cung cấp, 32 byte hoặc chuỗi ASCII 64 ký tự hex. Khi cấu hình khóa, clone dùng khóa này cho cả đọc và ghi RNCX. Khi không có khóa, ghi JSON v1.

Kiểm thử riêng bằng project_file.encode_project với khóa ngẫu nhiên dùng một lần. Đã thử hai chiều, từ chối khóa sai và tệp khóa rỗng. Qt ngoài màn hình phát sang tập 2, tua 400, 1500, 1000, 200 ms. Đã nhập Edit Video và lưu, mở lại. Khung hình đỏ ở 250 ms, xanh ở 1300 ms. Chưa chạy được các bước này với Original.rnv thật. Không tải model.
