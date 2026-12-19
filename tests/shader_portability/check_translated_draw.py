"""Render Vita3K's two offline GLSL outputs in desktop Mesa (not in emulator)."""
from pathlib import Path
import struct
import sys
import moderngl


def source(path):
    log = Path(path).read_text()
    i = log.index("#version ")
    return log[i:].strip() + "\n"


ctx = moderngl.create_standalone_context(require=430, backend="egl")
print(ctx.info["GL_RENDERER"])
program = ctx.program(vertex_shader=source(sys.argv[1]), fragment_shader=source(sys.argv[2]))
# Clip-space positions; UV (0,0) is bottom-left of the texture.
v = ctx.buffer(struct.pack("32f", *[
    -1, -1, 0, 1, 0, 0, 0, 0,
     1, -1, 0, 1, 1, 0, 0, 0,
    -1,  1, 0, 1, 0, 1, 0, 0,
     1,  1, 0, 1, 1, 1, 0, 0,
]))
identity = ctx.buffer(struct.pack("16f", *(float(i % 5 == 0) for i in range(16))))
identity.bind_to_storage_buffer(0)
vert = ctx.buffer(struct.pack("12f", 1, 1, 1, 1, 1, 8, 8, .5, .5, 0, 0, 0))
vert.bind_to_uniform_block(2)
frag = ctx.buffer(struct.pack("7fI", 0, 0, 0, 0, 1, 0, 0, 0))
frag.bind_to_uniform_block(3)
colors = [bytes(c) for c in ((255, 0, 0, 255), (0, 255, 0, 128),
                              (0, 0, 255, 64), (255, 255, 0, 0))]
texture = ctx.texture((2, 2), 4, b"".join(colors))
texture.filter = (moderngl.NEAREST, moderngl.NEAREST)
texture.use(0)
fbo = ctx.simple_framebuffer((8, 8), components=4)
fbo.use()
fbo.clear(1.0, 0.0, 1.0, 1.0)
ctx.vertex_array(program, [(v, "4f 4f", "aPosition", "aTexcoord")]).render(moderngl.TRIANGLE_STRIP)
output = fbo.read(components=4, alignment=1)
assert len(output) == 8 * 8 * 4
for y in range(8):
    for x in range(8):
        offset = (y * 8 + x) * 4
        expected = colors[(y >= 4) * 2 + (x >= 4)]
        if output[offset:offset+4] != expected:
            raise AssertionError((x, y, tuple(output[offset:offset+4]), tuple(expected)))
print("All 64 texture pixels matched RGBA exactly (offline Vita3K translation, desktop EGL).")
