"""Audit the user's serialized shader variants and direct material bindings.
Usage: python tools/shader_inventory.py PlagueIncEvolved_Data output
"""
import csv, hashlib, sys, struct
from pathlib import Path
import lz4.block
import UnityPy

def inventory(root,out):
    out.mkdir(exist_ok=True,parents=True)
    shaders=[];passes=[];mats=[];index={}
    for path in ('sharedassets0.assets','globalgamemanagers.assets','resources.assets','level0'):
        assets=UnityPy.load(str(root/path)).assets[0]
        for k,r in assets.objects.items():
            if r.type.name=='Material':
                mat=r.read();ref=mat.m_Shader
                file=path if not ref.m_FileID else Path(assets.externals[ref.m_FileID-1].path).name
                mats.append((path,k,mat.m_Name,file,ref.m_PathID,' '.join(a for a,b in mat.m_SavedProperties.m_TexEnvs if b.m_Texture.m_PathID)))
            elif r.type.name=='Shader':
                shader=r.read();form=shader.m_ParsedForm
                index[(path,k)]=form.m_Name
                blob=bytes(shader.compressedBlob)
                h=hashlib.sha256();programs=0;segments=0
                for offsets,sizes,raw in zip(shader.offsets,shader.compressedLengths,shader.decompressedLengths):
                    for a,n,m in zip(offsets,sizes,raw):
                        if not n:continue
                        data=lz4.block.decompress(blob[a:a+n],uncompressed_size=m)
                        if len(data)!=m:raise ValueError((path,k,len(data),m))
                        h.update(data);segments+=1;programs+=data.count(b'DXBC')
                count=0
                for sub in form.m_SubShaders:
                    for p in sub.m_Passes:
                        s=p.m_State
                        b=s.rtBlend0
                        passes.append((path,k,form.m_Name,count,p.m_Name,b.srcBlend.val,b.destBlend.val,b.blendOp.val,s.culling.val,s.zWrite.val,s.zTest.val))
                        count+=1
                shaders.append([path,k,form.m_Name,count,segments,programs,h.hexdigest()])
    for name,rows,cols in [('shaders',shaders,'asset id shader passes blocks dxbc_signatures sha256_decompressed'),
        ('passes',passes,'asset id shader index pass src dst blendOp cull zWrite zTest'),
        ('materials',[row+(index.get(row[3:5],'external/built-in'),) for row in mats],'asset id material file shaderId textures shader')]:
        with (out/(name+'.csv')).open('w',newline='') as f:
            w=csv.writer(f);w.writerow(cols.split());w.writerows(rows)
    print(len(shaders),'shader assets,',len(passes),'passes,',len(mats),'materials,',len({r[3:5] for r in mats if r[3:5] in index}),'direct shader references')
    print(sum(s[4] for s in shaders),'decompressed blocks,',sum(s[5] for s in shaders),'DXBC signatures')
if __name__=='__main__':inventory(Path(sys.argv[1]),Path(sys.argv[2]))
