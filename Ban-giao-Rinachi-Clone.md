# Bàn giao Rinachi Studio Clone

## Nơi đã chỉnh mã và nơi đã build

- **Thư mục Codex trực tiếp chỉnh mã trong chat cũ:** `C:\Users\MarshalDev\Documents\Codex\2026-12-08\a\work\Rinachi-Studio-Recovered`
- **Thư mục đã nhận các thay đổi và dùng để build EXE:** `C:\Users\MarshalDev\Desktop\kiem_tra_dich_nguoc\Rinachi Studio-clone-project`
- Đã kiểm tra hai thư mục có nội dung giống nhau cho toàn bộ tệp mã và tài nguyên hiện có trong `src`, `editor`, `assets` của bản Codex, bỏ qua cache Python. Hai bản `build.ps1` cũng giống nhau. Nếu tiếp tục trong thư mục Codex, dùng cùng một bản làm việc xuyên suốt rồi chép các thay đổi vào Desktop khi cần build tại đó.
- EXE Edit Video mới nhất nằm ở `bin\EditTextParity\Rinachi Studio-clone.exe` trong bản Desktop. Chạy build từ thư mục chứa mã cần build bằng PowerShell với `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Configuration EditTextParity`. Bản bàn giao mã nguồn nằm tại `C:\Users\MarshalDev\Desktop\vi`.
- Mã C# WinForms nằm trong `src`. Trình Edit Video Qt và các worker Python nằm trong `editor`. Ưu tiên đọc README, hướng dẫn và các tệp liên quan đến yêu cầu mới trước khi sửa.
- Thư mục bằng chứng và bản đóng gói: `C:\Users\MarshalDev\Documents\Codex\2026-12-08\a\outputs`. Gói mới nhất là `Rinachi-Edit-Text.zip`. Dùng gói này khi Codex mới ở máy khác hoặc không truy cập được Desktop. Nên giải nén vào thư mục riêng. Gói có mã nguồn, EXE, tài nguyên giao diện và một số thư viện nhỏ. Những chức năng cần môi trường Python, FFmpeg hay tài nguyên đã có trên máy vẫn cần các phụ thuộc tương ứng.

## Yêu cầu xuyên suốt

- Người dùng cho biết họ là chủ Rinachi Studio, đã mất mã nguồn gốc và còn bản cài để đối chiếu.
- Đối chiếu từng màn và từng thao tác với bản gốc, gồm cả giao diện, icon, cách căn chỉnh và logic. Ưu tiên Edit Video, Thiết lập chung, Tài nguyên, AI MCP, TTS/STT, Auto hoặc Phụ đề theo yêu cầu tiếp theo của người dùng.
- Không tải model về máy. Kiểm thử thao tác tải bằng mô phỏng khi cần. Dùng clip/audio thử nhỏ và model đã có sẵn nếu người dùng yêu cầu một phép thử cần model.
- Sau khi sửa, kiểm thử qua giao diện hoặc đường chạy thật liên quan và build EXE ngay trong project. Nêu rõ phần kiểm thử bằng dịch vụ thật, phần mô phỏng và phần còn thiếu.
- Dùng cấu hình API cục bộ của người dùng. Không sao chép khóa từ chat cũ vào project, file bàn giao hoặc log.

## Trạng thái gần nhất

### TTS và CapCut

- Màn TTS và Thiết lập chung có đủ 21 tên giọng tham chiếu theo bản gốc, gồm 19 tiếng Việt và 2 tiếng Anh. Các tệp chính là `src/UI/TtsCatalog.cs`, `src/UI/TextToSpeechStudio.cs`, `src/UI/TtsSettings.cs`, `src/Features/Voice/VoiceWorkbench.cs` và `editor/review_providers.py`.
- Bản gốc có hai chế độ. Kết nối trực tiếp của nó dùng yêu cầu có chữ ký tới máy chủ CapCut. Chế độ URL riêng dùng `GET /v2/speakers` và `POST /v2/synthesize`; clone đã hỗ trợ giao thức URL riêng này. Đã kiểm thử lấy danh sách, ánh xạ ID, phát WAV và xuất MP3 với máy chủ mô phỏng. Chưa xác minh được URL CapCut được cấp quyền cho clone để đọc văn bản trực tiếp.
- EXE `CapCutAudio` thêm luồng nhập audio CapCut, nghe và xuất trong màn TTS. Đã dùng giao diện EXE nhập WAV thật “Cô Gái Hoạt Ngôn” từ Rinachi gốc, phát xong và xuất `CapCut-xuat-tu-clone.wav`. Hai WAV cùng dài 2,88 giây và có dữ liệu PCM khớp toàn bộ. WAV này kiểm chứng luồng nhập/phát/xuất, chưa kiểm chứng clone tự gọi CapCut để tạo giọng mới.
- BytePlus Seed Speech có tiếng Việt. Đã so 21 tên và 6 ID đọc được từ gói cũ với danh mục công khai 1.0, 2.0, 3.0. Chưa xác minh được giọng trùng. Voice Library đầy đủ yêu cầu đăng nhập. Chưa tích hợp BytePlus và chưa gọi API thật. Nếu tiếp tục, cần mã giọng được BytePlus xác nhận hoặc bằng chứng ánh xạ giữa hai danh mục và khóa Seed Speech hợp lệ.
- Hai tài liệu chính thức: [CapCut Web](https://www.capcut.com/resource/natural-ai-voice-generators) và [BytePlus Seed Speech API](https://docs.byteplus.com/en/docs/byteplusvoice/seed-tts-3-0-http-streaming).

### Edit Video, Thiết lập và Auto

- Biến đổi video có các tab Xuất, Âm thanh và Hình ảnh, hỗ trợ codec H.264/H.265/VP9 theo định dạng, bitrate mục tiêu/CRF, thông số âm thanh, lật và chỉnh màu đầu ra, UUID và báo cáo SHA-256/MD5. Đóng gói nguyên bản dùng cho dự án có một clip nguyên vẹn. Đã mở và đối chiếu từng mẫu màu và âm thanh trên Rinachi v1.0.0.188. Clone lưu 7 mẫu màu, 6 mẫu âm thanh và lựa chọn Tùy chỉnh ở mỗi tab. Các hiệu ứng tiếng gốc áp dụng riêng cho clip video. Chuẩn hóa hai lượt áp dụng cho bản hòa âm cuối.
- Đã mở trực tiếp dự án mẫu trên Rinachi v1.0.0.188 và EXE clone. Đã thêm tay cắt hai mép clip, điều chỉnh nhãn timeline, thêm Media vào layer, bổ sung Fade vào/Fade ra và sửa bảng Chi tiết bị tràn ngang. Nút Biến đổi mở thiết lập xuất theo dự án với định dạng, độ phân giải, FPS và chất lượng. Xem `Rinachi-Theo-doi-doi-chieu.md` để theo dõi các thao tác còn thiếu trước khi đánh giá mục tiêu 95%.
- Lượt 12/12/2026 đã sửa hàng tìm kiếm và nút chuyển danh sách/lưới ở màn dự án. Thay đổi kích thước cửa sổ vẫn giữ lại thẻ dự án. Trong editor, các nút Vừa khung, Cắt khung, Logo và Biến đổi thu gọn thành menu khi vùng xem trước hẹp. Đã kiểm thử trực tiếp các control WinForms từ EXE, chạy editor Qt trên dự án đối chiếu và chạy lại các bài kiểm thử timeline, bảng chi tiết và xuất MP4. Chưa đối chiếu trực tiếp lượt này vì trình khởi chạy bản gốc chưa mở được cửa sổ.
- Project có mã dựng lại trình chỉnh sửa Qt, preview, timeline nhiều lớp, keyframe, văn bản, chuyển cảnh và xuất video. Có dự án đối chiếu **Edit Video – Đối chiếu Rinachi** trong danh sách gần đây của clone. Báo cáo và ảnh đối chiếu nằm trong `outputs`, tên bắt đầu bằng `Doi-chieu` hoặc `Giao-dien-Edit-Video`.
- Các phần Thiết lập chung, Tài nguyên, AI MCP, TTS, STT, Phụ đề và Auto đã có nhiều lượt triển khai. Xem mã hiện hành và các gói `Rinachi-Thiet-lap-*`, `Rinachi-TTS-*`, `Rinachi-AI-MCP.zip` để tìm bằng chứng từng lượt. Mức độ khớp toàn bộ với bản gốc vẫn cần kiểm tra theo từng chức năng.
- Các bản Auto trước đã làm sơ đồ kéo dây theo loại cổng, ngắt/chuyển dây, cấu hình node, lịch chạy, tiến độ và lịch sử. Bằng chứng cũ có các gói `Rinachi-Auto-*` và `Video-thu-Auto-Review-doi-SRT.mp4`. Luồng Auto Video + SRT → Review phim AI → MP4 với CapCut tạo giọng trực tiếp vẫn vướng phần kết nối CapCut nêu trên.

## Tiếp tục ở chat mới

Mở thư mục Codex đã chỉnh mã hoặc bản Desktop đã đồng bộ, đính kèm file Markdown này và giao chức năng tiếp theo. Chọn một thư mục làm bản làm việc cho lượt mới. Nếu cần kiểm tra lại trạng thái, hãy đọc mã hiện hành và chạy EXE mới nhất. Dùng bản gốc để đối chiếu màn hình và hành vi ở đúng chức năng được giao.

## Đối chiếu trực tiếp bản xuất

- Trên dự án Edit Video mẫu, đã thử xuất bằng bản gốc và clone ở MP4 H.264/AAC, 640 × 360, 30 FPS. Bản gốc có thể treo khi bật GPU. Bật xuất CPU riêng trong dự án để thực hiện đối chiếu.
- Clone đã bỏ dithering trong bộ lọc tối viền. Bảng Chi tiết / Layer dùng ô phần trăm toàn chiều ngang, căn đều các nút thao tác và giữ hỗ trợ lưu trạng thái layer.
- Đồng bộ thêm cách giảm nhiễu, nhiệt độ màu, ám màu và thứ tự các bộ lọc. Luồng âm thanh hòa âm ở 44.100 Hz trước khi xuất theo tần số lấy mẫu đã chọn. Xem `Rinachi-Bao-cao-Doi-chieu-Bien-doi.md` để biết chênh lệch đo được.

- Đã đối chiếu dạng sóng với sáu MP4 gốc đã có và phục hồi thứ tự phát, lấy mẫu, trộn và giới hạn đỉnh trong Edit Video. Nút khung hình nay mở tỷ lệ, kích thước và ô nhập tùy chỉnh. Hộp thoại Xuất video tách khỏi Biến đổi. Xem `Rinachi-Doi-chieu-Edit-Video.md` để biết trạng thái từng công cụ.

- Tab Phụ đề đã có Xuất lớp lồng tiếng ra MP3. Chức năng giữ vị trí layer trên timeline, xuất 44.100 Hz stereo 192 kbps và hỗ trợ hủy. Đã so trực tiếp với MP3 từ Rinachi gốc trên dự án mẫu.

- Văn bản có 10 thẻ mẫu đúng danh mục trong r.exe, chèn bằng click hoặc kéo vào timeline, sửa trực tiếp trong Chi tiết và trình phát, căn chữ và xuất MP4. Bộ đọc tĩnh 85 mô-đun nằm trong gói Rinachi-Edit-Video-Bytecode.zip tại outputs.

- Bản EditTextAdvanced bổ sung tay nắm chữ và đủ mục Nâng cao đã thấy ở v188. Chạy lại kiểm tra bằng work/check_text_advanced.py. Danh mục 85 mô-đun và bằng chứng hiện có nằm trong Rinachi-Edit-Video-85-Modules.md.


- Bản EditCropSubtitles bổ sung Cắt khung trực tiếp, Vừa khung theo clip và Phụ đề tự động. Bài thử gồm work/check_crop_player.py và work/check_auto_subtitles.py --whisper. Nhận dạng dùng model sẵn có trên máy. Còn phải đối chiếu từng mẫu Sóng nhạc, thao tác kéo chuyển cảnh, nhóm lọc toàn dự án và thiết kế Logo.

- EditMusicWaveform thêm 13 mẫu Sóng nhạc trong Âm thanh. Luồng thả hoặc nhấp mở hộp chọn clip có tiếng, căn sóng theo nguồn rồi cho đổi/ngắt nguồn trong Chi tiết. Bài thử preview và MP4 nằm ở work/check_music_waveform.py, kết quả và các phần chưa đối chiếu nằm trong Rinachi-Doi-chieu-Edit-Video.md.

- EditTransitions bổ sung 40 mẫu Giữa hai cảnh và 17 mẫu Vào / ra, kéo thả, hộp Tinh chỉnh và mở lại từ khối trên timeline. work/check_linked_transition.py kiểm tra giao diện, lưu dự án và xuất MP4.

- StandaloneIcons dùng thư mục dữ liệu và model của clone. Kho tải, Hongguo, STT, phụ đề tự động và Trung tâm tài nguyên dùng đường dẫn của clone hoặc thư mục người dùng đã chọn. Gói có 47 SVG Edit Video và 12 icon thanh trái/hệ thống lấy từ gói cài của chủ ứng dụng. Bản chạy Edit Video cần Python/PySide6/NumPy và FFmpeg/FFprobe trên máy.

- EditVisualEffects bố trí Hiệu ứng theo Ánh sáng & nét / Chất liệu và Bộ lọc màu theo Bộ lọc clip / Toàn dự án. Có 18 thẻ dùng atlas gốc và 5 màu toàn dự án. work/check_visual_catalog.py thử kéo thả, tinh chỉnh, lưu mở lại, preview tạm dừng và MP4.
