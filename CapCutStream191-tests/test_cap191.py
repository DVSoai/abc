import sys,os,asyncio,tempfile,wave,io,json,hashlib,math,struct
from pathlib import Path
from aiohttp import web,ClientSession
sys.path.insert(0,str(Path(sys.argv[1]).resolve()/'editor'))
import capcut_stream as c
from capcut_voice_catalog import direct_voices
voices=direct_voices()
assert len(voices)==21 and sum(v["locale"]=="vi-VN" for v in voices)==19
for path in (Path.home()/"Desktop/vi").glob("CapCut-rinachi-v190*.wav"):
    with wave.open(str(path)) as w:
        print(path.name,w.getparams(),w.getnframes()/w.getframerate(),c.check_wav(str(path),True))
def wav(n):
    b=io.BytesIO()
    with wave.open(b,"wb") as w:
        w.setparams((1,2,24000,0,"NONE",""))
        w.writeframes(struct.pack("<h",n)*4800)
    return b.getvalue()
async def test(folder):
    got=[]
    async def ws(req):
        sock=web.WebSocketResponse()
        await sock.prepare(req)
        obj=await sock.receive_json()
        got.append(obj)
        text=obj["text"]
        if text=="expired":
            await sock.send_json({"type":"expired"})
        elif text!="lost":
            data=wav(100+len(got))
            await sock.send_bytes(data[:55])
            await sock.send_bytes(data[55:])
            await sock.send_json({"type":"done","bytes":len(data),"speaker":obj["speaker"]})
        await sock.close()
        return sock
    app=web.Application()
    app.router.add_get('/test',ws)
    runner=web.AppRunner(app);await runner.setup()
    site=web.TCPSite(runner,'127.0.0.1',0);await site.start()
    url="ws://127.0.0.1:%d/test"%runner.addresses[0][1]
    target=folder/"a.wav"
    try:
        async with ClientSession() as client:
            for v in voices[:2]:
                async def receive(text):
                    return await c.stream_take(client,url,None,v["id"],text)
                await c.assemble(target,["Hôm nay trời đẹp, mình cùng đi dạo nhé."],receive)
                assert c.check_wav(str(target),True)==4800 and got[-1]["speaker"]==v["id"]
                print('mock WebSocket',v['id'],'ok')
            for error in ['expired','lost']:
                try:await receive(error)
                except c.Retry:pass
                else:raise AssertionError
        old=target.read_bytes()
        async def stuck(t):await asyncio.sleep(5)
        try:await c.assemble(target,['timeout'],stuck,timeout=.01,delay=0)
        except RuntimeError:pass
        else:raise AssertionError
        task=asyncio.create_task(c.assemble(target,['stop'],stuck))
        await asyncio.sleep(.02);task.cancel()
        try:await task
        except asyncio.CancelledError:pass
        assert target.read_bytes()==old and list(folder.iterdir())==[target]
        calls=[]
        async def broken(t):
            calls.append(t)
            if t=="B" and calls.count(t)==1:return wav(123)[:-200]
            return wav(ord(t))
        await c.assemble(target,["A","B","C"],broken,delay=0)
        assert calls==["A","B","B","C"]
        with wave.open(str(target)) as f:assert f.readframes(14400)==b"".join(struct.pack("<h",ord(t))*4800 for t in "ABC")
        for b in (wav(0),wav(1)[:-6],b"invalid"):
            try:c.check_wav(io.BytesIO(b))
            except c.Retry:pass
            else:raise AssertionError
        os.environ.pop("RINACHI_TTS_ADAPTER_WSS",None)
        try:await c.synthesize("",voices[0]['id'],"test",target)
        except RuntimeError as e:assert "Chưa gửi" in str(e)
        else:raise AssertionError
        print("OK expiry/disconnect, timeout, cancel, cleanup, preserve output, retry B only, silence, incomplete, no credentials")
    finally:await runner.cleanup()
with tempfile.TemporaryDirectory() as tmp:asyncio.run(test(Path(tmp)))