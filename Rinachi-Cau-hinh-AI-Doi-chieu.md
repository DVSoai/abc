# Thiết lập chung · Cấu hình AI

Cấu hình AI đi trước AI MCP vì nó sở hữu cấu hình nguồn, URL, model và khóa. AI MCP đọc cấu hình đã có và giữ lựa chọn nguồn riêng của trợ lý.

| Mục | Đối chiếu theo `r.exe` | Kết quả trên clone |
|---|---|---|
| Bố cục | Hai tab Trực tuyến và Cục bộ, danh mục nguồn dùng chung | Dùng hai tab và thẻ nguồn. Thiết lập chung mở ở Cấu hình AI. |
| Thứ tự | Danh sách ưu tiên có di chuyển thẻ và phím Alt + lên/xuống; mặc định trực tuyến là Gemini Web, ChatGPT Web, Google Dịch; cục bộ là M2M100 | Có kéo thẻ, thay đổi ưu tiên bằng nút hoặc bàn phím và lưu hoặc đặt lại thứ tự. Danh sách nguồn trong AI MCP đọc thứ tự từ cùng cấu hình. STT và các node dịch trong Auto có lựa chọn chạy theo thứ tự trực tuyến đã lưu. |
| Kết nối | Hộp theo từng nguồn có URL, khóa, model, tải danh sách và kiểm tra dịch | Đã thêm hộp kết nối, lưu nháp đến khi bấm Lưu cài đặt, mã hóa khóa lưu bằng Windows theo tài khoản hiện tại. Model Gemini được dùng chung với đường chạy Auto và Edit Video. |
| Nguồn cục bộ | M2M100, LM Studio và Ollama | M2M100 mở Tài nguyên. LM Studio và Ollama có URL, model và kiểm tra bằng giao thức tương thích. [Model của LM Studio](https://lmstudio.ai/docs/developer/openai-compat/models) · [API tương thích của Ollama](https://docs.ollama.com/api/openai-compatibility) |

Bài thử trên máy chủ giả lập nội bộ kiểm tra thứ tự mặc định, bỏ mục trùng, mã hóa và đọc lại khóa, từ chối URL không hợp lệ, đường dẫn lấy model, tiêu đề xác thực và nội dung trả về. Kiểm tra Gemini lọc model hỗ trợ sinh nội dung. Không gửi khóa thật, không tải model. [API danh sách model Gemini](https://ai.google.dev/api/models) · [API danh sách model OpenAI](https://developers.openai.com/api/reference/resources/models/methods/list)

Đối chiếu giao diện dựa trên bytecode của `preferences_dialog`, `translation_source_cards` và `translation_api_dialog`. Công cụ điều khiển Windows gặp lỗi khởi chạy nên chưa so trực tiếp hai cửa sổ. Các thao tác của trợ lý AI MCP vẫn là phạm vi tiếp theo.

## Phiên Web riêng và nguồn dự phòng

| Mục | Đối chiếu theo `r.exe` | Bản mới và kết quả thử |
|---|---|---|
| Phiên Gemini Web và ChatGPT Web | Các mô-đun `web_translation` và `web_translation_process` dùng phiên trình duyệt lưu trên máy. | Mỗi dịch vụ có hồ sơ Chrome hoặc Edge riêng của clone. Dùng **Mở phiên Web** để đăng nhập, rồi đóng cửa sổ trước khi chạy tác vụ. Thử bằng Chrome với hai trang cục bộ cho thấy gửi và nhận được tiếng Việt, dữ liệu phiên Gemini tồn tại sau khi mở lại và ChatGPT có dữ liệu riêng. Chưa thử đăng nhập dịch vụ thật. [Hồ sơ Chrome cho DevTools](https://developer.chrome.com/blog/remote-debugging-port) |
| Chuyển nguồn khi dịch | `llm_translation.translate_with_online` thử theo thứ tự trực tuyến và kiểm tra số đoạn trả về. | STT và hai node **Dịch bằng nguồn AI** / **Dịch SRT đa ngôn ngữ** dùng thứ tự đã lưu khi chọn **Theo thứ tự nguồn Cấu hình AI**. Bài thử xác nhận lần lượt bỏ qua nguồn lỗi, nguồn trả thiếu, rồi dùng nguồn hợp lệ. Mốc phụ đề giữ nguyên. Khi hủy, tác vụ dừng. Khi mọi nguồn lỗi, phụ đề giữ nguyên. |
| Google Dịch | Có trong danh sách ưu tiên của bản gốc. | Clone gọi Google Cloud Translation khi có `GOOGLE_TRANSLATE_API_KEY`. Bài thử API giả lập xác nhận gửi khóa trong header, truyền đúng ngôn ngữ và đọc kết quả. [Tài liệu Cloud Translation v2](https://docs.cloud.google.com/translate/docs/reference/rest/v2/translate) |

Kiểm thử dùng dữ liệu cục bộ và hồ sơ trình duyệt tạm. Không tải model.
