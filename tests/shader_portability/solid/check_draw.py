"""Actual EGL draws: compare translated GXP with independent desktop GLSL."""
from pathlib import Path
import struct
import sys

import moderngl

W, H = 64, 48
ctx = moderngl.create_standalone_context(require=430, backend="egl")
print(ctx.info["GL_RENDERER"])

def shader(path):
    data = Path(path).read_text()
    return data[data.index("#version "):]

def floats(values):
    values = tuple(values)
    return struct.pack(f"<{len(values)}f", *values)

base_v = """#version 430
layout(location=0) in vec4 position;
uniform mat4 wvp;
void main(){ gl_Position=wvp*position; }
"""
base_f = """#version 430
uniform vec4 tint;
layout(location=0) out vec4 result;
void main(){ result=tint; }
"""
translated = ctx.program(vertex_shader=shader(sys.argv[1]), fragment_shader=shader(sys.argv[2]))
reference = ctx.program(vertex_shader=base_v, fragment_shader=base_f)
vbo = ctx.buffer(floats((-0.75,-.50,0,1, .50,-.50,0,1, .50,.75,0,1, -.75,.75,0,1)))
v = ctx.vertex_array(translated, [(vbo, "4f", "Nposition")])
r = ctx.vertex_array(reference, [(vbo, "4f", "position")])
vs = ctx.buffer(reserve=5*16)
vs.bind_to_storage_buffer(0)
fs = ctx.buffer(reserve=16)
fs.bind_to_storage_buffer(1)
vmeta = ctx.buffer(floats([1,1,1,1,1,W,H,0,1,0,0,0]))
vmeta.bind_to_uniform_block(2)
fmeta = ctx.buffer(struct.pack("<7fI",0,0,0,0,1,0,0,0))
fmeta.bind_to_uniform_block(3)
fbo = ctx.simple_framebuffer((W,H),components=4)
fbo.use()

def compare(name, matrix, color, scissor=None, blend=False):
    vs.write(floats(matrix+[1,0,0,0]))
    fs.write(floats(color))
    reference["wvp"].write(floats(matrix[c*4+i] for i in range(4) for c in range(4)))
    reference["tint"].write(floats(color))

    if blend:
        ctx.enable(moderngl.BLEND)
        ctx.blend_func = (moderngl.SRC_ALPHA,moderngl.ONE_MINUS_SRC_ALPHA)
    else:
        ctx.disable(moderngl.BLEND)

    def draw(vao):
        ctx.scissor = None
        fbo.clear(.08,.14,.20,1)
        ctx.scissor = scissor
        vao.render(moderngl.TRIANGLE_FAN)
        return fbo.read(components=4,alignment=1)

    want, seen = draw(r), draw(v)
    assert len(set(zip(want[::4],want[1::4],want[2::4],want[3::4])))>=2
    exact = sum(want[i:i+4]==seen[i:i+4] for i in range(0,len(seen),4))
    delta=max(abs(a-b) for a,b in zip(want,seen))
    assert delta<=1,(name,exact,delta)
    print(f"{name}: {exact}/{W*H} pixels exact, max delta {delta}/255")
    return seen

compare("opaque orthographic", [1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1], (1,.375,.125,1))
values=compare("blended, scissored perspective map", [.75,.125,0,-.08,0,.8,0,.1,0,0,1,0,.14,-.2,0,1],
               (.375,.71,.95,.70), (10,9,38,28),True)
if len(sys.argv)>3:
    with Path(sys.argv[3]).open("xb") as out:
        out.write(f"P6\n{W} {H}\n255\n".encode())
        for y in range(H-1,-1,-1):
            row=values[y*W*4:(y+1)*W*4]
            out.write(bytes(ch for x in range(0,len(row),4) for ch in row[x:x+3]))
