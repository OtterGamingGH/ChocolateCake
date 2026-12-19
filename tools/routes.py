"""Prepare Classic sea lanes and airport endpoints in model and map coordinates."""
import struct
import sys
from pathlib import Path
import numpy as np
import UnityPy
from prefabs import text
from world import matrix
from scene_media import geometry,transform

def position(node):
    world=matrix(node)
    while node.m_Father.m_PathID:
        node=node.m_Father.deref().read()
        world=matrix(node)@world
    return world[:3,3]

def build(data,stage):
    scene=UnityPy.load(str(data/'level0')).assets[0].objects
    by_name={o.peek_name():o for o in scene.values() if o.type.name=='GameObject' and o.peek_name() in ('LowPolyCountries','Routes','WorldMap')}
    def kids(node):return [k.deref().read().m_GameObject.deref().read() for k in transform(node).m_Children]
    points=np.concatenate([geometry(g)[1][:,:2] for g in kids(by_name['LowPolyCountries'].read())])
    lo,hi=points.min(0),points.max(0)
    scale=min(918/(hi-lo)[0],363/(hi-lo)[1])
    countries=(stage/'countries.txt').read_text().splitlines()
    ids={name:i for i,name in enumerate(countries,1)}
    routes=[]
    for node in kids(by_name['Routes'].read()):
        for comp in node.m_Component[1:]:
            r=comp.component.deref()
            if r.type.name!='MonoBehaviour' or r.read(check_read=False).m_Script.deref().peek_name()!='RouteBoat':continue
            raw=r.get_raw_data()
            n=struct.unpack_from('<i',raw,32)[0]
            a,at=text(raw,36+12*n);b,at=text(raw,at)
            if a not in ids or b not in ids:continue
            line=[position(transform(scene[struct.unpack_from('<q',raw,40+12*j)[0]].read())) for j in range(n)]
            if n>=2:routes.append((ids[a],ids[b],line))
    group=next(g for g in kids(by_name['WorldMap'].read()) if g.m_Name=='Countries')
    airports=[];seaports=[]
    for node in kids(group):
        for child in kids(node):
            if child.m_Name=='Seaport_Object' and node.m_Name in ids:
                seaports.append((ids[node.m_Name],position(transform(child))))
            if child.m_Name=='Airport_Object' and node.m_Name in ids:
                airports.append((ids[node.m_Name],position(transform(child))))
    def point(p):
        xy=(p[:2]-(hi+lo)/2)*[scale,-scale]+[460,182.5]
        return struct.pack('<5f',*p,*xy)
    with (stage/'sce_sys/media/routes.bin').open('wb') as out:
        out.write(struct.pack('<4sII',b'CCR1',len(routes),len(airports)))
        for a,b,line in routes:
            out.write(bytes((a,b,len(line))))
            for p in line:out.write(point(p))
        for i,p in airports:out.write(bytes((i,))+point(p))
        for i,p in seaports:out.write(bytes((i,))+point(p))
    print("Seaports",len(seaports))
    print('Sea routes:',len(routes),'Airports:',len(airports))
if __name__=='__main__':build(Path(sys.argv[1]),Path(sys.argv[2]))
