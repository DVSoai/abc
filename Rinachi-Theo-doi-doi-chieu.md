# Theo dõi đối chiếu Rinachi Studio

Mục tiêu là đạt 95% chức năng đối chiếu với bản gốc. Chưa có số đo tổng thể. Bản gốc đối chiếu ở lượt này là v1.0.0.188.

Khi kiểm tra một nhóm, liệt kê từng thao tác quan sát được trên bản gốc rồi ghi kết quả của clone. Chỉ tính một thao tác đạt khi chạy từ giao diện thường, cho kết quả tương ứng và đã kiểm tra việc lưu, mở lại hoặc xử lý lỗi nếu liên quan. Ghi riêng các bước cần dịch vụ thật. Báo tỷ lệ dựa trên số thao tác đạt so với toàn bộ danh sách đã kiểm kê, cùng số thao tác chưa kiểm thử.

| Nhóm | Bằng chứng đã có | Cần đối chiếu tiếp |
| --- | --- | --- |
| Edit Video | Đã đối chiếu Biến đổi video với v1.0.0.188 và kiểm thử H.265/AAC theo bitrate, VP9/Opus theo CRF, metadata/chương, UUID, SHA-256/MD5 và đóng gói clip nguyên vẹn. Đã đối chiếu 7 mẫu màu, 6 mẫu âm thanh và hai mục Tùy chỉnh. Đã xuất MP4 từ từng mẫu và kiểm tra lại khi mở dự án. Đối chiếu hai bản trên dự án mẫu và ghi số liệu trong Rinachi-Bao-cao-Doi-chieu-Bien-doi.md. Các lượt trước đã kiểm thử cắt mép, hoàn tác, thêm media, fade và MOV 60 FPS. | Mở rộng đối chiếu dữ liệu hình và tiếng sang clip và dự án khác, xác minh GPU trên máy có bộ mã hóa tương thích, kéo nới mép clip, các tab thư viện và khung hình khác. |
| Fast Edit | Mục Fast Edit xuất hiện trên thanh chức năng của bản gốc mới. | Mở màn và lập danh sách thao tác trước khi triển khai. |
| Thiết lập chung, Tài nguyên, AI MCP | Mục Lồng tiếng đã có bảng mặc định từ bytecode, kiểm thử riêng của clone và kết quả thử dịch/giọng. [Checklist Lồng tiếng](Rinachi-Long-tieng-Checklist.md) | Đối chứng trực tiếp từng trạng thái trên r.exe khi khôi phục điều khiển desktop và kiểm tra dịch vụ giọng thật. |
| TTS, STT, Giọng clone | Có 21 tên giọng CapCut tham chiếu và đã kiểm thử nhập, phát, xuất lại WAV CapCut thật. | Chưa xác minh được kết nối CapCut trực tiếp có cấp quyền. Đối chiếu STT, Giọng clone và các nguồn giọng theo từng luồng. |
| Auto, Phụ đề | Có mã cho sơ đồ Auto, nối/ngắt dây, node, lịch chạy, tiến độ và lịch sử. | Đối chiếu từng loại cổng, cấu hình node và các bước xử lý phụ đề. Luồng CapCut trực tiếp vẫn cần dịch vụ được cấp quyền. |
| Dịch truyện, Tải video, Tải manga, Kho | Có mục điều hướng và mã trong clone. | Kiểm kê các thao tác trên bản mới và thử bằng dữ liệu mẫu. |

Không tải model trong các lượt đối chiếu. Dùng model đã có sẵn nếu phù hợp.
