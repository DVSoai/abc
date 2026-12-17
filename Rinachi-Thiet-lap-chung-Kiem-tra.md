# Kiểm tra Thiết lập chung của Rinachi

Bản kiểm tra dùng mã nguồn của bản `AiWebFallback`. Bài thử mở cửa sổ WinForms của clone và thao tác trên dữ liệu cài đặt tạm. Phần đối chiếu dùng các mục và hàm đọc được trong `preferences_dialog` của `r.exe`. Phiên điều khiển desktop không khởi chạy được (Windows báo `CreateProcessWithLogonW failed: 32`), nên chưa so trực tiếp khoảng cách, icon và trạng thái hiển thị của hai bản.

| Mục | Chức năng trong `r.exe` | Bản clone và kết quả kiểm tra |
|---|---|---|
| Cấu hình AI | Trực tuyến/cục bộ, kết nối từng nguồn, thứ tự ưu tiên, thử nguồn tiếp theo khi lỗi. | Mở được hai tab và lưu được thư mục model. Lần trước đã kiểm tra phiên Web riêng và đổi nguồn bằng dịch vụ giả lập. Gemini Web và ChatGPT Web chưa thử bằng tài khoản thật. Google Dịch yêu cầu khóa Cloud Translation. Thứ tự nguồn đã nối với STT và hai node dịch của Auto. |
| Lồng tiếng | Nguồn AI dịch lời thoại độc lập với giọng đọc, nguồn dự phòng, quy tắc và ngữ cảnh dịch, phân vai, tốc độ và khoảng trống giữa các câu. | Trang hiện chỉ có tốc độ từ −10 đến 10. Bài thử xác nhận từ chối giá trị ngoài khoảng, lưu, khôi phục mặc định và mở lại. Edit Video đọc giá trị tốc độ này. Các nhóm còn lại chưa có trong trang. |
| Dịch truyện | Chọn chế độ và nguồn AI, thứ tự đọc, kích thước nhận dạng/phục hồi, cỡ chữ, ngữ cảnh và thuật ngữ. | Trang mở được và có nút **Ngôn ngữ Windows**. Các tùy chọn gốc nói trên chưa có trong Thiết lập chung. Việc này không đánh giá lại luồng xử lý ảnh manga đã kiểm riêng. |
| Review phim | Nguồn viết và giọng độc lập, thứ tự nguồn dự phòng, nhịp lời dẫn, hồ sơ bối cảnh và mẫu ngữ cảnh. | Mở được các tab Cục bộ, Trực tuyến, Viết lời dẫn, Giọng đọc, Nhịp review và Thể loại/ngữ cảnh. Lưu được nhịp và thể loại. Auto và Edit Video có đọc các giá trị này. Nguồn viết ở trang giới hạn ở tóm tắt cục bộ và Gemini API. Thiếu thứ tự dự phòng cho viết lời dẫn và trình quản lý hồ sơ ngữ cảnh. |
| Giọng đọc | Nguồn trực tuyến và cục bộ, kết nối từng nguồn, giọng và tham số đọc. | Mở được Cục bộ, Trực tuyến và Tốc độ đọc. Thấy các nút CapCut, Edge và Google. Thử lưu tốc độ 110% rồi mở lại vẫn giữ giá trị. Lượt này chưa phát giọng qua dịch vụ thật hoặc chạy model cục bộ. |
| Phụ đề | Phương thức Whisper, ngôn ngữ video, chọn dịch trực tuyến/cục bộ từ Cấu hình AI và độ rộng dòng. | Lưu được model, độ rộng dòng và thư mục đầu ra. Mở lại giữ đúng lựa chọn model. Thiếu mục đặt **Nguồn dịch phụ đề** trong Thiết lập chung. Chế độ dịch đang chọn tại màn STT. |
| Tải xuống | Chất lượng tải, mức dung lượng bộ nhớ đệm, thư mục video tải, manga tải và video xuất. | Lưu và mở lại được thư mục tải video. Màn tải video dùng thư mục này làm vị trí gợi ý. Thiếu bốn tùy chọn còn lại trong Thiết lập chung. |
| AI MCP | Bật/tắt, chọn nguồn và model, chế độ tự thực hiện, đường dẫn sang Cấu hình AI. | Mở được bộ chọn nguồn, lưu URL MCP, chuyển về đúng trang Cấu hình AI. Luồng chat chọn Web hiện mở trình duyệt thường và yêu cầu dán phản hồi. Chưa chạy yêu cầu qua máy chủ MCP thật trong lượt này. |
| Tài nguyên cục bộ | Lối mở Trung tâm tài nguyên từ Thiết lập chung. | Nút **Tải tài nguyên** mở đúng trung tâm, hiển thị thư mục model đã lưu và để nút **Tải model đã chọn** ở trạng thái tắt khi chưa chọn gói. |

Lần chạy đầu của chương trình kiểm thử hiện lỗi `Cannot access a disposed object` khi hủy cửa sổ kiểm thử trong lúc WinForms còn xử lý nó. Đã sửa cách đóng cửa sổ trong bộ thử, dừng đúng tiến trình kiểm thử bị treo và chạy lại cả tám trang cùng lối mở Tài nguyên. Lần chạy lại thành công.

Không dùng khóa thật, không tải model và không thay đổi cài đặt người dùng. Lượt này rà soát và ghi sai lệch, mã sản phẩm và EXE giữ bản đã bàn giao.
