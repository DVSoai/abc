import os, sys, io, json, wave, tempfile, threading, subprocess
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit, parse_qs
root = Path(sys.argv[1]).resolve()
sys.path.insert(0,str(root/'editor'))
from capcut_voice_catalog import direct_voices
from kuwacom_v1 import resolve_type
voices = direct_voices()
assert len(voices)==21
ids = [v['id'] for v in voices[:2]]
assert ids == ['BV074_streaming','BV075_streaming']
public = json.loads(Path(__file__).with_name('kuwacom-public-types.json').read_text('utf-8-sig'))
assert len(public)==16
rows = public
calls = []
sentence = 'Xin chào, hôm nay bạn thế nào?'
class Handler(BaseHTTPRequestHandler):
    def log_message(self,*args): pass
    def do_GET(self):
        u=urlsplit(self.path)
        if u.path=='/v1/models':
            data=json.dumps(rows).encode()
        else:
            assert u.path=='/v1/synthesize'
            query=parse_qs(u.query)
            calls.append(query)
            buf=io.BytesIO()
            with wave.open(buf,'wb') as w:
                w.setparams((1,2,24000,0,'NONE',''))
                w.writeframes(b'\x10\x00'*4800)
            data=buf.getvalue()
        self.send_response(200)
        self.send_header('Content-Length',str(len(data)))
        self.end_headers()
        self.wfile.write(data)
with tempfile.TemporaryDirectory() as tmp, ThreadingHTTPServer(('127.0.0.1',0),Handler) as server:
    threading.Thread(target=server.serve_forever,daemon=True).start()
    env=dict(os.environ,RINACHI_KUWACOM_V1=f'http://127.0.0.1:{server.server_port}')
    def run(i):
        p=Path(tmp)/f'{i}.wav'
        payload=dict(text=sentence,engine='capcut',service='',target=str(p),voice=i)
        res=subprocess.run([sys.executable,'-B','-X','utf8',str(root/'editor/studio_tts.py')],
             input=json.dumps(payload),capture_output=True,encoding='utf8',env=env,timeout=30)
        return res,p
    for i in ids:
        r,p=run(i)
        assert r.returncode and i in r.stderr and not p.exists() and not calls,r.stderr
    print('PASS public catalog 16: both unavailable, no text sent')
    rows=public+[dict(id=ids[1],type=27),dict(id=ids[0],type=41)]
    for i,k in zip(ids,[41,27]):
        r,p=run(i)
        assert r.returncode==0,r.stderr
        assert calls[-1]['type']==[str(k)] and calls[-1]['text']==[sentence]
        with wave.open(str(p)) as w:assert w.getnframes()==4800
    for bad in [rows+[rows[-1]],rows+[dict(id='other',type=41)], [dict(id=ids[0],type=False)]]:
        try:resolve_type(bad,ids[0])
        except RuntimeError:pass
        else:raise AssertionError
    print('PASS mock: exact IDs, WAV x2, duplicates rejected')
    server.shutdown()
