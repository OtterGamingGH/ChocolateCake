"""Rendered directional-land shader fixture. Tests synthetic geometry, not game footage."""
from pathlib import Path
import math
import json
import struct
import sys
import moderngl
from PIL import Image

def src(path):
    s=path.read_text();return s[s.index('#version '):].strip()+'\n'

def packed(xs):
    xs=tuple(xs);return struct.pack(f'{len(xs)}f', *xs)

out=Path(sys.argv[1]); geo=sys.argv[2]
gxp_dir=Path(sys.argv[3])
stock=len(sys.argv)>4 and sys.argv[4]=="stock-land"
ctx=moderngl.create_standalone_context(require=430,backend='egl')
print(ctx.info['GL_RENDERER'])
size=(128,96)
vert=ctx.buffer(packed([1,1,1,1,1,*size,.5,.5,0,0,0]));vert.bind_to_uniform_block(2)
frag=ctx.buffer(struct.pack('7fI',0,0,0,0,1,0,0,0));frag.bind_to_uniform_block(3)
ref_v='''#version 430
in vec4 Nposition;in vec4 Otexcoord0;in vec4 Pcolor;in vec4 Qdiff;
in vec4 Rspec;in vec4 Semission;in vec4 Tnormals;
out vec4 color;out vec2 uv;
uniform mat4 wvp,texmat,model;
uniform vec3 sun, global_ambient, light_ambient, light_diffuse, light_spec;
uniform float shine;
void main(){
  vec3 n=mat3(model)*Tnormals.xyz;
  vec3 L=normalize(sun);
  float lambert=max(dot(L,n),0.);
  float spec=lambert==0.?0.:pow(max(dot(n,normalize(L+vec3(0,0,1))),0.),shine);
  color=clamp(vec4(Semission.rgb+Pcolor.rgb*global_ambient+Pcolor.rgb*light_ambient+
       Qdiff.rgb*light_diffuse*lambert+Rspec.rgb*light_spec*spec,Qdiff.a),0.,1.);
  uv=(texmat*vec4(Otexcoord0.xy,0,1)).xy;
  gl_Position=wvp*Nposition;
}'''
ref_f='''#version 430
in vec4 color;in vec2 uv;
layout(binding=0) uniform sampler2D tex;out vec4 pixel;
void main(){pixel=texture(tex,uv)*color;}
'''
prog=ctx.program(vertex_shader=src(gxp_dir/(geo+'.v.gxp.glsl.log')),fragment_shader=src(gxp_dir/(geo+'.f.gxp.glsl.log')))
ref=ctx.program(vertex_shader=ref_v,fragment_shader=ref_f)
ident=[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]
uv_matrix=[.84,0,0,.08,0,.80,0,.10,0,0,1,0,0,0,0,1]
if stock: uv_matrix=ident
wvp=[.87,0,0,.02,0,.83,0,-.04,0,0,1,0,0,0,0,1]
sun=(-.42,-.48,-.77,0)
ambient=(.87,.87,.88,1)
a_light=(0,0,0,1)
diff=(.38,.37,.35,1)
spec=(1,1,1,1)
shine=4.
meta=json.loads((gxp_dir/(geo+'.v.gxp.json')).read_text())
sa=[0.] * (((meta['registers']['secondary']+3)//4)*4)
uniforms={'Flight_global_ambient':ambient,'Alights_ambients':a_light,
    'Blights_diffuses':diff,'Clights_speculars':spec,'Dlights_positions':sun,
    'Elights_attenuations':(1,0,0),'Gshininess':(shine,),'Imodelview':ident,
    'Jwvp':wvp,'Ktexmat':uv_matrix,'Mpoint_size':(1,),
    'Lnormal_mat':(1,0,0,0,0,1,0,0,0,0,1,0)}
for param in meta['parameters']:
    if param['category']==1:
        off=param['resource_index']
        vals=uniforms[param['name']]
        sa[off:off+len(vals)]=vals
ub=ctx.buffer(packed(sa));ub.bind_to_storage_buffer(0)
def write_matrix(name,mat):
    ref[name].write(packed(mat[(j%4)*4+j//4] for j in range(16)))
write_matrix('model',ident);write_matrix('wvp',wvp);write_matrix('texmat',uv_matrix)
for name,vals in [('sun',sun),('global_ambient',ambient),('light_ambient',a_light),('light_diffuse',diff),('light_spec',spec)]:
    ref[name].value=vals[:3]
ref['shine'].value=shine

attrs=('Nposition','Otexcoord0','Pcolor','Qdiff','Rspec','Semission','Tnormals')
verts=[]
normals=((-0.44,-0.45,-0.78),(0.80,0.12,-0.58),(-0.02,0.76,0.66),(.25,-.61,-.74))
for i,(x,y) in enumerate(((-1,-1),(1,-1),(-1,1),(1,1))):
    n=normals[i]; n=tuple(v/math.sqrt(sum(a*a for a in n)) for v in n)
    ambient_k=(.70,.47,.38,1) if i<2 else (.48,.49,.30,1)
    diffuse_k=(.72,.59,.65,.82) if i%2 else (.75,.61,.41,.76)
    spec_k=(.14,.12,.19,1.)
    emiss_k=(.02,.01,.03,1.)
    if stock:
        ambient_k=diffuse_k=(252/255.,117/255.,64/255.,1.)
        spec_k=emiss_k=(0.,0.,0.,1.)
    verts.extend([x,y,.15,1,(x+1)*.5,(y+1)*.5,0,1,*ambient_k,*diffuse_k,*spec_k,*emiss_k,*n,0])
buf=ctx.buffer(packed(verts))
soil=[(208,177,128,255),(148,186,98,214),(135,112,90,201),(212,196,157,221)]
atlas=bytes(c for y in range(8) for x in range(8) for c in soil[((x//2)+(y//2))%4])
tex=ctx.texture((8,8),4,atlas);tex.filter=(moderngl.NEAREST,moderngl.NEAREST);tex.use(0)
def draw(program,name):
    fbo=ctx.simple_framebuffer(size,components=4)
    fbo.use();fbo.clear(.05,.08,.14,1)
    fmt=' '.join('4f' if a in program else '16x' for a in attrs)
    ctx.vertex_array(program,[(buf,fmt,*[a for a in attrs if a in program])]).render(moderngl.TRIANGLE_STRIP)
    pixels=fbo.read(components=4,alignment=1)
    Image.frombytes('RGBA',size,pixels).transpose(Image.Transpose.FLIP_TOP_BOTTOM).save(out/(name+'.png'))
    return pixels
raw=draw(prog,'open-compiler-land')
expected=draw(ref,'independent-glsl-land')
deltas=[abs(a-b) for a,b in zip(raw,expected,strict=True)]
print(f'Pixels={len(raw)//4}; exact={sum(all(x==0 for x in deltas[i:i+4]) for i in range(0,len(deltas),4))}; max_delta={max(deltas)}; mean_delta={sum(deltas)/len(deltas):.3f}')
print("Numerical comparison: "+("PASS" if max(deltas)<=1 else "FAIL; do not use this GXP for terrain"))
