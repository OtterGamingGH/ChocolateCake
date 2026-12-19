import os,UnityPy,sys
from pathlib import Path
src=Path(sys.argv[1])
e=UnityPy.load(str(src/'sharedassets0.assets'))
o=e.assets[0].objects
import csv,collections
ids=[9053,19119,9659,16817,30815,32847,5555,6172,6623,5336,32775,33023,16536,18165,18248,16744,16653,10453,8733,9558,10759,2637,3535,4017,6235,8805,6428,8881,6597,4376,4094,7751,5260,8086,4575]
def walk(i,depth=0):
 g=o[i].read();t=g.m_Component[0].component.deref().read()
 yield [i,depth,g.m_Name,round(t.m_LocalPosition.x),round(t.m_LocalPosition.y),g.m_IsActive]
 for c in t.m_Children:yield from walk(c.deref().read().m_GameObject.m_PathID,depth+1)
with open('hierarchy14.csv','w') as f:
 w=csv.writer(f);w.writerow(['Root','ID','Depth','Object','X','Y','Active'])
 for i in ids:
  t=list(walk(i));print(i,t[0][2],len(t),' '.join(str(v[2]) for v in t if v[1] in (1,2))[:150])
  for v in t:w.writerow([i]+v)
with open('materials14.csv','w') as f:
 w=csv.writer(f);w.writerow(['ID','Name','Shader','Textures','Colors'])
 for i,b in o.items():
  if b.type.name!='Material':continue
  m=b.read()
  try:shader=m.m_Shader.deref().read().m_ParsedForm.m_Name
  except:shader=str(m.m_Shader.m_PathID)
  w.writerow([i,m.m_Name,shader,' '.join(k+'='+str(t.m_Texture.m_PathID) for k,t in m.m_SavedProperties.m_TexEnvs),' '.join(k+'='+str(tuple(round(v,2) for v in (c.r,c.g,c.b,c.a))) for k,c in m.m_SavedProperties.m_Colors)])
