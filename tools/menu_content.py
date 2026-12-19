"""Read the serialized How to Play cards, credits and scenario setup rules."""
import sys,struct
from pathlib import Path
import UnityPy
def bake(data,stage):
    o=UnityPy.load(str(data/'sharedassets0.assets')).assets[0].objects
    def labels(i):
        obj=o[i].read()
        tr=obj.m_Component[0].component.deref().read()
        for c in obj.m_Component[1:]:
            b=c.component.deref()
            if b.type.name!='MonoBehaviour':continue
            script=b.read(check_read=False).m_Script.deref().read().m_ClassName
            if script=='UISprite' and obj.m_Name=='Icon':
                from prefabs import text
                yield 'Icon',text(b.get_raw_data(),80)[0]
            if script!='UILabel':continue
            d=b.get_raw_data()
            matches=[]
            for j in range(32,len(d)-4,4):
                size=struct.unpack_from('<I',d,j)[0]
                if not 3<=size<=len(d)-j-4:continue
                try:s=d[j+4:j+4+size].decode()
                except UnicodeError:continue
                if all(a.isprintable() or a in '\r\n\t' for a in s):matches.append(s)
            if matches:yield obj.m_Name,max(matches,key=len).replace('\n',' ').replace('\r',' ').replace('\t',' ')
        for c in tr.m_Children:yield from labels(c.deref().read().m_GameObject.m_PathID)
    out=stage/'sce_sys/frontend'
    rows=[]
    for name,value in labels(18165):
        if name=='Label':topic=value
        if name=='Icon':icon=value
        if name=='Text_Description':body=value
        if name=='Text_Title':rows.append((topic,value,body,icon))
    assert len(rows)==27
    (out/'guide.tsv').write_text(''.join('\t'.join(r)+'\n' for r in rows))
    credits=sorted((n,v) for n,v in labels(16744) if n[0].isdigit() and v!='Text')
    (out/'credits.txt').write_text(''.join(v+'\n' for n,v in credits))
    buf=(stage/'texts.bin').read_bytes()
    with (out/'rules.tsv').open('w') as f:
        for line in (stage/'texts.tsv').read_text().splitlines()[1:]:
            k,_,_,i,n=line.split('\t')
            if not k.startswith('OfficialScenarios/') or not k.endswith('/scenario.txt'):continue
            fields=dict((a.strip(),b.strip()) for a,b in (l.split(':',1) for l in buf[int(i):int(i)+int(n)].decode('utf-8-sig').splitlines() if ':' in l))
            print(k.split('/')[1][:-9],fields.get('scen_genes',''),fields.get('scen_name',''),fields.get('scen_difficulty',''),sep='\t',file=f)
if __name__=='__main__':bake(Path(sys.argv[1]),Path(sys.argv[2]))
