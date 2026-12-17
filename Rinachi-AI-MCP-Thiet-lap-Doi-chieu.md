# Thiết lập chung → AI MCP

Đối chiếu từ bytecode của `r.exe` v1.0.0.190, SHA-256 `E91E76D664302BF7AA2E472B4714FC145A74F1D9F7847BB509DC352D8822D957`. Bản gốc đang hiện thông báo “Hãy chạy bộ cài Rinachi mới để mở bản ứng dụng này.” Thứ tự điều khiển, nhãn, giá trị mặc định và logic được xác minh từ bytecode. Khoảng cách và icon được xem trên clone. Chưa so hai cửa sổ cùng lúc.

| Tùy chọn | Hành vi và bằng chứng bytecode | Clone và kết quả kiểm tra |
|---|---|---|
| Trợ lý AI MCP | `PreferencesDialog._add_mcp`, `_update_mcp_power_label`, `accept` và `preferences.DEFAULTS`. Nút Bật · ON / Tắt · OFF, mặc định tắt. | Nút bật/tắt và điều khiển trợ lý trên thanh công cụ đọc cùng cấu hình. Đã xác nhận mặc định, bật, lưu, mở lại và đưa về mặc định. |
| Nguồn AI | `_refresh_mcp_source`, `_add_ai_provider_option`, `configured_chat_sources`, `shared_source_order`. Danh mục có 12 nguồn theo thứ tự gốc. Nguồn thiếu cấu hình bị vô hiệu. Khi đã chọn rõ một nguồn, phiên chạy dùng nguồn đó. Giá trị cũ thiếu hoặc không hợp lệ được chọn từ thứ tự nguồn chung. | Đủ Gemini Web, ChatGPT Web, Gemini API, DeepSeek API, OpenAI, Anthropic · Claude, Groq, Mistral AI, OpenRouter, API tương thích OpenAI, LM Studio và Ollama. Đã thử thứ tự dự phòng khi chưa lưu nguồn, khóa lựa chọn chưa sẵn sàng và lưu LM Studio. |
| Model đang chọn | `_refresh_mcp_source`, `_shared_ai_profile` và `configured_chat_connection`. Nhãn lấy từ model ở Cấu hình AI, dùng nhãn phiên Web cho Web và hướng dẫn kiểm tra kết nối cho nguồn chưa đủ cấu hình. `catalog.chat_candidate` loại model không dùng cho hội thoại. | Nhãn cập nhật từ cấu hình. Đã thử LM Studio với thư viện giả lập, từ chối ID model embedding khi chọn nguồn và xác nhận payload chứa đúng model của nguồn đã lưu. Clone tiếp tục dùng lớp giao tiếp API đang có cho từng nhà cung cấp. |
| Phiên Web | `_refresh_mcp_source` chỉ hiện cảnh báo với nguồn Web. `shared_sources._web_reply` thực hiện yêu cầu qua phiên Web riêng. | Cảnh báo chỉ hiện khi chọn Web. Nhánh Gemini Web và ChatGPT Web dùng hồ sơ Chrome/Edge riêng của clone. Đã thử gửi, nhận và phân tích JSON với hai trang giả lập chạy trong Chromium. Chưa xác minh bằng tài khoản Web thật. |
| Mở Cấu hình AI | `_open_mcp_shared_settings` đưa tới tab Cục bộ hoặc Trực tuyến tùy theo nguồn. | Đã thử chuyển từ LM Studio sang Cục bộ và quay lại, vẫn giữ nguồn đã chọn. |
| Tự thực hiện yêu cầu | `_save_mcp_settings`, `AiMcpDialog.set_auto_execute`, `agent` và `planning.requires_confirmation`. Mặc định bật, đồng bộ nút Tự làm. Khi tắt, các thao tác cần xác nhận chờ người dùng duyệt. | Đã chạy hai yêu cầu thật qua HTTP cục bộ. Lượt tắt chờ bấm Thực hiện, lượt bật chạy ngay. Đã kiểm tra nút Tự làm trong chat ghi đúng trạng thái khi mở lại Thiết lập chung. Bài thử giới hạn ở các thao tác nội bộ hiện có của clone như mở Edit Video. |
| Về mặc định | `_reset_mcp_defaults` đặt tắt trợ lý, nguồn Gemini Web và tự thao tác bật. | Đã thử lưu và đọc lại đủ ba giá trị. |

Công cụ gọi máy chủ MCP thủ công của clone được đưa sang nút **Công cụ MCP** trong khung trợ lý. URL vẫn dùng cùng cấu hình clone và thao tác gọi công cụ thủ công vẫn yêu cầu xác nhận.

Các bài thử dùng hồ sơ cài đặt tạm, hai hồ sơ trình duyệt thử riêng và máy chủ HTTP cục bộ. Không tải model.
