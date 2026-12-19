"""Resolve the EncodedResources array in level0 to its original TextAsset bytes."""
from pathlib import Path
import struct,sys
import UnityPy

def string(buf,pos):
    size,=struct.unpack_from("<I",buf,pos)
    return buf[pos+4:pos+4+size].decode(),(pos+4+size+3)&~3

def bake(data,out):
    env=UnityPy.load(str(data/"level0"))
    owner=next(o for o in env.objects if o.type.name=="GameObject" and o.peek_name()=="Resources")
    comp=next(c.component.deref() for c in owner.read().m_Component if c.component.deref().type.name=="MonoBehaviour")
    assert comp.read(check_read=False).m_Script.deref().read().m_ClassName=="EncodedResources"
    buf=comp.get_raw_data()
    _,pos=string(buf,28)
    count,=struct.unpack_from("<i",buf,pos);pos+=4
    with (out/"texts.bin").open("wb") as packed,(out/"texts.tsv").open("w") as index:
        print(owner.path_id,comp.path_id,sep="\t",file=index)
        for i in range(count):
            name,pos=string(buf,pos)
            fid,pid=struct.unpack_from("<iq",buf,pos);pos+=12
            path,pos=string(buf,pos)
            from UnityPy.classes.PPtr import PPtr
            asset=PPtr(m_FileID=fid,m_PathID=pid,assetsfile=comp.assets_file).deref()
            assert asset.type.name=="TextAsset"
            raw=asset.get_raw_data();assetname,at=string(raw,0)
            size,=struct.unpack_from("<I",raw,at)
            print(name,path,assetname,packed.tell(),size,sep="\t",file=index)
            packed.write(raw[at+4:at+4+size])
    assert pos==len(buf)
if __name__=="__main__":bake(Path(sys.argv[1]),Path(sys.argv[2]))
