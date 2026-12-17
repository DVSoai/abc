# AI MCP ở cửa sổ chính · 13/12/2026

Đối chiếu bằng disassembly r.exe 1.0.0.190, SHA-256 E91E76D664302BF7AA2E472B4714FC145A74F1D9F7847BB509DC352D8822D957. Bản gốc yêu cầu chạy bộ cài mới. Chưa so ảnh trực tiếp, DPI, hoạt ảnh hay hành vi trên phiên gốc đang hoạt động.

| Mục | Bằng chứng gốc | Bản mới và kiểm thử |
|---|---|---|
| Thanh chính | studio_hub.set_ai_mcp_enabled, show_ai_mcp, AiMcpDialog.sync_shared_connection | Nút AI MCP theo thiết lập bật/tắt. Mở từ thanh chính và kiểm tra tên nguồn cùng model sau lưu. Khi tắt nút bị khóa, chưa có chuyển hướng bằng nút bị khóa. |
| Bố cục | features.ai_mcp.dialog.AiMcpDialog.__init__, fill_suggestion | Tiêu đề, trạng thái nguồn, Trợ lý, Nhật ký, bong bóng chat, bốn gợi ý, khung nhập và nút lệnh. Giữ thêm Công cụ MCP để mở trình kiểm tra riêng của clone. Kho video đã thử điền và gửi. |
| Tin nhắn | ChatTranscript.append_message, ChatLauncher.set_unread, open_chat, hide_chat | Đã thử ẩn khi chờ, nhận hai tin, bấm nút nổi và xóa số chưa đọc. Nút nổi nằm trong cửa sổ chính. Chưa thử ngưỡng 99+ hoặc xác nhận đóng bằng chuột. |
| Gửi | AiMcpDialog.send, greeting_request, open_video_library_request | Có kiểm tra 16.000 ký tự, chào Web và mở Kho ngay trên máy. Đã thử Kho qua hàm nhận lệnh thử. Chưa chạy tài khoản Web hay API thật. |
| Nhật ký | log_drawer.LogDrawer | 400 px khi đủ chỗ, mốc giờ đến giây, giới hạn 500 dòng trong mã. Đã mở khi chờ nguồn và xác nhận. Chưa thử tràn 500 dòng. Chưa tái tạo hoạt ảnh trượt. |
| Tự thao tác | assistant/auto_execute, planning.requires_confirmation, agent.auto_execute | Bật tự chạy, tắt chờ đồng ý hoặc hủy với lệnh do AI đề xuất. Đã thử cả ba và Dừng khi máy chủ trả chậm. Lệnh Kho trực tiếp đi riêng. Chưa bao phủ bộ lập kế hoạch nhiều bước hoặc toàn bộ công cụ gốc. |
| Phạm vi | AssistantReply.Actions, AssistantWindow.HandleReply, Resolve, Execute | Chỉ cho phép mở Auto, Tải video, Kho video, Edit Video. Yêu cầu tạo node trong gợi ý Auto chưa được triển khai thành thao tác tạo node. |

Kiểm thử WinForms bằng hồ sơ tạm, 5 POST qua máy chủ giả lập LM Studio với model fixture-chat. Dùng hàm đếm lệnh thay cho thao tác trên dự án người dùng. Kiểm tra lưu, mở lại, đặt mặc định, cuộc mới, bật/tắt, xác nhận và từ chối, hủy yêu cầu chậm, mở lại trợ lý. Không tải model. Không cần r.exe cho cửa sổ AI MCP. Chưa thử trên máy sạch.

Ảnh bộ kiểm thử trong Minh-chung-AI-MCP gồm Chat.png, Confirm.png và Log.png. Khung Nhật ký được vẽ riêng lên ảnh cửa sổ theo tọa độ control vì DrawToBitmap đảo thứ tự lớp.
