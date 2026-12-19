"""Render independently generated VitaGL startup GXP via offline Vita3K->Mesa."""
import struct
import sys
from pathlib import Path
import moderngl

def shader(log):
    text=Path(log).read_text()
    at=text.index('#version ')
    return text[at:].strip()+'\n'

def floats(values):
    values=tuple(values)
    return struct.pack(f'{len(values)}f', *values)

def transform(sx=1.0, tx=0.0):
    return [sx,0,0,tx, 0,1,0,0, 0,0,1,0, 0,0,0,1]

ctx=moderngl.create_standalone_context(require=430,backend='egl')
prog=ctx.program(vertex_shader=shader(sys.argv[1]),fragment_shader=shader(sys.argv[2]))
coords=[(-1,-1,0,1,0,0,0,1),(1,-1,0,1,1,0,0,1),(-1,1,0,1,0,1,0,1),(1,1,0,1,1,1,0,1)]
vbo=ctx.buffer(floats(x for row in coords for x in row))
vao=ctx.vertex_array(prog,[(vbo,'4f 4f','Nposition','Otexcoord0')])
vert=ctx.buffer(floats([1,1,1,1,1,8,8,.5,.5,0,0,0]))
vert.bind_to_uniform_block(2)
frag=ctx.buffer(struct.pack('7fI',0,0,0,0,1,0,0,0))
frag.bind_to_uniform_block(3)
data_v=ctx.buffer(reserve=36*4)
data_v.bind_to_storage_buffer(0)
data_f=ctx.buffer(reserve=16)
data_f.bind_to_storage_buffer(1)
colors=[(204,0,0,204),(0,204,0,102),(0,0,204,204),(204,204,0,0)]
texture=ctx.texture((2,2),4,bytes(x for c in colors for x in c))
texture.filter=(moderngl.NEAREST,moderngl.NEAREST)
texture.use(0)
buffer=ctx.simple_framebuffer((8,8),components=4)
buffer.use()
for nontrivial in (False,True):
    wvp, texmat = (transform(.5), transform(-1, 1)) if nontrivial else (transform(), transform())
    data_v.write(floats(wvp + texmat), offset=0)
    data_v.write(floats([1,0,0,0]),offset=32*4)
    data_f.write(floats([.5,.5,.5,.5] if nontrivial else [1,1,1,1]))
    buffer.clear(1.0,0.0,1.0,1.0)
    vao.render(moderngl.TRIANGLE_STRIP)
    seen=buffer.read(components=4,alignment=1)
    for y in range(8):
        for x in range(8):
            idx=(y*8+x)*4
            if nontrivial and x not in range(2,6):
                expected=(255,0,255,255)
            else:
                col=colors[2*int(y>=4)+int((x>=4)^nontrivial)]
                expected=tuple(c//2 for c in col) if nontrivial else col
            assert tuple(seen[idx:idx+4])==expected,(x,y,nontrivial,list(seen[idx:idx+4]),expected)
    print(('transformed: half-width position, reversed U, half tint' if nontrivial else 'identity transforms and neutral tint')+': 64/64 exact RGBA pixels')
