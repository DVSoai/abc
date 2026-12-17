import asyncio, json, io, ipaddress, os, ssl, sys, tempfile, wave, datetime as dt
from pathlib import Path
from cryptography import x509
from cryptography.hazmat.primitives import hashes,serialization as ser
from cryptography.hazmat.primitives.asymmetric import ec
from aiohttp import web,ClientSession
sys.path.insert(0,str(Path(sys.argv[1]).resolve()/'editor'))
from capcut_stream import synthesize,check_wav
from clone_session import CloneSession
from capcut_voice_catalog import direct_voices

def tls(root):
    k=ec.generate_private_key(ec.SECP256R1())
    name=x509.Name([x509.NameAttribute(x509.NameOID.COMMON_NAME,'localhost')])
    now=dt.datetime.now(dt.timezone.utc)
    cert=(x509.CertificateBuilder().subject_name(name).issuer_name(name).public_key(k.public_key())
       .serial_number(x509.random_serial_number()).not_valid_before(now-dt.timedelta(minutes=1))
       .not_valid_after(now+dt.timedelta(hours=1))
       .add_extension(x509.SubjectAlternativeName([x509.IPAddress(ipaddress.ip_address('127.0.0.1'))]),False)
       .sign(k,hashes.SHA256()))
    (root/'mock.pem').write_bytes(cert.public_bytes(ser.Encoding.PEM))
    (root/'key.pem').write_bytes(k.private_bytes(ser.Encoding.PEM,ser.PrivateFormat.PKCS8,ser.NoEncryption()))
    ctx=ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    ctx.load_cert_chain(root/'mock.pem',root/'key.pem')
    os.environ['SSL_CERT_FILE']=str(root/'mock.pem')
    import aiohttp.connector
    aiohttp.connector._SSL_CONTEXT_VERIFIED=ssl.create_default_context(cafile=str(root/'mock.pem'))
    return ctx

async def test(root):
    calls=[]; requests=[]
    sentence='Xin chào, hôm nay bạn thế nào?'
    async def issue(req):
        assert await req.json()=={'app_id':'clone-test'}
        if req.headers.get('Authorization')!='Bearer mock-grant':
            return web.Response(status=403)
        requests.append(1)
        return web.json_response(dict(access_token='test-'+str(len(requests)),expires_in=300))
    async def speech(req):
        assert req.headers['Authorization']=='Bearer test-'+str(len(requests))
        if not calls and len(requests)==2:
            return web.Response(status=401)
        s=web.WebSocketResponse()
        await s.prepare(req)
        body=await s.receive_json()
        assert body['text']==sentence
        calls.append(body['speaker'])
        if len(calls)==1:
            await s.send_bytes(b'{"type":"expired"}')
        else:
            b=io.BytesIO()
            with wave.open(b,'wb') as w:
                w.setparams((1,2,24000,0,'NONE',''))
                w.writeframes(b'\x80\x00\x80\xff'*2400)
            d=b.getvalue()
            await s.send_bytes(d[:120]);await s.send_bytes(d[120:])
            await s.send_bytes(json.dumps(dict(type='done',speaker=body['speaker'],bytes=len(d))).encode())
        await s.close()
        return s
    app=web.Application()
    app.router.add_post('/issue',issue);app.router.add_get('/tts',speech)
    runner=web.AppRunner(app);await runner.setup()
    try:
        await web.TCPSite(runner,'127.0.0.1',0,ssl_context=tls(root)).start()
        addr='127.0.0.1:'+str(runner.addresses[0][1])
        api='https://'+addr+'/issue';ws='wss://'+addr+'/tts'
        path=root/'mock.txt';path.write_text('mock-grant')
        os.environ.update(RINACHI_TTS_ADAPTER_WSS=ws,RINACHI_TTS_SESSION_HTTPS=api,
            RINACHI_TTS_APP_GRANT_FILE=str(path),RINACHI_TTS_APP_ID='clone-test')
        async with ClientSession() as client:
            mgr=CloneSession(client,ws,api,'clone-test',path)
            await asyncio.gather(*[mgr.get() for _ in range(6)])
            assert len(requests)==1
        ids=[v['id'] for v in direct_voices()]
        assert len(ids)==21
        for i,voice in enumerate(ids):
            target=root/f'{i}.wav'
            await synthesize('',voice,sentence,target)
            assert check_wav(str(target),True)==4800
        assert calls==[ids[0]]+ids and len(requests)==24
        path.write_text('wrong-grant')
        try:await synthesize('',ids[0],sentence,root/'bad.wav')
        except RuntimeError as e:assert '403' in str(e)
        else:raise AssertionError
        assert len(calls)==22 and not (root/'bad.wav').exists()
        print('PASS mock HTTPS/WSS 21 native IDs, 401, expired, 403 before text, concurrent refresh, WAV')
    finally:await runner.cleanup()
with tempfile.TemporaryDirectory() as d:asyncio.run(test(Path(d)))
