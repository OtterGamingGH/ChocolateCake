"""Compare translated GXP to independent GLSL reference on Mesa/EGL."""
from pathlib import Path
import struct
import sys

import moderngl

REFERENCE_VERTEX = """
#version 430
layout(location=0) in vec4 position;
layout(location=1) in vec4 uv;
layout(location=2) in vec4 tint;
uniform mat4 wvp;
uniform mat4 texmat;
out vec2 uv0;
out vec4 color0;
void main() {
    gl_Position = wvp * position;
    uv0 = (texmat * vec4(uv.xy, 0.0, 1.0)).xy;
    color0 = tint;
}
"""
REFERENCE_FRAGMENT = """
#version 430
in vec2 uv0;
in vec4 color0;
layout(binding=0) uniform sampler2D tex;
layout(location=0) out vec4 result;
void main() { result = texture(tex, uv0) * color0; }
"""

def glsl(path):
    data = Path(path).read_text()
    return data[data.index("#version "):]

def floats(values):
    values = tuple(values)
    return struct.pack(f"<{len(values)}f", *values)

def transform(sx=1.0, tx=0.0):
    return [sx,0,0,tx, 0,1,0,0, 0,0,1,0, 0,0,0,1]

def transpose(values):
    return [values[r*4+c] for c in range(4) for r in range(4)]

ctx = moderngl.create_standalone_context(require=430, backend="egl")
print(ctx.info["GL_RENDERER"])
vert_src, frag_src = [glsl(p) for p in sys.argv[1:]]
assert "layout(location = 1) out vec4 v_Color0;" in vert_src
assert "layout(location = 4) out vec4 v_TexCoord0;" in vert_src
assert "layout(location = 1) in vec4 v_Color0;" in frag_src
assert "layout(location = 4) in vec4 v_TexCoord0;" in frag_src
assert "layout(binding = 0) uniform sampler2D fragTex_tex;" in frag_src
translated = ctx.program(vertex_shader=vert_src, fragment_shader=frag_src)
reference = ctx.program(vertex_shader=REFERENCE_VERTEX, fragment_shader=REFERENCE_FRAGMENT)
vertices = ctx.buffer(reserve=4*3*4*4)
vao_translated = ctx.vertex_array(translated, [(vertices, "4f 4f 4f", "Nposition", "Otexcoord0", "Pcolor")])
vao_reference = ctx.vertex_array(reference, [(vertices, "4f 4f 4f", "position", "uv", "tint")])
ssbo = ctx.buffer(reserve=36*4)
ssbo.bind_to_storage_buffer(0)
vubo = ctx.buffer(floats([1,1,1,1,1,16,16,0,1,0,0,0]))
vubo.bind_to_uniform_block(2)
fubo = ctx.buffer(struct.pack("<7fI",0,0,0,0,1,0,0,0))
fubo.bind_to_uniform_block(3)
texture = ctx.texture((2,2), 4, bytes([204,17,51,255, 0,204,64,102, 80,0,204,0, 204,204,34,170]))
texture.filter = (moderngl.NEAREST, moderngl.NEAREST)
texture.use(0)
fbo = ctx.simple_framebuffer((16,16), components=4)
fbo.use()

def compare(name, tint, bg, blend=False, transformed=False):
    corners = [(-1,-1,0,1,0,0,.7,.3),(1,-1,0,1,1,0,.7,.3),
               (-1,1,0,1,0,1,.7,.3),(1,1,0,1,1,1,.7,.3)]
    vertices.write(floats(x for row, col in zip(corners, tint) for x in (*row, *col)))
    wvp, texmat = ((transform(.75,.125),transform(-1,1)) if transformed
                   else (transform(),transform()))
    if transformed:
        texmat[2] = .125  # nonzero Z column; source must pad UV Z with zero
    ssbo.write(floats(wvp+texmat+[1,0,0,0]))
    reference["wvp"].write(floats(transpose(wvp)))
    reference["texmat"].write(floats(transpose(texmat)))
    if blend:
        ctx.enable(moderngl.BLEND)
        ctx.blend_func = (moderngl.SRC_ALPHA, moderngl.ONE_MINUS_SRC_ALPHA,
                          moderngl.ONE, moderngl.ONE_MINUS_SRC_ALPHA)
    else:
        ctx.disable(moderngl.BLEND)
    fbo.clear(*bg)
    vao_reference.render(moderngl.TRIANGLE_STRIP)
    want = fbo.read(components=4, alignment=1)
    fbo.clear(*bg)
    vao_translated.render(moderngl.TRIANGLE_STRIP)
    got = fbo.read(components=4, alignment=1)
    differences = [abs(a-b) for a,b in zip(want,got)]
    assert len(set(want)) > 8, "fixture lacks pixel variation"
    assert max(differences) <= 1, (name,max(differences),sum(d>1 for d in differences))
    exact = sum(got[i:i+4]==want[i:i+4] for i in range(0,len(want),4))
    print(f"{name}: {exact}/256 RGBA pixels exact, max delta {max(differences)}/255")

gradient = [(.15,.80,.35,.2), (.70,.30,1.,.55), (.95,.65,.25,.85), (.50,.45,.90,.70)]
compare("uniform test tint (raw RGBA)", [(1,.5,.75,.75)]*4, (1,0,1,1))
compare("interpolated tint (raw RGBA)", gradient, (1,0,1,1), transformed=True)
compare("interpolated tint over dark background", gradient, (.03,.03,.03,1), blend=True, transformed=True)
compare("interpolated tint over light background", gradient, (.95,.95,.95,1), blend=True, transformed=True)
