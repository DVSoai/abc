# Edit Video · Bảng đối chứng Rinachi Studio v1.0.0.188

## Cập nhật Lồng tiếng, Review, timeline, Media và thanh bên · EditVideoSpeechSidebar

- **Lồng tiếng:** Dùng hộp hai cột với nguồn Layer phụ đề, Âm thanh gốc hoặc nhập văn bản, cùng ngôn ngữ, giọng và thư mục đầu ra. Giữ mốc mỗi câu khi đưa giọng vào timeline. Có tùy chọn phụ đề gốc, phụ đề theo giọng lồng và Che Sub. Đã tạo WAV với giọng Windows thật, lưu SRT, thêm layer và hoàn tác cả lượt. Kiểm tra nguồn Âm thanh gốc bằng kết quả nhận dạng mô phỏng.
- **Review phim:** Căn lại tiêu đề, cấu hình nguồn AI, hai cột và chân hộp. Danh sách chọn clip có thể mở/thu gọn. Đã chạy Review cục bộ với phụ đề và giọng Windows, lưu lời dẫn, mở lại và xuất MP4. Gemini, CapCut TTS qua URL và CapCut Web giữ cấu hình theo khả năng đã tích hợp. Lượt này không gửi nội dung thử đến nhà cung cấp trực tuyến.
- **Timeline và layer:** Đối chiếu bytecode toolbar và xác nhận nút đầu là Thêm layer, nút thứ ba là Sao chép. Kiểm tra nhóm nút, Bắt dính, khóa, ẩn và tắt tiếng. Căn lại nút và màu viền theo thao tác từng layer. Hồi quy nhóm và cắt khung vẫn chạy.
- **Menu + trong Media:** Đối chiếu `media_to_layer` và `_add_media_paths_to_layer`. Có cả năm lệnh trong ảnh, gồm chế độ tích tùy chỉnh, tích theo nhóm và tất cả. Các tệp được đưa liên tiếp vào vị trí trống trong layer đang chọn, có hoàn tác cho cả lượt. Kiểm tra bộ lọc, trạng thái tích và từ chối layer khóa.
- **Thanh bên:** Thêm điều khiển thu gọn, ghim Mức sử dụng và Hệ thống ở chân thanh, có CPU/RAM/NET. GPU để dấu gạch vì chưa có số đo. Fast Edit của clone mở luồng tạo nhanh dự án từ tệp video. Account mở thông tin hồ sơ cục bộ. Hai mục này còn khác dịch vụ và luồng xử lý của bản gốc.

Không tải model trong lượt này.

## Cập nhật tương tác trình phát và thanh trên · EditVideoPreviewToolbar

Bytecode `_item_at_viewport`, `mousePressEvent` và `_select_preview_item` cho thấy bản gốc chọn video, ảnh và chữ trong khung, xác định đối tượng theo thứ tự layer, rồi cuộn timeline tới đối tượng. Clone cũ chỉ thử chọn chữ ở chế độ thông thường, còn video và ảnh chỉ nhận nhấp trong tab Cắt khung.

Clone đã dùng chung phép xác định đối tượng cho cả trình phát. Nhấp vào phần video ngoài banner chọn đúng clip và đưa layer vào tầm nhìn. Nhấp vào chữ vẫn chọn lớp chữ, nhấp đúp mở sửa chữ. Kéo trên hình để đổi vị trí, kéo góc để cắt và layer khóa vẫn cho chọn nhưng chặn chỉnh. Bài thử Qt qua cho nhấp, kéo, hoàn tác, khóa, lộ layer trên timeline và hồi quy cắt khung rồi xuất MP4. [Ảnh chọn clip từ trình phát](Minh-chung-Edit-Video/Clone-chon-video-tu-trinh-phat.png).

Hàng Kho và Kho manga được thu gọn, Giao diện và AI MCP chuyển lên hàng tiêu đề. Hàng thao tác bên phải giữ Tài nguyên, Thiết lập chung, trạng thái cục bộ. Clone không có số dư dịch vụ của bản gốc.

## Cập nhật bố cục Biến đổi video · EditVideoTransformLayout

Đối chiếu hai ảnh người dùng gửi ngày 13/12/2026. Khi Biến đổi tắt, bản gốc đặt tiêu đề, mô tả, công tắc và trạng thái sát đầu hộp. Clone cũ kéo giãn các dòng theo chiều cao và đưa trạng thái vào khung riêng. Bản mới neo tiêu đề và trạng thái lên trên, giữ nút Về mặc định bên trái và các nút Hủy, Áp dụng cho dự án theo thứ tự ở góc dưới phải. Khi bật, ba tab và bảng tóm tắt hiện cùng vị trí đầu hộp và chân hộp.

Kiểm thử Qt qua ở nhiều chiều cao, cả trạng thái bật/tắt, đổi bitrate và về mặc định. Hồi quy thiết lập xuất và xuất MP4 qua. [Ảnh clone khi tắt](Minh-chung-Edit-Video/Clone-Bien-doi-da-can-lai-tat.png) · [Ảnh clone khi bật](Minh-chung-Edit-Video/Clone-Bien-doi-da-can-lai-bat.png).

## Cập nhật ngày 13/12/2026 · EditVideoGroups

| Chức năng | Hành vi trong `r.exe` | Hành vi bản mới | Sai lệch đã sửa | Kết quả kiểm thử |
| --- | --- | --- | --- | --- |
| Nhóm, tách nhóm và chọn nhiều | `join_selected_items`, `unlink_selected_items`, `select_all_track_items`, `_move_item` và `_paint_joined_group` xác nhận Ctrl+nhấp, nối trên cùng layer không khóa, thanh nhóm và kéo theo khoảng cách ban đầu. | Có Ctrl+nhấp, Shift+A, Ctrl+J, Ctrl+Shift+J, thanh nhóm, menu và thao tác cả nhóm. | Bổ sung dữ liệu nhóm trong dự án, kéo, cắt, sao chép, dán, xóa, hoàn tác. | Bài thử Qt qua cho phím tắt, kéo từ khoảng trống trong nhóm, va chạm, sao chép với ID độc lập, cắt, khóa, từ chối nối lệch layer và lưu mở lại. Clone từ chối khi vị trí kéo bị chồng clip. |
| Màn Dự án | Hàng tìm, làm mới, Danh sách và Lưới hiển thị đầy đủ. | Hàng điều khiển có chiều cao và các cột riêng. Logo dùng ảnh PNG. | Sửa nút bị khuất, icon tiêu đề bị nhiễu và chiều rộng tên nút hệ thống. | Kiểm tra trên EXE thật, gồm cửa sổ thường và phóng to. |
| Biến đổi | Nút bật ở giữa. Bitrate và CRF có thanh kéo cùng ô số. | Có các điều khiển theo bố cục đó, giữ thiết lập riêng theo dự án. | Thêm thanh kéo và đồng bộ thông số khi nhập số. | Kiểm tra bật, thay bitrate, đặt lại và kiểm thử xuất. |
| Watermark | Tạo/Xóa, preview đặt vị trí, các tab Chữ, Màu và nền, Chuyển động. Phủ toàn dự án. | Có preview, các tab và layer Watermark phủ toàn dự án. | Mặc định chữ 34 px, độ hiện rõ 42%, thêm chữ nghiêng và sửa phạm vi khi thêm video. | Kiểm tra tạo từ giữa timeline, giữ vị trí bắt đầu 0, mở lại và tự kéo dài khi thêm video. Tab Xóa ở clone xử lý watermark chữ đã tạo trong dự án. |
| Che Sub | Khoanh vùng hoặc Xem kết quả, vùng che toàn dự án hoặc lấy mốc từ layer chữ. | Có hai chế độ xem, đặt lại và chọn phạm vi theo layer chữ. | Cấu hình che lưu theo dự án và áp dụng cho video thêm sau. | Kiểm tra pixel MP4 trước, trong, sau mốc phụ đề và lưu mở lại. |
| Âm thanh · Hiệu ứng | Có thẻ hiệu ứng, nhấp hoặc kéo vào clip có tiếng và lệnh gỡ hiệu ứng cuối. | Có 18 thẻ, kéo thả vào clip có tiếng, nghe thử và gỡ hiệu ứng cuối. | Thay danh sách chữ bằng thẻ banner. | Đã kiểm tra kéo thả, tạo WAV nghe thử và Hủy không lưu. Chưa đo đầu ra của từng hiệu ứng trên hai bản. |
| Hiệu ứng hình ảnh và banner Chuyển cảnh | Hình minh họa được nạp từ atlas hoặc các thư mục transition/motion. | Dùng atlas Hiệu ứng và các ảnh banner đóng gói riêng cho đủ 40 mẫu Giữa hai cảnh, 17 mẫu Vào/ra và 18 thẻ Âm thanh. | Thay banner minh họa chuyển cảnh cũ và căn lại thẻ. | Hồi quy preview, kéo thả và xuất MP4 qua. Đối chiếu tài nguyên cho thấy có banner cho mọi mẫu liệt kê. |

Không tải model và không xuất thêm bằng bản gốc trong lượt cập nhật này.

## Đối chứng bằng clip hai giây ngày 12/12/2026

Ngày 12/12/2026. Bản tham chiếu là cửa sổ Rinachi Studio v1.0.0.188 và bytecode trong `desktop/runtime/.engine/r.exe`. Bản mới là cấu hình `EditVideoAuditShort`. Tài liệu này ghi rõ kết quả từ lần kiểm thử trước, từ bytecode và từ lần kiểm thử hiện tại.

Đã kết thúc tiến trình Workspace gốc bị treo theo xác nhận của người dùng, mở lại bằng trình khởi chạy chính thức và tạo dự án thử riêng. Đã nhập cùng một clip 2 giây từ video mẫu trên hai bản. Đã mở cả tám tab, chọn clip và layer, khảo sát các menu và hộp thoại trong bảng. Trên gốc đã phát, lưu và mở lại thành công dự án chứa clip và Logo Orbit. Một lần xuất trên gốc trừ 2.000 Credit Flow, từ 476.000 xuống 474.000. Dự án mẫu cũ không được sửa.

**Phạm vi đã xác minh.** Giao diện gốc được quan sát trực tiếp ở kích thước cửa sổ 1390 × 800. Bài thử Qt của clone chạy ở 1200 × 716 trong vùng Edit Video, với cùng ngôn ngữ và cùng clip. Các ảnh minh chứng phản ánh những điều kiện này. Chưa đo kích thước và vị trí từng điều khiển ở cặp cửa sổ có DPI và kích thước vật lý đã xác nhận trùng nhau. Những phép thử từ lượt trước được ghi riêng.

## Kết quả xuất cùng clip và Logo Orbit

Cả hai file dùng MP4 Cân bằng, H.264 1920 × 1080 ở 30 fps, AAC stereo 44.100 Hz. Sau khi phát hiện khác biệt ở cặp đầu, clone đã đổi tần số mặc định của hộp xuất thường từ 48.000 Hz về 44.100 Hz. Bản gốc báo thời lượng container 2,023220 giây và bản mới 2,000000 giây. Đo ở 0,5, 1,0 và 1,5 giây cho sai khác RGB trung bình khoảng 1,48/255 toàn khung và 9,59/255 trong vùng logo trên cùng bên phải. Hai phép đo dựa trên khung MP4 đã giải mã.

Với âm thanh đã đưa về mono 48 kHz để đo, tương quan khi giữ nguyên mốc là −0,6413. Căn theo cực đại tương quan của đoạn giữa cho 0,99994 ở độ dịch −93 mẫu, khoảng 1,94 ms. Clip mẫu có tín hiệu tuần hoàn, nên độ dịch này chỉ mô tả điểm khớp của phép đo, chưa xác định độ trễ tiếng–hình. Chuỗi mã hóa và phần đuôi audio của hai tệp vẫn khác.

## Khung, thư viện và trình phát

| Chức năng | Hành vi trong `r.exe` | Hành vi bản mới | Sai lệch đã sửa | Kết quả kiểm thử |
| --- | --- | --- | --- | --- |
| Khung chung · trống, đã nhập, đã chọn | Ảnh gốc trước đây cho thấy sidebar chính, thư viện, trình phát, Chi tiết và timeline. `editor_shell` có vách chia các vùng. | Edit Video nằm trong cửa sổ chính. Các vùng tự đổi theo chiều rộng và có thể kéo vách. | Đổi ba cột cố định sang vách chia kéo được. Ưu tiên chiều rộng trình phát. | Lượt này đã thử trạng thái trống, có hai clip và chọn clip bằng Qt. Chưa đo pixel cùng DPI trên hai bản. |
| Media · nhập và danh sách | Hộp chọn Từ ổ đĩa hoặc Từ kho. Nhập tệp tạo thẻ trong thư viện và để timeline trống. | Có hộp chọn nguồn. Từ kho mở thư mục Kho đã cấu hình cho clone. | Tách đăng ký media và tạo clip timeline. Giữ kích thước canvas đã chọn. | Đã thử nhập từ ổ đĩa trên gốc, nhập tệp trùng, lưu và mở lại thư viện trên clone. Chưa đối chứng bộ chọn Từ kho. |
| Media · kéo thả, xóa khỏi kho | Nhấp đúp đã đưa video từ thư viện tới layer. | Có nhấp đúp, nút đưa vào layer và thả trực tiếp vào timeline. | Thêm kéo thả media và tách xóa thẻ khỏi xóa clip. | Đã thử sự kiện thả Qt trên clone. Chưa đối chứng thao tác xóa và kéo thả với toàn bộ loại media. |
| Văn bản · tự do, thẻ, sửa | Đã mở trực tiếp ở lượt trước. Kho `title_templates` ghi 10 mẫu. | Chữ tự do, 10 thẻ, sửa tại trình phát và trên Chi tiết. | Khung Chi tiết co giãn theo chiều rộng. | Hồi quy 10 thẻ qua. Lượt trước đã thử thả, sửa, lưu và MP4. Chưa kiểm lại chữ, icon và thứ tự từng thẻ cùng DPI. |
| Văn bản · Nâng cao và tay nắm | Lượt trước đã xem độ mờ, kích thước, xoay, vị trí, viền và phát sáng. | Thêm điều chỉnh nét chữ, khoảng cách dòng, kéo thân và bốn góc, hỗ trợ Ctrl. | Không có sửa riêng trong lượt này. | Lượt trước thử khóa, lưu và keyframe. Preview–MP4 clone sai số RGB 1,49/255 ở đầu và 1,34/255 tại giây 1. Chưa có phép đo gốc–clone cho chữ. |
| Phụ đề · SRT | Chức năng nhập và xuất xuất hiện trong luồng đã khảo sát. | Nhập và xuất SRT với mốc thời gian. | Không có sửa riêng trong lượt này. | Hồi quy SRT qua. Chưa đối chứng lại hộp thoại và dữ liệu từng dòng trên bản gốc. |
| Phụ đề · xuất layer lồng tiếng MP3 | Đã xuất trực tiếp trên gốc ở lượt trước, giữ khoảng lặng và vị trí trên timeline. | Chọn layer có tiếng, xuất hoặc hủy. | Không có sửa riêng trong lượt này. | Lượt trước so MP3 hai bản dài 6 giây, stereo 44,1 kHz, 192 kbps, tương quan 1,0000 và lệch 0 mẫu. |
| Phụ đề · tạo tự động và dịch | Đã xác định các nguồn âm thanh, layer chữ và nguồn dịch. | Có đầu ra timeline hoặc SRT. Chọn từng clip trong một layer còn thiếu. | Không có sửa riêng trong lượt này. | Lượt trước thử Whisper đã cài và Gemini API mô phỏng. Chưa đối chứng Gemini Web, ChatGPT Web và chọn từng clip. |
| Cắt khung · thư viện và tay nắm | Lượt trước đã kéo góc trên gốc, có mẫu tỷ lệ 1:1, 9:16, 16:9. | Có điều chỉnh bốn cạnh, góc kéo, Ctrl và khóa layer. | Không có sửa riêng trong lượt này. | Kiểm thử lại clone qua cho kéo, căn theo góc, Ctrl, khóa, undo, lưu và MP4. Chưa so viền kéo từng pixel. |
| Âm thanh · Sóng nhạc | Lượt trước đã mở danh mục, chọn nguồn và Chi tiết. `waveform_presets` ghi 13 mẫu. | Có 13 mẫu, nhấp và kéo thả, liên kết hoặc ngắt nguồn, chỉnh màu và hình dạng. | Không có sửa riêng trong lượt này. | Kiểm thử lại qua cho 13 mẫu, preview phản hồi âm, mute, lưu mở lại và MP4. Sai số preview–MP4 ở 0,625 s và 1,250 s là 0,197 và 0,335/255 trên clone. |
| Âm thanh · hiệu ứng và âm lượng | Hành vi đã khảo sát qua UI và chuỗi lọc audio. | Có hiệu ứng âm thanh, gain clip và layer, fade. | Thêm mục fade vào menu clip. | Hồi quy 18 hiệu ứng, preview audio và gain trong MP4 qua. Chưa mở lại từng tham số gốc. |
| Chuyển cảnh · giữa hai clip | Lượt trước đã mở Iris In, Tinh chỉnh, đặt lại và khối nối. Danh mục được lấy từ `effects_engine`. | 40 mẫu, kéo vào điểm nối, chỉnh thời lượng, hủy và gỡ. | Menu chuột phải ưu tiên khối chuyển cảnh trước menu clip. | Hồi quy kéo thả, thời lượng, hủy, lưu mở lại, xem trước và H.264/AAC qua. Chưa so kết quả từng mẫu đối với gốc. |
| Chuyển cảnh · Vào / ra | Danh mục bytecode có 17 mẫu cho đối tượng. | Đủ 17 thẻ với thả vào mép clip. | Không có sửa riêng trong lượt này. | Hồi quy thả và render qua. Chưa chạy đủ 17 mẫu trên hai bản. |
| Hiệu ứng | `editor_shell` ghi 4 thẻ Ánh sáng & nét và 2 thẻ Chất liệu. | Có 6 thẻ và hộp tinh chỉnh trực tiếp. | Menu clip mở trực tiếp tinh chỉnh hiệu ứng đã áp dụng. | Hồi quy qua cho nhấp, kéo, tinh chỉnh, hủy, áp dụng và gỡ. Chưa mở và xuất từng hiệu ứng trên gốc lượt này. |
| Bộ lọc màu | Bytecode ghi nhóm Bộ lọc clip và Toàn dự án. | Có 12 bộ lọc clip, 5 mẫu toàn dự án và ba thanh hiệu chỉnh màu. | Không có sửa riêng trong lượt này. | Hồi quy lưu, mở lại và MP4 qua. Sai số preview–MP4 clone là 0,443/255 tại 0,5 giây trong clip thử. Chưa đối chứng từng bộ lọc với gốc. |
| Trình phát · phát, dừng, tua, đầu/cuối và Chi tiết | Ảnh gốc trước đây ghi hàng vận chuyển và nút ẩn bảng. | Có phát, tạm dừng, tua, đầu/cuối, ±10 giây, bật tắt Chi tiết. | Cân lại hàng công cụ theo chiều rộng vùng xem. | Kiểm thử đoạn mẫu và hồi quy preview clone qua. Chưa chạy cùng clip trên hai app trong lượt này. |
| Vừa khung | Hành vi đã truy từ bytecode. Chọn ảnh hoặc video để căn giữa và phủ canvas. | Hành vi tương ứng, kể cả clip đã cắt. | Không có sửa riêng trong lượt này. | Hồi quy vừa khung, hoàn tác, lưu và MP4 qua. Chưa đo vị trí trên preview của hai app cùng mốc. |
| Logo | Orbit, Bloom, Prism, Aura, Maison, Frame và Logo riêng. Có tên, dòng phụ, font, kích thước, độ rõ, màu nhấn và đặt vị trí trên preview. | Có sáu mẫu vector và các điều khiển tương ứng. Logo là lớp chữ có thể chỉnh. | Thêm hộp Logo toàn dự án và bộ vẽ dùng chung cho preview và xuất. | Đã xem danh sách gốc, áp dụng Orbit, lưu mở lại hai bản và so hai MP4. Kiểm thử preview sáu mẫu trên clone. Chưa xuất so từng mẫu. |
| Biến đổi video | Lượt trước đã xuất 12 tổ hợp trên gốc, khảo sát codec, bitrate, chất lượng, màu, âm và metadata. | Có các thiết lập đã triển khai từ đối chiếu trước. | Không có sửa riêng trong lượt này. | 12 cặp MP4 cũ cùng có 180 khung. Sai số RGB trung bình 2,080–2,475/255. Xem phép đo âm thanh bên dưới. |
| Watermark | Công cụ riêng có trên trình phát gốc. | Chỉnh và hiển thị chữ watermark trong preview và MP4. | Không có sửa riêng trong lượt này. | Kiểm thử pixel clone ở lượt trước. Chưa so trực tiếp mọi bố cục watermark. |
| Che Sub | Các chế độ được khảo sát qua `r.exe` và phép đo preset. | Có 7 chế độ che, gồm Tái tạo nền. | Không có sửa riêng trong lượt này. | Đã thử 7 chế độ trên clone ở lượt trước. Kết quả gốc–clone chỉ có dự án mẫu và thiết lập đã xuất. |

## Timeline, bảng Chi tiết và xuất

| Chức năng | Hành vi trong `r.exe` | Hành vi bản mới | Sai lệch đã sửa | Kết quả kiểm thử |
| --- | --- | --- | --- | --- |
| Thước timeline · Bắt dính, Zoom, Toàn bộ | Ảnh gốc có thước, thanh zoom và nút Toàn bộ. | Có điều khiển tương ứng. | Giữ timeline ở vùng riêng khi đổi chiều rộng. | Hồi quy bắt dính qua. Chưa đo từng mức zoom và hành vi căn tại đầu phát trên gốc. |
| Thanh timeline · sao chép, cắt, dán, tách, nhân bản, xóa | Các thao tác có trên thanh và trong menu clip. | Có toolbar và phím xử lý clip. | Thêm đường thao tác từ menu chuột phải, khóa layer chặn sửa. | Hồi quy sao chép, cắt, dán, nhân bản và xác minh lệnh tách bị khóa qua. |
| Menu clip · đầu/cuối, độ dài và cắt mép | Bytecode `_timeline_menu` có các thao tác theo clip và đầu phát. | Đến đầu/cuối, nhập độ dài, xén hai đầu, giới hạn theo nguồn và clip kế tiếp. | Bổ sung menu clip, hộp độ dài và phím xén. | Qt mở menu thật và thử nhập còn 1,5 giây, giữ clip sau. Chưa thử mọi tổ hợp mép và tốc độ trên gốc. |
| Menu clip · xoay, chuyển layer, fade và hiệu ứng | Các nhóm thao tác hiện trong bytecode. | Xoay 90°, chuyển sang layer hợp lệ, fade và mở tinh chỉnh đang áp dụng. | Thêm các mục vào menu clip. | Đã thử xoay, hoàn tác, fade 250 ms và lưu mở lại trong clone. Chưa chạy lại chuyển layer qua menu trên gốc. |
| Menu clip · xóa khép khoảng | Có trong bytecode menu và xử lý timeline. | Dịch các clip sau trong cùng layer, giữ khoảng cách giữa chúng và chặn đè lên clip trước. | Bổ sung lệnh vào menu và Shift+Delete. | Bài thử clone rút 1,5 giây và dịch clip kế từ 2,2 giây về 0,7 giây. Chưa đối chứng quy tắc ở gốc với nhiều khe hở hoặc điểm nối. |
| Menu clip · Tách nền, tắt tiếng và thư mục nguồn | Đã mở Tách nền theo màu, mặc định xanh lá, ngưỡng 0,20 và mềm viền 0,08. Menu có Tắt tiếng và Mở thư mục nguồn. | Có cả ba mục, key màu dùng chung cho preview và render, mute lưu theo clip. | Thêm hộp tách nền, tắt tiếng riêng cho clip và mở thư mục theo đường dẫn media. | Clone đã thử áp dụng mask, xác nhận pixel nền mất alpha, lưu mở lại và lưu mute. Chưa so kết xuất Tách nền trên cả hai bản. |
| Menu clip · nhóm và bỏ nhóm | Bytecode và Help gốc có lệnh nối và bỏ nối các đối tượng cùng layer. | Chưa có nhóm nhiều clip. | Chưa sửa. | Chưa đối chứng thao tác trên nhóm nhiều clip. |
| Menu layer và thứ tự | Bytecode `_track_menu` có lệnh theo layer. Ảnh gốc có khóa, hiện/ẩn, âm và đổi thứ tự. | Có đổi tên, khóa, ẩn, tắt tiếng, nhân đôi, dán, thêm, xóa. Chọn tất cả trong layer còn thiếu. | Bổ sung menu riêng theo đầu hàng timeline và nhân đôi layer. | Qt mở menu thật, đổi tên, khóa, nhân đôi và hoàn tác thành công. Hồi quy gain và hiển thị qua. |
| Chi tiết / Layer | Ảnh gốc ghi tên, khóa, ẩn, âm, gain %, thứ tự và xóa. | Có các điều khiển tương ứng. | Đặt trong khung có thể co giãn. | Lượt trước thử 125%, từ chối 250%, đổi thứ tự, xóa, hoàn tác và lưu. Chưa so icon, chữ và căn lề cùng DPI. |
| Chi tiết / Clip | Ảnh gốc ghi loại clip, tệp, tốc độ, âm lượng, độ mờ, kích thước, xoay và vị trí. | Bảng thay đổi theo loại clip, dùng chung dữ liệu với preview/export. | Vách chia cho phép nới rộng để chỉnh. | Hồi quy tốc độ, âm lượng, clip inspector và xuất qua. Chưa mở từng bảng theo loại clip trên gốc lượt này. |
| Thu âm, tách âm, lồng tiếng | Công cụ trên toolbar. Tệp tham chiếu mẫu có tiếng gốc, thu âm và lồng tiếng. | Thu âm, tách âm và lồng tiếng sang layer. | Thêm mục tách âm trong menu clip có tiếng. | Hồi quy tách âm qua. Sáu phép đo dạng sóng giữa hai bản có trong báo cáo lượt trước. Chưa thu thật qua micro trong cả hai bản lượt này. |
| Keyframe cơ bản và Bézier | Menu Đặt nhanh keyframe ghi sáu thuộc tính, cùng lệnh đến keyframe trước hoặc sau. | Có trình chỉnh keyframe, Bézier và menu đặt nhanh tương ứng. | Thêm đặt điểm từ giá trị tại đầu phát và nhảy giữa các điểm. | Đã thử tạo điểm ở 0,5 giây và tìm điểm kế tiếp trên clone. Chưa đối chứng đường cong và nhóm phím trên hai app. |
| Review phim | Nút có trên toolbar gốc. | Nút mở các bước viết lời, tạo giọng và dựng layer. | Không có sửa riêng trong lượt này. | Chưa đối chứng trực tiếp đầu ra Gemini và CapCut của hai bản trong lượt này. |
| Tùy chỉnh khung | Hộp tỷ lệ và kích thước có trên gốc. | Có preset, kích thước nhập riêng và hoàn tác. | Giữ công cụ ở thanh phía trên trình phát. | Hồi quy mở hộp, kiểm tra chiều chẵn và hoàn tác qua. |
| Lưu, mở lại, hoàn tác và làm lại | Dự án gốc lưu theo định dạng riêng. Ảnh ghi nút Lưu và trạng thái tự động lưu. | Dùng tệp dự án của clone, có undo/redo. | Dữ liệu clip/layer được cập nhật qua cùng model. | Lượt này mở lại dự án có hai clip, giữ độ dài, vị trí và fade. Chưa so lịch kích hoạt tự lưu cùng thời gian trên bản gốc. |
| Help | Cẩm nang cuộn được, bảng phím tắt ở đầu. | Có cẩm nang cuộn, bảng phím tắt và nhóm hướng dẫn. | Thêm bảng phím và phím nhập, văn bản, phát, tua, đầu/cuối. | Đã mở cẩm nang gốc. Chưa đối chứng toàn bộ nội dung và nhóm phím. |
| Xuất video · thiết lập và tiến độ | Hộp định dạng, tên, nơi lưu, độ phân giải, FPS, chất lượng. Tiến độ có Chuẩn bị, Kết xuất, Hoàn tất, nhật ký, hủy và mở vị trí tệp. | Có các nhóm tiến độ và nhật ký bám theo xuất thật, hủy và mở vị trí tệp. | Thêm hộp tiến độ, kiểm tra hủy trong vòng dựng frame và trước khi công bố tệp, căn mặc định âm thanh 44,1 kHz. | Đã xuất cặp MP4 mới. Clone đã thử hủy và kiểm tra không có tệp đích. Nội dung nhật ký và thời điểm hủy khi FFmpeg đang đóng gói còn khác. |

## Bằng chứng

- [Cặp MP4, bản gốc](Minh-chung-Edit-Video/Goc-2s-Orbit.mp4) và [bản mới](Minh-chung-Edit-Video/Clone-2s-Orbit.mp4). [Số liệu đo](Minh-chung-Edit-Video/Doi-chung-2s-thong-so.json).
- [Hộp Logo gốc](Minh-chung-Edit-Video/Goc-2s-logo.png) và [hộp clone](Minh-chung-Edit-Video/Clone-2s-logo.png).
- [Menu video gốc](Minh-chung-Edit-Video/Goc-2s-menu-clip.png), [Tách nền gốc](Minh-chung-Edit-Video/Goc-2s-tach-nen.png), [Tách nền clone](Minh-chung-Edit-Video/Clone-2s-tach-nen.png), [tiến độ gốc 100%](Minh-chung-Edit-Video/Goc-2s-tien-do-xong.png).
- [Bản gốc sau khi mở lại dự án thử](Minh-chung-Edit-Video/Goc-2s-mo-lai.png). Các ảnh `Goc-2s-*` còn lại ghi các tab và từng hộp thoại đã mở.
- [EXE clone sau khi mở lại dự án thử](Minh-chung-Edit-Video/Clone-2s-exe-mo-lai.png) và [ảnh xác nhận xuất 100%](Minh-chung-Edit-Video/Clone-2s-tien-do-xong.png). Ảnh tiến độ được chụp khi kiểm tra luồng chức năng, trước lượt chỉnh kiểu hiển thị cuối.
- [Ảnh Edit Video gốc từ lần đối chiếu trước](Minh-chung-Edit-Video/Giao-dien-Edit-Video-Rinachi.png)
- [Ảnh clone chưa nhập video](Minh-chung-Edit-Video/Clone-chua-co-video.png)
- [Ảnh clone đã chọn clip](Minh-chung-Edit-Video/Clone-da-chon-clip.png)
- [MP4 xuất từ timeline của clone](Minh-chung-Edit-Video/Clone-timeline-doi-chung.mp4)
- [Đối chiếu 12 tổ hợp Biến đổi giữa hai bản](Rinachi-Bao-cao-Doi-chieu-Bien-doi.md)
- [Đo lại sáu mẫu âm thanh sau khi chỉnh](Rinachi-Doi-chieu-Edit-Video.md) ghi tương quan 0,9998314–1,0000000 và lệch 0 mẫu trên dự án đối chiếu.
- [Chỉ mục 85 mô-đun](Rinachi-Edit-Video-85-Modules.md). Gói disassembly riêng mang tên `Rinachi-Edit-Video-Bytecode.zip`.

## Điều kiện kiểm thử bản độc lập

Đã giải nén gói sang thư mục riêng với cấu hình mới, chạy kiểm tra chính EXE và chạy lại kiểm thử timeline bằng các mô-đun Qt đã đóng gói. Đã mở dự án bằng EXE trên desktop và xác nhận hộp tiến độ báo 100%, có tệp MP4 đầu ra. Các ca thử dùng Python 3.14, PySide6, NumPy và FFmpeg/ffprobe đã cài ngoài thư mục Rinachi gốc. Gói gồm mã editor và tài nguyên của clone. Không tải model.

Bài thử thực hiện trên Windows hiện tại, nơi Rinachi gốc vẫn được cài. Chưa xác minh trên máy sạch hoặc máy ảo Windows đã gỡ bản gốc.

## Hàng công cụ Media và Thu âm vào timeline

| Chức năng | Bản tham chiếu | Thay đổi trong clone | Kiểm thử |
|---|---|---|---|
| Hàng lọc Media | Nút thêm có biểu tượng dấu cộng, mở menu với năm cách đưa phương tiện vào layer | Bỏ mũi tên chồng lên dấu cộng, thêm kính lúp và căn chiều cao các ô điều khiển | Bấm dấu cộng thực sự mở menu. Cả năm thao tác, bộ lọc, hoàn tác và trạng thái layer khóa đã qua kiểm thử |
| Thu âm WAV | Chọn micro và nơi lưu, có dạng sóng, đồng hồ và mức âm. Thêm WAV tại đầu phát, dùng layer ngay bên cạnh khi layer đã khóa hoặc có nội dung chồng lên | Dựng lại bố cục, ghi nhớ nơi lưu trong cấu hình clone, xử lý bốn định dạng đầu vào của Qt và lưu WAV mono 16-bit | Dữ liệu PCM mẫu đi qua hộp thoại, kiểm tra WAV và mức âm, hủy, bản ghi quá ngắn, vị trí clip, layer khóa và chồng clip, lưu và mở lại dự án, xuất MP4 có tiếng |

Giao diện gốc được đối chiếu theo ảnh của người dùng. Vị trí clip và định dạng WAV được đối chiếu theo bytecode. Bài kiểm thử đưa tín hiệu mẫu vào luồng ghi của Qt. Chưa thu qua micro thật. Không tải model.

- [Hàng lọc Media](Minh-chung-Edit-Video/clone-media-bo-loc.png)
- [Hộp thoại Thu âm](Minh-chung-Edit-Video/clone-thu-am-hop-thoai.png)
- [Đồng hồ, dạng sóng và mức âm với tín hiệu mẫu](Minh-chung-Edit-Video/clone-thu-am-tin-hieu-mau.png)

## Tự động lưu và thanh công cụ Edit Video

| Chức năng | Bản tham chiếu | Thay đổi trong clone | Kiểm thử |
|---|---|---|---|
| Tự động lưu | Bytecode ghi dự án có thay đổi mỗi 30 giây và hiển thị trạng thái lưu | Dùng cùng chu kỳ. Khi chọn Quay về hoặc đóng trình biên tập, lưu thay đổi còn chờ ngay. Giữ trạng thái chưa lưu và thử lại nếu ghi tệp thất bại | Kiểm tra lưu theo tín hiệu hẹn giờ, đọc lại clip và layer, hoãn khi có hộp thoại, duy trì bản đã lưu khi lỗi ghi, thử lại, lưu tay và lưu khi bấm Quay về |
| Quay về | Nút có mũi tên ở đầu thanh Edit Video | Căn lại biểu tượng, khoảng đệm và dùng nền xanh đậm với góc bo | Bấm nút đóng trình biên tập và lưu thay đổi cuối. Khi giả lập lỗi lưu, chọn Hủy giữ trình biên tập mở |
| Thêm layer trên Timeline | Nút đầu tiên dùng biểu tượng hai ô chồng nhau | Đăng ký lại biểu tượng và thêm hình vẽ dự phòng | Kiểm tra biểu tượng có nét vẽ và nút tạo layer đúng |

- [Quay về và trạng thái Tự động lưu](Minh-chung-Edit-Video/clone-quay-ve-tu-dong-luu.png)
- [Biểu tượng Thêm layer trên Timeline](Minh-chung-Edit-Video/clone-timeline-icon-them-layer.png)

## Thứ tự layer và nhấp đúp để đổi tên

- Bytecode cho thấy danh sách đi theo thứ tự xếp lớp, không sắp theo tên. Layer trống mới nằm cuối. Tên mặc định lấy số nhỏ nhất chưa dùng trong dãy `Layer 1`, `Layer 2`, … nên có thể có khoảng trống sau khi xóa hoặc đổi tên. Logo và Watermark mới được đưa lên đầu.
- Khi tách âm hoặc nhân đôi layer, kết quả xuất hiện ngay dưới layer nguồn. Bản thu có layer dự phòng cũng được đặt ngay dưới layer đích nếu layer đó bị khóa hoặc đang có clip chồng lên đoạn thu. Thứ tự thủ công bằng Đưa lên và Đưa xuống được lưu trong dự án.
- Nhấp đúp vào tiêu đề một layer mở hộp Đổi tên có sẵn tên hiện tại. Giới hạn tên từ hộp thoại là 40 ký tự. Clone vẫn yêu cầu mở khóa layer trước khi đổi tên.
- Đã thử tách âm hai lần, tạo Logo, kiểm tra hàng nhận thao tác chuột, đổi tên và hủy, hoàn tác và làm lại, nhân đôi liên tiếp, đổi thứ tự, mở lại dự án và xuất MP4. Dự án cũ giữ nguyên thứ tự và tên đã lưu. [Ảnh timeline](Minh-chung-Edit-Video/clone-thu-tu-layer.png)
