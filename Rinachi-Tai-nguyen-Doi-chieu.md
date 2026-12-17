# Đối chiếu Trung tâm tài nguyên

Đã tách và đọc bytecode Python 3.12 của sáu mô-đun liên quan từ `r.exe` trong thư mục cài đặt phiên bản `7cf08dfd7b83e5f5`. Không chạy các mô-đun đã tách. Chỉ mục nội bộ của lượt này nằm tại `work/rinachi-resources-bytecode/index.json`. Danh mục trong kho PYZ có 2.364 mục, gồm cả thư viện phụ thuộc.

| Phần | Bản gốc | Bản clone hiện tại |
|---|---|---|
| Danh mục | Tài nguyên cần thiết, Dịch truyện, Nhận dạng giọng nói và phụ đề, Giọng đọc ngoại tuyến, Nhận dạng chữ trong ảnh, Thư viện cần thiết | Có sáu nhóm. RapidOCR có nhóm riêng và Silero VAD nằm trong nhóm nhận dạng tiếng. |
| Gói cần thiết | Whisper Small, M2M100, VieNeu TTS và RapidOCR | Bổ sung ba bộ cài và chỉ đưa các gói còn thiếu vào lượt tải. |
| Tải và kiểm tra | Chọn một hoặc nhiều gói, kiểm tra lại, dừng tải và hiển thị trạng thái | Whisper Base, Small, Medium và Piper giữ nguồn hiện có. Bổ sung Chatterbox, Kokoro, Manga CPU, nhận diện vùng chữ, OCR 48px và LaMa. Tải vào thư mục tạm, đối chiếu mã băm, kiểm tra tệp bắt buộc rồi mới công bố kết quả cài. |
| Gỡ cài đặt | Gỡ model từ thẻ tài nguyên | Có nút gỡ trên thẻ gói do clone cài. Sau khi xác nhận, chỉ xóa những tệp thuộc gói, giữ tệp khác. |
| Tác vụ đang chờ | Hiển thị gói cần cài và tiếp tục khi cài xong | Nối vào STT, TTS, Tự tạo phụ đề, RapidOCR và Auto chạy thủ công. Hủy hoặc cài lỗi sẽ không bắt đầu tác vụ. Auto kiểm tra theo cổng đầu vào, ví dụ Review phim có SRT thì không yêu cầu Whisper vì riêng Review. |

Đã kiểm thử bằng máy chủ loopback và gói tệp giả. Kiểm tra lỗi mã băm, thử lại, tiếp tục đúng một lần, hủy, gỡ tệp do clone cài và giữ tệp riêng. Bài thử Python kiểm tra giải nén, từ chối đường dẫn vượt khỏi thư mục đích và liên kết trong gói, chuẩn bị Manga, định dạng lời gọi CT2 và RapidOCR. Dữ liệu thử được dọn sau khi chạy.

Chưa tải model thật. Vì vậy chưa xác minh đầu ra suy luận của từng model, quá trình tải các thư viện CPU của Manga trên máy sạch, hoặc xử lý ảnh hoàn chỉnh bằng Manga CPU. TTS mới và RapidOCR vẫn cần thư viện Python tương ứng trong môi trường của clone. Thiết lập chung chưa sửa.

Nguồn được đối chiếu với bytecode gồm [M2M100 CT2](https://huggingface.co/auralmira/m2m100-418M-ct2-int8), [VieNeu Turbo](https://huggingface.co/pnnbao-ump/VieNeu-TTS-v3-Turbo/tree/main), [Chatterbox](https://huggingface.co/ResembleAI/chatterbox/tree/main), [danh mục RapidOCR](https://github.com/RapidAI/RapidOCR/blob/main/python/rapidocr/default_models.yaml), [Kokoro cho sherpa-onnx](https://k2-fsa.github.io/sherpa/onnx/tts/pretrained_models/kokoro.html) và [bản phát hành model Manga](https://github.com/zyddnys/manga-image-translator/releases/tag/beta-0.3).

## Kiểm thử cài thật Manga CPU và Python cục bộ

Lượt này dùng các thư mục tài nguyên trống trên Windows hiện tại. Bộ cài xác minh mã băm của gói nguồn và model. Python 3.12.10 nhúng được kiểm tra tách riêng bằng import SQLite và SSL. Lượt thử chỉ dùng dữ liệu trong thư mục thử và các nguồn công khai.

Đã sửa cài ANTLR 4.9.3 theo dạng wheel được tạo từ gói nguồn đã kiểm tra mã băm. Tạo wheel bằng môi trường Python của clone trước khi cài các thư viện vào Python nhúng. Windows giới hạn độ dài đường dẫn cho tệp pip trung gian nên bộ cài dùng thư mục tạm ngắn và dọn sau khi hoàn tất hoặc lỗi. [ANTLR 4.9.3](https://pypi.org/project/antlr4-python3-runtime/4.9.3/) · [Python 3.12.10](https://www.python.org/downloads/release/python-31210/)

Bộ chạy Manga CPU cài và kiểm tra thành công với PyTorch `2.6.0+cpu`, torchvision `0.21.0+cpu` và OpenCV `4.11.0`. Hai gói thử là model phát hiện vùng chữ và OCR 48px. EXE chạy qua cùng hàm đọc ảnh được nối vào tùy chọn **Dịch truyện → Manga CPU · OCR 48px**. Kết quả khớp hai dòng trên ảnh mẫu, `HELLO MANGA` và `CPU OCR TEST`. [Ảnh mẫu](Manga-CPU-OCR-anh-mau.png) · [Văn bản do EXE trả về](Manga-CPU-OCR-ket-qua.txt)

Đã xóa và xác nhận cả ba thư mục tài nguyên thử không còn tồn tại. Thư mục chạy Manga chính chứa 2.170.934.635 byte trước khi dọn. Báo cáo, ảnh đầu vào và văn bản kết quả được giữ để đối chiếu.

Bài thử dùng đầu vào dòng lệnh của EXE để gọi cùng đường xử lý với giao diện. Windows hiện tại có sẵn Python của clone để khởi tạo bộ cài. Chưa thử trên máy Windows mới hoàn toàn, chưa chạy LaMa hoặc dịch cả trang trong lượt này. Thiết lập chung chưa sửa.

## LaMa xóa chữ và dịch cả trang Manga

Đã thêm **Xóa chữ LaMa** và **Dịch cả trang** vào dự án Dịch truyện. Luồng xử lý dùng bộ phát hiện vùng chữ, OCR 48px, LaMa MPE và M2M100 CT2 INT8. CTranslate2 4.6.0 cần `pkg_resources` khi dùng môi trường Python nhúng, nên bộ cài Manga CPU đã bổ sung setuptools 78.1.0. [Model LaMa MPE](https://github.com/zyddnys/manga-image-translator/releases/tag/beta-0.3) · [M2M100 CT2 INT8](https://huggingface.co/auralmira/m2m100-418M-ct2-int8)

| Hạng mục | Kết quả trên trang mẫu 1.100 × 740 |
|---|---|
| OCR | Nhận đúng cả hai câu tiếng Anh |
| LaMa | Viền nét mực còn sót ở lượt đầu đã được xử lý bằng mặt nạ rộng hơn và hiệu chỉnh màu cho nền phẳng. Sau khi chạy lại, cả hai vùng chữ còn 0 điểm ảnh tối ở ngưỡng kiểm tra. |
| Bảo toàn ảnh | 726.008 điểm ảnh ngoài hai vùng chữ và vùng đệm giống từng điểm ảnh với ảnh đầu vào |
| Dịch | M2M100 trả “- Xin chào, anh thế nào?” và “Cảm ơn bạn vì sự giúp đỡ của bạn!”. EXE chèn đủ hai câu vào hai khung thoại và xuất PNG. |
| Dọn gói thử | Đã xóa thư mục thử gồm LaMa, M2M100, hai model OCR và bộ chạy Manga CPU. Tổng kích thước tệp trước khi dọn là 2.844.620.175 byte. |

Bài thử model thật dùng lệnh của EXE gọi chung hàm xử lý với hai nút trong Dịch truyện. Đã kiểm tra riêng bằng dữ liệu mẫu rằng hiệu chỉnh nền phẳng giữ nguyên kết quả LaMa trên nền không đồng nhất. Chưa kiểm thử trang thật có chữ dọc, chữ chồng lên hình hoặc nhiều ô thoại nối nhau. Thiết lập chung chưa sửa.

[Trang mẫu](Manga-trang-mau.png) · [Ảnh đã xóa chữ](Manga-trang-LaMa.png) · [Ảnh dịch hoàn chỉnh](Manga-trang-da-dich.png) · [Chi tiết kết quả](Manga-trang-ket-qua.json)
