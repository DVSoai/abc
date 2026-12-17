"""Translate subtitle cues or text using a local M2M100 checkpoint."""
import json
import os
from pathlib import Path
import sys


def translate(texts, directory, source, target):
    if source == target:
        return texts
    os.environ["HF_HUB_OFFLINE"] = "1"
    os.environ["TRANSFORMERS_OFFLINE"] = "1"
    directory = Path(directory)
    if (directory / "shared_vocabulary.json").is_file() and (directory / "model.bin").is_file():
        return translate_ct2(texts, directory, source, target)
    config = json.loads((directory / "config.json").read_text(encoding="utf-8-sig"))
    if config.get("model_type") != "m2m_100":
        raise ValueError("Thư mục đã chọn không chứa cấu hình M2M100.")
    try:
        import torch
        from transformers import M2M100ForConditionalGeneration, M2M100Tokenizer
    except (ImportError, RuntimeError) as error:
        raise RuntimeError("Python dịch cục bộ cần PyTorch, Transformers và SentencePiece đã cài.") from error
    tokenizer = M2M100Tokenizer.from_pretrained(directory, src_lang=source, local_files_only=True)
    model = M2M100ForConditionalGeneration.from_pretrained(directory, local_files_only=True).eval()
    limit = min(512, model.config.max_position_embeddings - 2)

    def chunks(value):
        if len(tokenizer.encode(value)) <= limit:
            return [value]
        middle = len(value) // 2
        cut = value.rfind(" ", middle // 2, middle)
        cut = cut if cut > 0 else middle
        return chunks(value[:cut].strip()) + chunks(value[cut:].strip())

    parts = []
    for index, value in enumerate(texts):
        if value.strip():
            parts.extend((index, part) for part in chunks(value.strip()))
    results = [[] for _ in texts]
    with torch.inference_mode():
        for offset in range(0, len(parts), 8):
            batch = parts[offset:offset + 8]
            inputs = tokenizer([part for _, part in batch], padding=True, return_tensors="pt")
            tokens = model.generate(**inputs, forced_bos_token_id=tokenizer.get_lang_id(target),
                                    max_new_tokens=min(limit * 2, model.config.max_position_embeddings - 1))
            translated = tokenizer.batch_decode(tokens, skip_special_tokens=True)
            for (index, _), value in zip(batch, translated, strict=True):
                if not value.strip():
                    raise ValueError("M2M100 trả về một đoạn dịch trống.")
                results[index].append(value.strip())
    return [" ".join(parts) if parts else original for parts, original in zip(results, texts)]


def translate_ct2(texts, directory, source, target):
    try:
        from ctranslate2 import Translator
        from sentencepiece import SentencePieceProcessor
    except ImportError as error:
        raise RuntimeError("Model M2M100 INT8 cần thư viện ctranslate2 và sentencepiece.") from error
    tokenizer = SentencePieceProcessor(model_file=str(directory / "sentencepiece.bpe.model"))
    runner = Translator(str(directory), device="cpu", compute_type="int8")
    segments, output = [], [[] for _ in texts]
    for index, text in enumerate(texts):
        if text.strip():
            tokens = tokenizer.encode(text.strip(), out_type=str)
            segments.extend((index, tokens[start:start + 230]) for start in range(0, len(tokens), 230))
    for offset in range(0, len(segments), 8):
        batch = segments[offset:offset + 8]
        result = runner.translate_batch(
            [[f"__{source}__", *tokens, "</s>"] for _, tokens in batch],
            target_prefix=[[f"__{target}__"] for _ in batch], beam_size=4, max_decoding_length=256,
        )
        for (index, _), item in zip(batch, result, strict=True):
            tokens = item.hypotheses[0]
            if tokens and tokens[0] == f"__{target}__":
                tokens = tokens[1:]
            translated = tokenizer.decode(tokens).strip()
            if not translated:
                raise ValueError("M2M100 trả về một đoạn dịch trống.")
            output[index].append(translated)
    return [" ".join(parts) if parts else original for parts, original in zip(output, texts)]


if __name__ == "__main__":
    try:
        request = json.loads(sys.stdin.read().lstrip("\ufeff"))
        print(json.dumps(translate(request["texts"], request["directory"], request["source"], request["target"])))
    except Exception as error:
        sys.exit(str(error))
