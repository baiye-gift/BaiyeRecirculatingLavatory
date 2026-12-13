"""Read-only checks on the shipped ZIPs and their paired KAnim binaries."""
from pathlib import Path
import struct, zipfile, sys

class Reader:
    def __init__(self, data, magic):
        assert data[:4]==magic
        self.d=data
        self.pos=4
    def read(self,fmt):
        out=struct.unpack_from('<'+fmt,self.d,self.pos)
        self.pos+=struct.calcsize('<'+fmt)
        return out
    def string(self):
        n=self.read('I')[0]
        self.pos+=n
        return self.d[self.pos-n:self.pos].decode()
    def names(self):
        names={}
        for _ in range(self.read('I')[0]):
            h=self.read('I')[0]
            names[h]=self.string()
        assert self.pos==len(self.d)
        return names

def inspect_anim(build,anim):
    b=Reader(build,b'BILD')
    ver,count,_=b.read('3I')
    assert ver==10
    b.string()
    frames={}
    for i in range(count):
        h,_,_,_,n=b.read('5I')
        frames[h]=[b.read('3I8f')[:2] for _ in range(n)]
    names=b.names()
    a=Reader(anim,b'ANIM')
    ver,_,_,n=a.read('4I')
    assert ver==5
    clips={}
    for _ in range(n):
        key=a.string()
        _,rate,nf=a.read('IfI')
        if key in ("raising","lowering"): assert abs(rate-20)<.1,rate
        clips[key]=[]
        for _ in range(nf):
            num=a.read('4fI')[-1]
            present={}
            for _ in range(num):
                h,index,*_=a.read('4I11f')
                assert h in frames and any(start<=index<start+length for start,length in frames[h]),(key,h,index)
                present[names[h]]=index
            clips[key].append(present)
    a.read('I')
    a.names()
    return clips,set(names.values())


root = Path(__file__).resolve().parents[1]
name = 'BaiyeRecirculatingLavatory'
asset = 'baiye_recirculating_lavatory'
with zipfile.ZipFile(sys.argv[1]) as z:
    assert z.testzip() is None
    files = ['mod.yaml','mod_info.yaml','README.md'] + [f'anim/assets/{asset}/{asset}{ext}' for ext in ['.png','_anim.bytes','_build.bytes']]
    assert {n for n in z.namelist() if not n.endswith('/')} == {name+'/'+s for s in files+[name+'.dll']}
    assert z.read(name+'/'+name+'.dll') == (root/'bin/Release/netstandard2.1'/(name+'.dll')).read_bytes()
    for f in files:
        assert z.read(name+'/'+f)==(root/f).read_bytes()
    base=f'{name}/anim/assets/{asset}/{asset}'
    clips, symbols = inspect_anim(z.read(base+'_build.bytes'), z.read(base+'_anim.bytes'))
    counts={"off":1,"on":1,"place":1,"using":1,"active":16,"flush":16,"raising":16,"lowering":16,"ui":1}
    assert {k:len(v) for k,v in clips.items()}==counts
    for key,frames in clips.items():
        required={"ui"} if key=="ui" else {"body"}
        if key in ("raising","lowering"):
            required={"shutter"}
            order=list(range(16))
            assert [f["shutter"] for f in frames]==(order if key=="raising" else order[::-1])
        elif key not in ("ui","place"):
            required.update("water_%02d"%i for i in range(25))
            required.add("reserve_mark_10")
            required.update("sand%d"%i for i in range(6))
        if key in ("active","flush"):
            motions={"filtration","recycle","rotor","washjet","exhaust","intake"}
            if key=="flush": motions.add("swirl")
            for motion in motions:
                ids=[f[motion] for f in frames]
                assert ids==list(range(16)),(key,motion,ids)
            required.update(motions)
            required.add("step")
        for frame in frames:
            assert set(frame)==required,(key,set(frame)^required)
    print("PASS ZIP + KAnim: 9 clips, 69 frames, 16+16 telescopic door frames, 25 water and 6 filter levels, 7 moving tracks")
