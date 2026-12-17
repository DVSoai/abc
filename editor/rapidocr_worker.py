from pathlib import Path
import sys


def read_image(image, directory):
    try:
        from rapidocr import RapidOCR
    except ImportError as error:
        raise RuntimeError("Python của Rinachi cần thư viện rapidocr và onnxruntime để nhận dạng ảnh.") from error
    engine = RapidOCR(params={
        "Det.model_path": str(directory / "PP-OCRv6_det_small.onnx"),
        "Cls.model_path": str(directory / "ch_ppocr_mobile_v2.0_cls_mobile.onnx"),
        "Rec.model_path": str(directory / "PP-OCRv6_rec_small.onnx"),
    })
    result = engine(str(image))
    return "\n".join(result.txts) if result.txts is not None else ""


if __name__ == "__main__":
    try:
        print(read_image(Path(sys.argv[1]), Path(sys.argv[2])))
    except Exception as error:
        sys.exit(str(error))
