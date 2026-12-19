"""Numerical fixture for CPU directional land lighting + verified open NGUI pair."""
from pathlib import Path
import math
import struct
import sys
import moderngl
from PIL import Image

def src(path):
    s=path.read_text();return s[s.index('#version '):].strip()+'\n'

def packed(xs):
    xs=tuple(xs);return struct.pack(f'{len(xs)}f', *xs)

out=Path(sys.argv[1])
open_v,open_f=map(Path,sys.argv[2:])
ctx=moderngl.create_standalone_context(require=430,backend='egl')
print(ctx.info['GL_RENDERER'])
size=(128,96)
vert=ctx.buffer(packed([1,1,1,1,1,*size,.5,.5,0,0,0]));vert.bind_to_uniform_block(2)
frag=ctx.buffer(struct.pack('7fI',0,0,0,0,1,0,0,0));frag.bind_to_uniform_block(3)
ref_v='''#version 430
in vec4 Nposition;in vec4 Otexcoord0;in vec4 Pcolor;in vec4 Tnormals;
out vec4 color;out vec2 uv;
uniform mat4 wvp,texmat;
uniform vec3 sun, global_ambient, light_diffuse;
void main(){
  float lambert=max(dot(normalize(sun),Tnormals.xyz),0.);
  color=vec4(clamp(Pcolor.rgb * global_ambient +
       (light_diffuse * lambert) * Pcolor.rgb,0.,1.),Pcolor.a);
  uv=(texmat*vec4(Otexcoord0.xy,0,1)).xy;
  gl_Position=wvp*Nposition;
}'''
ref_f='''#version 430
in vec4 color;in vec2 uv;
layout(binding=0) uniform sampler2D tex;out vec4 pixel;
void main(){pixel=texture(tex,uv)*color;}
'''
prog=ctx.program(vertex_shader=src(open_v),fragment_shader=src(open_f))
ref=ctx.program(vertex_shader=ref_v,fragment_shader=ref_f)
uv_matrix=[.84,0,0,.08,0,.80,0,.10,0,0,1,0,0,0,0,1]
wvp=[.87,0,0,.02,0,.83,0,-.04,0,0,1,0,0,0,0,1]
sun=(-.42,-.48,-.77)
ambient=(.87,.87,.88)
diffuse=(.38,.37,.35)
sun_unit=tuple(v/math.sqrt(sum(y*y for y in sun)) for v in sun)
ub=ctx.buffer(packed([*wvp,*uv_matrix,1,0,0,0]));ub.bind_to_storage_buffer(0)
def write_matrix(name,mat):
    ref[name].write(packed(mat[(j%4)*4+j//4] for j in range(16)))
write_matrix('wvp',wvp);write_matrix('texmat',uv_matrix)
for name,vals in [('sun',sun),('global_ambient',ambient),('light_diffuse',diffuse)]:
    ref[name].value=vals
soil=[(208,177,128,255),(148,186,98,214),(135,112,90,201),(212,196,157,221)]
atlas=bytes(c for y in range(8) for x in range(8) for c in soil[((x//2)+(y//2))%4])
tex=ctx.texture((8,8),4,atlas);tex.filter=(moderngl.NEAREST,moderngl.NEAREST);tex.use(0)
def draw(program,layout,vertices):
    fbo=ctx.simple_framebuffer(size,components=4)
    fbo.use();fbo.clear(.05,.08,.14,1)
    buf=ctx.buffer(packed(vertices))
    ctx.vertex_array(program,[(buf,' '.join('4f' for _ in layout),*layout)]).render(moderngl.TRIANGLES)
    return fbo.read(components=4,alignment=1)

normals=((-0.44,-0.45,-0.78),(0.80,0.12,-0.58),(-0.02,0.76,0.66),(.25,-.61,-.74))
tints=[(252,252,252),(252,117,64),(245,245,245),(216,158,185)]
global_max=0
for frame,(red,green,blue) in enumerate(tints):
    case=(red/255.,green/255.,blue/255.,1.)
    vertices_open=[];vertices_ref=[]
    corners=((-1,-1),(1,-1),(-1,1),(1,1))
    for j in (0,1,2,2,1,3):
        x,y=corners[j]
        n=normals[j]; n=tuple(v/math.sqrt(sum(a*a for a in n)) for v in n)
        vertex=(*[x,y,.15,1],(x+1)*.5,(y+1)*.5,0,1)
        lambert=max(0.,sum(a*b for a,b in zip(sun_unit,n)))
        rgba=tuple(min(1.,case[i]*ambient[i]+(diffuse[i]*lambert)*case[i]) for i in range(3))+(case[3],)
        vertices_open.extend((*vertex,*rgba))
        vertices_ref.extend((*vertex,*case,*n,0))
    raw=draw(prog,('Nposition','Otexcoord0','Pcolor'),vertices_open)
    expected=draw(ref,('Nposition','Otexcoord0','Pcolor','Tnormals'),vertices_ref)
    deltas=[abs(a-b) for a,b in zip(raw,expected,strict=True)]
    maximum=max(deltas);global_max=max(global_max,maximum)
    print(f'Tint {red},{green},{blue}: pixels={len(raw)//4}; exact={sum(all(x==0 for x in deltas[i:i+4]) for i in range(0,len(deltas),4))}; max_delta={maximum}')
    if frame==1:
        for name,pixels in [('terrain-fixture-open-prelit',raw),('terrain-fixture-independent-glsl',expected)]:
            Image.frombytes('RGBA',size,pixels).transpose(Image.Transpose.FLIP_TOP_BOTTOM).save(out/(name+'.png'))
assert global_max <=1
print('PASS: open compiler rendered all four independent directional-light references within 1/255 per channel.')
