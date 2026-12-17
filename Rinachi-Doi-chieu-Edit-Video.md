# Đối chiếu Edit Video · Rinachi Studio v1.0.0.188

## Xuất và hòa âm

Dùng lại sáu MP4 bản gốc từ dự án Edit Video đối chiếu. Clone xuất MP4 mới ở 640 × 360, 30 FPS, AAC stereo 48.000 Hz. Không xuất thêm MP4 bằng bản gốc và không tải model.

Đã đọc bytecode trực tiếp từ kho PyInstaller trong `desktop/runtime/.engine/r.exe`. Các mô-đun dùng để đối chiếu gồm `editor_v2`, `project_workspace`, `layer_exporter`, `export_audio_disk` và `transform_advanced`. `RinachiStudio.exe` là trình chạy. Gói cài còn có `desktop/studio.dat`.

- **Tiếng gốc** dùng đoạn đầu và cuối, khi tiếng thử là tín hiệu chính. Bản gốc chạy `atempo` ngay cả ở 1×, trước lấy mẫu 44.100 Hz. Đồng bộ thứ tự EQ, khử âm xì, nén, stereo và chế độ cao độ Rubber Band.
- **Thu âm** đối chiếu clip riêng với đoạn chồng 4,650–5,150 giây trong video. Trước sửa, ước lượng từ đoạn chồng cho lệch khoảng 37 mẫu. Khôi phục xử lý tempo của clip và đặt vị trí khi trộn theo số mẫu.
- **Lồng tiếng** đối chiếu clip WAV riêng với đoạn phát 0,900–5,829 giây. Trước sửa, đoạn lời đầu lệch khoảng +43 mẫu, đoạn sau khoảng −212 mẫu. Cùng thông số xuất, khác biệt xuất hiện trước bước chuẩn hóa và mã hóa AAC.
- Sau khi khớp bộ lọc từng nguồn, sai khác còn lại gần như một độ trễ cố định 238 mẫu. Bản gốc giữ độ trễ dự trữ của bộ giới hạn đỉnh trước khi chuẩn hóa. Clone nay áp dụng cùng thứ tự trong luồng chuẩn hóa.

| Mẫu | Tương quan trước sửa (đã căn thời gian) | Tương quan sau sửa | Lệch sau sửa (mẫu) | PCM hai kênh trùng từng byte |
| --- | ---: | ---: | ---: | --- |
| Cân bằng nhẹ | 0.4886 | 0.9998408 | 0 | Còn khác |
| Tự nhiên | 0.4903 | 1.0000000 | 0 | Có |
| Ấm nhẹ | 0.4934 | 0.9998314 | 0 | Còn khác |
| Lời thoại rõ | 0.4898 | 0.9998660 | 0 | Còn khác |
| Giọng trầm | 0.5030 | 0.9998759 | 0 | Còn khác |
| Giọng sáng | 0.4779 | 0.9998746 | 0 | Còn khác |

Phép đo thực hiện trên MP4 đã giải mã. Kết quả 0 mẫu áp dụng với dự án mẫu và sáu thiết lập đã thử. Bản gốc và clone đều báo bỏ qua phần đệm khởi động 1.024 mẫu của AAC. Các giá trị riêng từng nguồn là ước lượng từ đoạn tương ứng, vì MP4 tham chiếu chứa bản trộn duy nhất.

## Từng công cụ trên màn Edit Video

| Công cụ | Kết quả đối chiếu |
| --- | --- |
| Media | Cùng luồng nhập, tìm theo tên và đưa vào layer. Đã thử đưa media vào layer và hoàn tác trên clone. |
| Văn bản | Clone có văn bản tự do và 10 thẻ mẫu theo title_templates trong r.exe. Đã thử chèn, kéo thả, sửa nội dung trên trình phát, căn chữ, lưu và xuất. |
| Phụ đề | Đã kiểm tra nhập và xuất SRT. Đã dựng lại Xuất lớp lồng tiếng ra MP3 và so đầu ra với bản gốc. Đã thêm Tạo phụ đề tự động từ âm thanh hoặc layer chữ, với đầu ra timeline và SRT. Thử thật một đoạn tiếng Việt bằng Whisper đã cài. Dịch Gemini API đã thử bằng phản hồi mô phỏng. Còn thiếu chọn từng clip trong một layer và đối chiếu Gemini Web, ChatGPT Web. |
| Cắt khung trong thư viện | Cùng nhóm mẫu 1:1, 9:16 và 16:9. Clone có thanh trượt và ô phần trăm cho bốn cạnh, lưu vào dự án và áp dụng chung cho preview, export. Đã thử kéo góc trên cả hai bản. |
| Âm thanh | Đã đo tiếng gốc, thu âm và lồng tiếng, và thử hiệu ứng âm thanh trên clip. Đã bổ sung tab Sóng nhạc gồm 13 mẫu từ waveform_presets trong r.exe. Nhấp hoặc thả để chọn nguồn, sau đó đặt lớp sóng trùng đoạn audio trên một layer trên cùng. |
| Chuyển cảnh | Clone có 40 thẻ Giữa hai cảnh và 17 thẻ Vào / ra. Đã thử kéo thẻ tới điểm nối, chỉnh thời lượng và gỡ khối. Xem kết quả bên dưới. |
| Hiệu ứng | Tab dùng đúng nhóm 4 mẫu Ánh sáng & nét và 2 mẫu Chất liệu của editor_shell. Thẻ dùng atlas gốc và có kéo thả cùng tinh chỉnh trực tiếp. |
| Bộ lọc màu | Đã dựng lại 12 thẻ Bộ lọc clip, 5 mẫu Toàn dự án và các thanh Độ sáng, Tương phản, Bão hòa. Đã thử reset, hoàn tác, preview và MP4. |
| Trình phát | Đã kiểm tra preview và xuất trên cùng timeline. |
| Vừa khung | Khi chọn video hoặc ảnh, Vừa khung căn về tâm và tăng tỷ lệ để phủ canvas. Test cả clip đã cắt, hoàn tác và lưu lại. |
| Cắt khung trên trình phát | Mở tab Cắt khung, chọn video hoặc ảnh bằng cách nhấp preview, kéo góc cam hoặc giữ Ctrl để cắt đều. Đã thử khóa layer, hoàn tác và MP4. Cách vẽ viền khi đang kéo chưa được so từng pixel. |
| Logo | Ảnh logo được đặt từ đầu và giữ suốt timeline. Bản gốc còn có bộ thiết kế logo, chữ phụ và mẫu bố cục. |
| Biến đổi | Đã đối chiếu 12 tổ hợp mẫu ở lượt trước. Lượt này kiểm tra lại sáu mẫu âm thanh với chuỗi xử lý mới. |
| Watermark | Đã thử xem trước và kiểm tra pixel khi xuất. |
| Che Sub | Đã kiểm thử bảy chế độ che và kết quả xuất. |
| Tùy chỉnh | Nút đã mở danh sách tỷ lệ và độ phân giải. Đã thử nhập kích thước riêng, từ chối số lẻ, áp dụng và hoàn tác. |
| Lưu | Đã lưu và mở lại dự án để kiểm tra khung hình và chỉnh sửa đã lưu. |
| Help | Có hộp cẩm nang cuộn được, ghi các phím và thao tác đang hỗ trợ. |
| Xuất video | Hộp thiết lập riêng có định dạng, tên clip, nơi lưu, độ phân giải, FPS và chất lượng. Đã thử đổi tên và xuất MP4. Màn theo dõi tiến độ chi tiết của bản gốc vẫn còn khác. |

## Xuất lớp lồng tiếng ra MP3

- Đối chiếu trực tiếp `audio_export` và `features.timed_audio` trong kho của `r.exe`. Clone mở lựa chọn layer có âm thanh, bỏ layer bị tắt/ẩn, giữ vị trí tuyệt đối và khoảng lặng, chọn đường dẫn và hỗ trợ hủy.
- Đã xuất từ hai bản với layer Lồng tiếng của dự án mẫu. Cả hai tệp dài 6,000 giây, stereo 44.100 Hz, 192 kbps. Phép đo dạng sóng mono sau giải mã cho tương quan 1,0000 và độ dịch 0 mẫu. Đã thử hủy và kiểm tra không còn tệp đích. Số Credit Flow của bản gốc giữ nguyên.

## Văn bản và kho bytecode

- Đọc tĩnh toàn bộ 85 mô-đun trong gói features.video_editor, gồm 2.141 đối tượng mã. Các tệp trong Rinachi-Edit-Video-Bytecode.zip gồm chỉ mục và bản dịch lệnh của bytecode Python 3.12. Gói này không đại diện cho mã Python gốc có chú thích hoặc các phụ thuộc ngoài gói.
- Đối chiếu trực tiếp tab Văn bản và thao tác thêm thẻ trên Rinachi v1.0.0.188, rồi hoàn tác trên dự án mẫu gốc. Clone đã chạy thử chữ nhiều dòng tiếng Việt, đủ 10 thẻ, thao tác thả Qt, sửa trực tiếp và hủy sửa, căn chữ, lưu mở lại và MP4. Bài thử MP4 so khung giải mã với khung preview của clone.
- Đã mở v188 để đối chiếu Nâng cao, gồm Độ mờ, Kích thước, Xoay, Ngang, Dọc, Bật viền, Màu viền, Độ dày viền, Màu phát sáng, Cường độ phát sáng và Độ lan sáng. Đã thêm Độ dày nét chữ và Khoảng cách dòng vào Cấu hình. Thêm bốn góc giữ góc đối diện hoặc phóng quanh tâm bằng Ctrl. Kéo phần thân để di chuyển. Một lần kéo có một bước hoàn tác. Bài thử Qt xác nhận layer khóa chặn kéo, lưu mở lại giữ thông số và keyframe. MP4 640 × 360, 24 fps có sai số màu tuyệt đối trung bình 1,49/255 ở đầu clip và 1,34/255 tại giây thứ nhất so với preview clone. Chưa đo sai số pixel giữa bộ vẽ chữ của hai bản. Xem Rinachi-Edit-Video-85-Modules.md để theo dõi từng mô-đun.




## Sóng nhạc

- Đối chiếu r.exe v1.0.0.188 qua waveform_presets, audio_visualizer, editor_shell và layer_timeline. Đã mở danh sách, hộp chọn nguồn và bảng Chi tiết trên bản gốc với dự án mẫu rồi hoàn tác lớp sóng thử.
- Danh mục có đủ 13 mã line, bars, mirror, dots, pulse, soft, circle, triangle, square, diamond, hexagon, capsule và ring. Cả nhấp thẻ và MIME kéo thả đều mở hộp nguồn. Clip sóng dùng thời điểm và độ dài của audio nguồn. Chi tiết có đổi/ngắt nguồn, chiều ngang, màu, nền, viền, phát sáng và đổ bóng.
- Clone phân tích phổ từ clip và dùng chung bộ vẽ cho preview và MP4. Các bài thử Qt qua chọn nguồn, kéo thả, phát liên tục, tắt tiếng, đổi nguồn, lưu mở lại và xuất MP4 có video cùng audio. Với đoạn thử 640 × 360 ở 24 fps, sai số tuyệt đối trung bình preview so với MP4 H.264 là 0,197/255 tại 0,625 giây và 0,335/255 tại 1,250 giây. Hai phép đo này so preview và export của clone. Chưa đối chiếu từng pixel giữa bộ vẽ của hai bản.

- Từ EXE EditMusicWaveform, đã mở dự án Edit Video – Đối chiếu Rinachi, chọn Remix · Bass Drop và dùng clip Lồng tiếng làm nguồn. Lớp mới nằm trên cùng, từ 00:00,900 đến 00:05,829. Đã tua đến đoạn có lời để kiểm tra phổ và xuất tệp Rinachi-Song-nhac-Du-an-doi-chieu.mp4. FFprobe xác nhận H.264 640 × 360, 24 fps, AAC và thời lượng 6,000 giây. Đã giải mã kiểm tra hình sóng trong MP4 rồi hoàn tác lớp thử trên timeline.


## Chuyển cảnh

- Đối chiếu hai tab trong editor_shell của r.exe v1.0.0.188, mã nhận thả trong layer_timeline và cách căn điểm nối trong editor_v2. Đã mở bản gốc để xem Iris In, hộp Tinh chỉnh, thanh thời lượng, Hết clip, Đặt lại mặc định và khối trên timeline.
- Clone dùng đủ 40 mẫu Giữa hai cảnh và 17 mẫu Vào / ra từ effects_engine. Bộ thẻ dùng hình minh họa dựng từ bộ vẽ của clone. Thả thẻ Giữa hai cảnh vào điểm nối hợp lệ, rồi chỉnh trong hộp Tinh chỉnh. Nhấp khối để sửa, nhấp phải để gỡ. Cặp mới mặc định 1,5 giây và nằm hai phía của điểm nối. Clip liền nhau giữ tổng thời lượng. Khe hở tối đa một giây có thể được khép lại và khôi phục khi gỡ.
- Đã thử luồng thả ở các vị trí đúng/sai, layer khóa, Vào / ra, Hủy, Hết clip, sửa thời lượng và lưu/mở lại. Đã kết xuất mẫu của toàn bộ 40 hiệu ứng và chạy lại bài thử chuyển cảnh kiểu cũ. Bài thử chính xuất MP4 H.264/AAC dài 4 giây ở 320 × 180, 24 fps, từ hai clip màu có âm thanh. Tại 2 giây, Qt preview đọc RGB 127/14/126 và khung giải mã đọc 125/0/126. Hai giá trị đo sự pha màu trong clone. Hình ở phần ngoài ranh giới clip dùng khung đầu hoặc cuối để tiếp tục pha hình. Chưa so khung hình với MP4 xuất từ bản gốc.

## Bản chạy độc lập và icon

- Đường gọi EXE dùng bộ biên tập Python trong thư mục clone. Đã bỏ dò kho tải và cache Whisper của Rinachi gốc. Model dùng thư mục AI/models của clone hoặc cấu hình Tài nguyên.
- Đã kiểm tra 47 SVG gốc dùng cho 49 tên điều khiển Edit Video. Thanh trái và nhóm hệ thống dùng 12 ảnh raster kết xuất từ SVG cục bộ. Bố cục, màu, cách hiển thị theo trạng thái và các chức năng còn lại cần đối chiếu trên app thật trước khi ghi mức khớp 100%.

- Gói Rinachi-Studio-Doc-lap.zip được giải nén sang một thư mục kiểm thử mới. Đã chạy EXE ở chế độ smoke test và chạy luồng Edit Video từ thư mục đã giải nén, với hồ sơ Qt mới và các dependency Python/FFmpeg của máy. Bài thử chuyển cảnh, lưu dự án và MP4 H.264/AAC đều qua. Bộ nạp icon WinForms đọc thành công đủ 12 ảnh cục bộ. Bộ nạp Whisper bỏ qua cache bản gốc giả lập và nhận thư mục model được cấu hình rõ ràng. Không tải model.


## Hiệu ứng và Bộ lọc màu

- Đối chiếu nhóm, thứ tự, nội dung atlas và các thiết lập trong editor_shell, editor_v2 và effect_artwork của r.exe v1.0.0.188. Hai atlas được đóng gói cục bộ. Bộ lọc toàn dự án gồm Nguyên bản, Điện ảnh, Rực rỡ, Mềm dịu và Đen trắng. Màu toàn dự án áp dụng sau khi ghép các lớp và được lưu cùng project.
- Đã thử nhấp/thả vào clip, khóa layer, preview thông số, áp dụng, hủy, đặt lại mặc định, tinh chỉnh và gỡ trong mục Đã áp dụng. MP4 kiểm thử 640 × 360 ở 24 fps dùng Soft Glow, Warm Tone và phối màu toàn dự án. Giá trị sai số màu tuyệt đối trung bình 0,443/255 đo giữa hình preview tạm dừng đã giải mã và một khung MP4 của clone. Phát liên tục vẫn dùng bộ giải mã phát của Qt.
- Các nút lấy SVG gốc được kết xuất qua QSvgRenderer. Đã xác nhận cả 50 tên icon đã ánh xạ có pixel hiện hữu. Hai tab đã được đối chiếu với code bố cục và ảnh thẻ gốc. Cửa sổ bản gốc đang treo trong lượt làm này, nên chưa đo pixel giao diện hay xuất video tham chiếu bằng bản gốc.
