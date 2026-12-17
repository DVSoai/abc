# Thiết lập chung · Dịch truyện

Đối chiếu phần Dịch truyện trong `preferences_dialog` và luồng Manga CPU trong `features.story_translation.engine_worker` của `r.exe`. Các ảnh người dùng gửi được dùng để đối chiếu thêm hai màn Cấu hình AI và Lồng tiếng.

## Cập nhật đối chiếu bản v1.0.0.190

| Mục | Bằng chứng từ bản gốc | Thay đổi và kiểm thử trên clone |
|---|---|---|
| Bố cục | `preferences_dialog._add_comic` tạo ba nhóm theo thứ tự nguồn dịch, dựng trang và chất lượng, ngữ cảnh và thuật ngữ. Màn Windows của bản gốc có ô ngữ cảnh phủ ngang và nút tài nguyên cuối nhóm. | Giữ ba nhóm theo đúng thứ tự, căn các cột nhập liệu, bo góc ô nhập và cho chú thích tự xuống dòng. Đã so màn Windows và dùng kiểm thử giao diện để xác nhận khung nguồn vừa chiều ngang cũng như vị trí nút tài nguyên. |
| Chế độ và nguồn ưu tiên | `features.story_translation.settings.COMIC_DEFAULTS` đặt trực tuyến và theo thứ tự chung. `preferences_dialog._refresh_comic_sources` cập nhật lựa chọn theo chế độ và đánh dấu nguồn chưa cấu hình. | Hồ sơ mới dùng Trực tuyến. Hộp nguồn đổi theo chế độ và trở về mục chung nếu nguồn được chọn thiếu cấu hình. Đã thử đổi qua lại và lưu rồi mở lại. Clone giữ lựa chọn riêng từng chế độ để tương thích với cấu hình hiện có. Google Dịch dùng API và cần khóa trên clone. |
| Thứ tự, nhận dạng, phục hồi nền và cỡ chữ | `_add_comic` dùng ô số với mặc định 1536, 1024 và tự vừa khung. `normalize_comic_settings` giới hạn theo khoảng, giữ số nhập hợp lệ dù lệch bước tăng giảm. | Ba ô số có nút tăng giảm. Đã thử 1536 → 1792, nhập 1801 và 811, lưu rồi xác nhận hai giá trị đến `ComicSettings`. Đã thử về mặc định, thứ tự phải–trái và trái–phải. Worker nhận đúng tham số trong kiểm thử giả lập và dựng PNG thật bằng Pillow. |
| Ngữ cảnh và tài nguyên | `normalize_comic_settings` giới hạn ngữ cảnh 4.000 ký tự. `translation_profile` chuyển ngữ cảnh vào nguồn dịch. | Đã xác nhận giới hạn ô nhập, giữ ghi chú sau khi mở lại, gửi ghi chú trong yêu cầu API giả lập, áp dụng từ điển `nguyên văn => bản dịch` và chuyển nguồn khi API ưu tiên lỗi. |

Kiểm thử lưu cấu hình dùng hồ sơ riêng. Lượt này chưa chạy dịch bằng tài khoản AI trực tuyến thật hoặc OCR/LaMa bằng model thật. Không tải model.

| Mục | Bản tham chiếu | Bản clone và kết quả kiểm thử |
|---|---|---|
| Nguồn AI | Chọn trực tuyến hoặc cục bộ, từng nguồn hoặc theo Cấu hình AI. | Thiết lập chế độ và nguồn ưu tiên riêng cho mỗi chế độ. Nối với **Dịch cả trang**, thử nguồn tiếp theo theo thứ tự đã lưu. Bài thử API giả lập xác nhận chọn đúng đích, chuyển LM Studio sang Ollama khi lỗi và chỉ gửi văn bản OCR cùng ghi chú ngữ cảnh. |
| Thứ tự khung thoại | Manga phải sang trái, truyện màu/Webtoon trái sang phải. | Áp dụng vào cả đọc chữ bằng Manga CPU và dịch cả trang. Đã thử hai khung lệch nhẹ theo chiều dọc và một khung ở hàng dưới. Thứ tự khung giữ nhất quán giữa danh sách gốc, bản dịch và vị trí chữ trên ảnh. |
| Nhận dạng và phục hồi nền | Kích thước nhận dạng 512–2.560 px, phục hồi nền 512–2.048 px, bước 256 px. | Truyền hai giá trị riêng xuống bộ phát hiện chữ và LaMa. Thiết lập mặc định 1.536/1.024 px. Bài thử bộ chạy giả lập xác nhận hai giá trị khác mặc định đến đúng bước xử lý. |
| Cỡ chữ | Tự vừa khung hoặc đặt cỡ ban đầu đến 100 px. | Dùng cỡ đã đặt làm điểm bắt đầu và giảm đến khi văn bản vừa khung. Đã thử dựng PNG với Pillow, giữ nguyên kích thước trang và điểm ảnh ngoài vùng thử. |
| Ngữ cảnh và thuật ngữ | Ghi tên nhân vật, cách xưng hô, thuật ngữ và bối cảnh. | Ghi chú đi vào lời nhắc của nguồn AI sinh văn bản. Quy ước mỗi dòng `nguyên văn => bản dịch` thay thế cụm tương ứng, kể cả khi dùng nguồn không nhận ghi chú tự do. Đã thử ranh giới từ, ký tự CJK và trường hợp khung chỉ có một thuật ngữ. |
| Tài nguyên | Lối mở nhóm tài nguyên dịch truyện. | Nút mở thẳng Trung tâm tài nguyên với nhóm dịch truyện được mở sẵn. |

## Hai màn trong ảnh đối chiếu

- **Cấu hình AI:** lưới bốn cột, 11 thẻ trực tuyến, ba thẻ cục bộ; mỗi thẻ có biểu tượng, trạng thái bật, thứ tự và nút cấu hình hoặc mở phiên theo nguồn. Dùng icon vẽ riêng cho clone. Bài thử WinForms xác nhận số thẻ, vị trí các hàng, trạng thái mặc định và sự hiện diện của icon thao tác.
- **Lồng tiếng:** tách thành Cục bộ, Trực tuyến, Nhịp lồng tiếng, Luồng dịch Web, Dịch thuật/ngữ cảnh và Lồng tiếng giọng nam nữ. Có tab phụ Dịch thuật/Lồng tiếng, icon và thanh trượt tối. Ngữ cảnh và nguồn giọng mặc định được nối vào tác vụ. Tab Web dùng phiên riêng có sẵn, mỗi hồ sơ xử lý một yêu cầu tại một thời điểm.
- **Phân vai CapCut:** danh mục trong bytecode gắn **Thanh Niên Tự Tin · vi-VN** với `BV075_streaming` và **Cô Gái Hoạt Ngôn · vi-VN** với `BV074_streaming`. Hai giọng xuất hiện mặc định khi chọn CapCut TTS. Edit Video đối chiếu mã hoặc tên tiếng Việt với danh sách giọng của dịch vụ được cấu hình và dùng mã do dịch vụ đó trả về. Ô chọn vẫn có nền tối khi phân vai đang tắt. Bài thử gửi hai yêu cầu tạo tiếng qua API giả lập. Chưa thử tạo hai giọng bằng dịch vụ CapCut thật trong lượt này.

Cấu hình lưu, mở lại và về mặc định được thử trong thư mục tạm. Bài thử trang manga dùng bộ nhận dạng và phục hồi giả lập, nguồn dịch nội bộ và bước dựng PNG thật. Chưa chạy lại model OCR/LaMa/M2M100 hoặc dịch qua tài khoản trực tuyến thật trong lượt này. Không tải model.
