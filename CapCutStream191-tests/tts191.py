from pathlib import Path
import marshal, struct, zlib, types
import sys,hashlib
p=Path(sys.argv[1]).read_bytes()
print(hashlib.sha256(p).hexdigest())
c=p.rfind(b"MEI\x0c\x0b\x0a\x0b\x0e")
size,toc,ts,_=struct.unpack_from("!IIII",p,c+8)
b=c+88-size
i=b+toc
while i < b+toc+ts:
    n,pos,packed,_,compressed,kind=struct.unpack_from("!IIIIBc",p,i)
    name=p[i+18:i+n].rstrip(b"\0")
    if b"project_file" in name:print(name,packed)
    i+=n
    if kind==b"z":
        pyz=p[b+pos:b+pos+packed]
        if compressed:pyz=zlib.decompress(pyz)

def walk(obj):
    yield obj
    for value in obj.co_consts:
        if isinstance(value,types.CodeType): yield from walk(value)
def has(obj,key):
    return key in obj.co_names or any(key == x or isinstance(x,(tuple,frozenset)) and key in x for x in obj.co_consts if not isinstance(x,types.CodeType))

import dis
mods={}
for name,(_,offset,length) in marshal.loads(pyz[struct.unpack_from("!I",pyz,8)[0]:]):
    if name not in ['features.tts.'+x for x in ('page','jobs','audio_validation','capcut','capcut_direct')]:continue
    m=mods[name]=marshal.loads(zlib.decompress(pyz[offset:offset+length]))
    with open('work/'+name+'.audit','w',encoding='utf8') as o:
        for f in walk(m):
            if '<' in f.co_name:continue
            print(f.co_firstlineno,f.co_qualname, [c for c in f.co_consts if type(c) in (int,float)],' '.join(f.co_names),file=o)
            if f.co_name=='_text_chunks':dis.dis(f,file=o)
    if name.endswith('capcut_direct'):
        voices=next(x for x in m.co_consts if isinstance(x,tuple) and len(x)==21)
        sys.path.insert(0,str(Path("work/Rinachi-Studio-Recovered/editor").resolve()))
        import capcut_voice_catalog as catalog
        print("match voices",voices==catalog._VOICES)

for m in mods.values():
 for f in walk(m):
    if f.co_name in ("download_and_decode","pcm_info","download_direct_speech","_text_chunks","download_capcut_speech"):
        print(f.co_name,[v for v in f.co_consts if isinstance(v,(str,tuple)) and len(str(v))<90])
        print([(i.argrepr,i.opname) for i in dis.get_instructions(f) if i.opname in ["BINARY_OP","COMPARE_OP"]])
    if f.co_name=="_text_chunks":print(f.co_varnames)

import re
for m in mods.values():
 if m.co_filename.endswith('audio_validation.py'):
    print([x for x in m.co_consts if isinstance(x,(int,tuple))][:10])
 for f in walk(m):
    if f.co_name=='_text_chunks':
        print(types.FunctionType(f,globals())("Một. Hai! Ba?",240))
    if f.co_name=='download_capcut_speech':
        print([(i.opname,i.argrepr) for i in dis.get_instructions(f) if i.offset<240 and i.opname.startswith(('LOAD','POP_JUMP'))])

for f in walk(mods["features.tts.capcut_direct"]):
 if f.co_name=="_get_token":print("fields match", {k:k in f.co_consts for k in ("data","token","app_key")})
for f in walk(mods["features.tts.jobs"]):
 if f.co_name=="_text_chunks":
    from capcut_stream import chunks
    orig=types.FunctionType(f,globals())
    for s in ['x'*241,'Xin chào. '*75,'A'*120+' '+ 'B'*200, 'A'*121+' '+'B'*300, '?!。 '+ '中文！ '*81,'a'*240+' '+ 'b'*490]:
        assert chunks(s)==orig(s,240)
    print("6 chunk tests match")
