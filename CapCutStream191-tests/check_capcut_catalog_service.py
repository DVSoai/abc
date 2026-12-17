from array import array
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from io import BytesIO
import json
import os
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
from threading import Thread
import wave


SENTENCE = "Hôm nay trời đẹp, mình cùng đi dạo nhé."
PREVIEW = "Xin chào, đây là giọng nói từ ứng dụng Rinachi Studio"
CATALOG = [
    {"id": "mock-male", "name": "Thanh Niên Tự Tin", "locale": "vi-VN"},
    {"id": "mock-female", "name": "Cô Gái Hoạt Ngôn", "locale": "vi-VN"},
]


def sample(level):
    pcm = BytesIO()
    with wave.open(pcm, "wb") as wav:
        wav.setparams((1, 2, 24000, 0, "NONE", "not compressed"))
        wav.writeframes(array("h", [level, -level] * 2400).tobytes())
    return pcm.getvalue()


class Fixture(BaseHTTPRequestHandler):
    reads = []
    jobs = []

    def log_message(self, *args):
        pass

    def reply(self, body, mime):
        self.send_response(200)
        self.send_header("Content-Type", mime)
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        self.reads.append(self.path)
        if self.path == "/v2/speakers":
            self.reply(json.dumps(CATALOG).encode(), "application/json")
        else:
            self.send_error(404)

    def do_POST(self):
        info = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        self.jobs.append((self.path, info))
        speaker = info.get("speaker")
        if self.path != "/v2/synthesize" or info.get("text") not in (PREVIEW, SENTENCE) or speaker not in ("mock-female", "mock-male"):
            self.send_error(400)
            return
        self.reply(sample(400 if speaker == "mock-female" else 650), "audio/wav")


with TemporaryDirectory(prefix="capcut-catalog-service-", dir=Path(__file__).parent) as temp:
    root = Path(temp)
    profile = root / "Rinachi Studio-clone"
    profile.mkdir()
    with ThreadingHTTPServer(("127.0.0.1", 0), Fixture) as server:
        worker = Thread(target=server.serve_forever, daemon=True)
        worker.start()
        try:
            url = f"http://127.0.0.1:{server.server_port}"
            (profile / "tts-capcut-private.txt").write_text("1", encoding="utf-8")
            (profile / "tts-capcut-url.txt").write_text(url, encoding="utf-8")
            subprocess.run(
                [sys.argv[1], url, str(root), SENTENCE],
                env={**os.environ, "RINACHI_SETTINGS_AUDIT_ROOT": str(root)},
                check=True,
                timeout=60,
            )
            assert Fixture.reads == ["/v2/speakers"], Fixture.reads
            assert [(path, entry["speaker"], entry["text"]) for path, entry in Fixture.jobs] == [
                ("/v2/synthesize", "mock-female", PREVIEW), ("/v2/synthesize", "mock-female", SENTENCE),
                ("/v2/synthesize", "mock-male", PREVIEW), ("/v2/synthesize", "mock-male", SENTENCE),
            ], Fixture.jobs
            for name in ("mock-female-mock.wav", "mock-male-mock.wav"):
                with wave.open(str(root / name)) as wav:
                    assert wav.getnframes() > 0
            print("PASS private catalog GET, both IDs for preview and export, valid mock WAVs")
        finally:
            server.shutdown()
            worker.join()
