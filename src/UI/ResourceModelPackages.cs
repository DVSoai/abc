using System;
using System.Linq;

internal sealed partial class ResourcePackage {
    const string Hub="https://huggingface.co/";
    const string MangaRelease="https://github.com/zyddnys/manga-image-translator/releases/download/beta-0.3/";
    const string RapidSource="https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/v3.10.0/onnx/";
    const string CodecRevision="ceff0d0749bfb3fa2d61149794ec6feef0d1e1ae";
    const string CodecCache="hub/models--OpenMOSS-Team--MOSS-Audio-Tokenizer-Nano-ONNX/";
    const string CodecSnapshot=CodecCache+"snapshots/"+CodecRevision+"/";
    const string Codec="https://huggingface.co/OpenMOSS-Team/MOSS-Audio-Tokenizer-Nano-ONNX/resolve/"+CodecRevision+"/";
    const string KokoroRelease="https://github.com/k2-fsa/sherpa-onnx/releases/download/tts-models/kokoro-int8-multi-lang-v1_1.tar.bz2";
    const string MangaRevision="89d7a8ead7fc6f9b21236a6c51d3854ccfe0acbf";
    const string MangaSource="https://codeload.github.com/zyddnys/manga-image-translator/zip/"+MangaRevision;
    const string PythonEmbed="https://www.python.org/ftp/python/3.12.10/python-3.12.10-embed-amd64.zip";
    const string PipWheel="https://files.pythonhosted.org/packages/29/a2/d40fb2460e883eca5199c62cfc2463fd261f760556ae6290f88488c362c0/pip-25.1.1-py3-none-any.whl";

    internal static readonly ResourcePackage M2m100=new ResourcePackage("m2m100","M2M100 CT2 INT8",
        Hub+"auralmira/m2m100-418M-ct2-int8/resolve/e205afefce2fd6933a1dca3b92b5063894f2f2bb/",500000000,
        FileHash("config.json","8bd04aedb22d96036248d689d6dade821fb05876"),
        FileHash("model.bin","137949450f9cf691f3c92084f14123e82d05ecb23ac3cd688308ce1a95214572"),
        FileHash("sentencepiece.bpe.model","d8f7c76ed2a5e0822be39f0a4f95a55eb19c78f4593ce609e2edbc2aea4d380a"),
        FileHash("shared_vocabulary.json","7fbe484413e3a8b90e20dade34d3519a8a324255"));

    internal static readonly ResourcePackage Chatterbox=new ResourcePackage("chatterbox","Chatterbox đa ngôn ngữ",
        Hub+"ResembleAI/chatterbox/resolve/5bb1f6ee58e50c3b8d408bc82a6d3740c2db6e18/",3230000000L,
        FileHash("grapheme_mtl_merged_expanded_v1.json","d27fb3f2fd38ca39b7bbfbf83a13b3c617e551df"),
        FileHash("s3gen.pt","9b9ff07e60b20c136e2b1b3d7563a24604e8d2c4c267888d1ee929dd0151d2a3"),
        FileHash("t3_mtl23ls_v3.safetensors","5abca8321ede76f8e61f1cc0d19aea6c946b28871017ce8726f8a69203f05953"),
        FileHash("ve.pt","4b16d836bc598509860f6fa068165a8bb5e9ac84f05582dfcf278a5a372879f1"));

    internal static readonly ResourcePackage VieNeu=NewVieNeu();
    static ResourcePackage NewVieNeu() {
        const string backbone="https://huggingface.co/pnnbao-ump/VieNeu-TTS-v3-Turbo/resolve/b5daee790bf7f94da74232259b4d8388dd2b80a7/";
        return new ResourcePackage("vieneu","VieNeu-TTS v3 Turbo",backbone,650000000,
            name=>name.StartsWith(CodecSnapshot,StringComparison.Ordinal)?Codec+name.Substring(CodecSnapshot.Length):backbone+name,null,null,
            FileHash("config.json","aa9c4e4550e8b9cf06ee47ad16009ef9609c8928"),
            FileHash("denoiser.onnx","b7621953291cfe05e695a9c0ff4255aa2f93239fc17c26627e18b7b6b8f72f0b"),
            FileHash("speaker_encoder.onnx","a6ac6a63997761ae2997373e2ee1c47040854b4b759ea41ec48e4e42df0f4d73"),
            FileHash("onnx_update/config.json","9d6c81dbafafaf833371207f5efe35664cb917ba"),
            FileHash("onnx_update/tokenizer.json","5c9785c19639481f69f407f8b96859f0ea0d65af"),
            FileHash("onnx_update/vieneu_acoustic_cached.onnx","f631e3387c788c3d8b9a5ac5df94952af5bc4c4d1049ff8a751e76a246fff2d4"),
            FileHash("onnx_update/vieneu_backbone_shared.data","c7c072193db33d0542457e2612c7272c44c4279d1cafaf0aa4c379964911db2f"),
            FileHash("onnx_update/vieneu_decode_step.onnx","bedc379cea61ea5d616312750d95ad3924e055856662d19187a889a5edc24ceb"),
            FileHash("onnx_update/vieneu_prefill.onnx","27f8b064f6b57b5448e95d095f1959588c005d614678045c2b97ecccf3b7a0f7"),
            FileHash("onnx_update/vieneu_v3_heads.npz","fb22484baa424bbb775133a6e5f0d00d6299b2b256fbe3312a864b85b9aed01e"),
            FileHash(CodecSnapshot+"codec_browser_onnx_meta.json","886953a56489516b847b7c1c953bde063eb78faa"),
            FileHash(CodecSnapshot+"moss_audio_tokenizer_decode_full.onnx","0fbbafe3fd4afa2a019af5c5ced204af6e2d1db044fa40f021525d2aee95b4ac"),
            FileHash(CodecSnapshot+"moss_audio_tokenizer_decode_shared.data","e69d52e0f4e84ca27850557ee54face46632d3a5a16c89bd246c7c408466dcad"),
            FileHash(CodecSnapshot+"moss_audio_tokenizer_decode_step.onnx","9527c86a29e1837edec1f74db57d5eeaadb3a715af3382703566460afed25855"),
            FileHash(CodecSnapshot+"moss_audio_tokenizer_encode.data","aa751265b2bab2887eac224484546b194875aa7494b607115439b3dc6b228a2c"),
            FileHash(CodecSnapshot+"moss_audio_tokenizer_encode.onnx","eadea4a645abdcf98714c7aead122ee2ce7da6e080f9f80b977cd1ca8e19473a"));
    }

    internal static readonly ResourcePackage RapidOcr=new ResourcePackage("rapidocr","RapidOCR",
        RapidSource,33000000,name=>RapidSource+(name.StartsWith("ch_")?"PP-OCRv4/cls/":
            name.Contains("_det_")?"PP-OCRv6/det/":"PP-OCRv6/rec/")+name,null,null,
        FileHash("ch_ppocr_mobile_v2.0_cls_mobile.onnx","e47acedf663230f8863ff1ab0e64dd2d82b838fceb5957146dab185a89d6215c"),
        FileHash("PP-OCRv6_det_small.onnx","090f04abcd9d9a7498bc4ebf677e4cb9bdce1fe4197ddb7e529f1ef44e1ff94f"),
        FileHash("PP-OCRv6_rec_small.onnx","6f327246b50388f3c176ae304bd95767ea6dc0c9ae92153ef8cbe210b3c14884"));

    internal static readonly ResourcePackage MangaDetector=new ResourcePackage("manga-detector","Phát hiện vùng chữ truyện tranh",
        MangaRelease,750000000,FileHash("detect-20241225.ckpt","67ce1c4ed4793860f038c71189ba9630a7756f7683b1ee5afb69ca0687dc502e"));
    internal static readonly ResourcePackage MangaOcr=new ResourcePackage("manga-ocr48","OCR 48px",
        MangaRelease,300000000,FileHash("ocr_ar_48px.ckpt","29daa46d080818bb4ab239a518a88338cbccff8f901bef8c9db191a7cb97671d"),
        FileHash("alphabet-all-v7.txt","f5722368146aa0fbcc9f4726866e4efc3203318ebb66c811d8cbbe915576538a"));
    internal static readonly ResourcePackage MangaLama=new ResourcePackage("manga-lama","LaMa MPE",
        MangaRelease,500000000,FileHash("inpainting_lama_mpe.ckpt","d625aa1b3e0d0408acfd6928aa84f005867aa8dbb9162480346a4e20660786cc"));
    internal static readonly ResourcePackage MangaRuntime=new ResourcePackage("manga-runtime","Bộ xử lý Manga CPU",
        MangaSource,4200000000L,FileHash("python/python.exe",""),FileHash("source/manga_translator/__init__.py",""),
        FileHash("site/torch/__init__.py",""),FileHash("site/ctranslate2/__init__.py",""),
        FileHash("site/sentencepiece/__init__.py",""),FileHash("ready.json",""));
    internal static readonly ResourcePackage LocalPython=new ResourcePackage("python-runtime","Python cục bộ 3.12",
        PythonEmbed,50000000,FileHash("python/python.exe",""),FileHash("python/python312.dll",""),
        FileHash("python/python312.zip",""),FileHash("ready.json",""));
    internal static readonly ResourcePackage Kokoro=new ResourcePackage("kokoro","Kokoro v1.1 INT8",
        KokoroRelease,350000000,null,"259c9c8bc906d6078e4e0570421885dabb68b539c2f970fcbb890a58eeaf3e9c","kokoro-int8-multi-lang-v1_1",
        new[]{"model.int8.onnx","tokens.txt","voices.bin","lexicon-us-en.txt","lexicon-zh.txt","phone-zh.fst","date-zh.fst",
              "number-zh.fst","espeak-ng-data/phondata"}.Select(name=>FileHash(name,"")).ToArray());

    internal static ResourcePackage WhisperVariant(string variant) {
        return variant=="small"?Small:variant=="medium"?Medium:Base;
    }

    internal static ResourcePackage VoiceModel(string engine) {
        switch(engine) {
            case "vieneu":return VieNeu;
            case "chatterbox":return Chatterbox;
            case "piper":return Piper;
            case "kokoro":return Kokoro;
            default:return null;
        }
    }
}
