"""Draw Vita3K's offline translation using ChocolateCake's launch geometry."""
from pathlib import Path
import struct
import sys
import moderngl


def glsl(path):
    log = Path(path).read_text()
    return log[log.index("#version "):].strip() + "\n"


ctx = moderngl.create_standalone_context(require=430, backend="egl")
print(ctx.info["GL_RENDERER"])
program = ctx.program(vertex_shader=glsl(sys.argv[1]), fragment_shader=glsl(sys.argv[2]))
width, height = 960, 544
vertices = ctx.buffer(struct.pack("32f",
    0, 0, 0, 1, 0, 0, 0, 0,
    width, 0, 0, 1, 1, 0, 0, 0,
    width, height, 0, 1, 1, 1, 0, 0,
    0, height, 0, 1, 0, 1, 0, 0))
wvp = ctx.buffer(struct.pack("16f", 2/width, 0, 0, 0, 0, -2/height, 0, 0,
                                      0, 0, -1/8192, 0, -1, 1, 0, 1))
wvp.bind_to_storage_buffer(0)
vert = ctx.buffer(struct.pack("12f", 1, 1, 1, 1, 1, width, height, .5, .5, 0, 0, 0))
vert.bind_to_uniform_block(2)
frag = ctx.buffer(struct.pack("7fI", 0, 0, 0, 0, 1, 0, 0, 0))
frag.bind_to_uniform_block(3)
colors = [bytes(c) for c in ((220,11,22,32), (13,230,25,96), (17,18,240,160), (224,222,21,255))]
texture = ctx.texture((2, 2), 4, b"".join(colors))
texture.filter = (moderngl.NEAREST, moderngl.NEAREST)
texture.use(0)
frame = ctx.simple_framebuffer((width, height), components=4)
frame.use()
frame.clear(1, 0, 1, 1)
ctx.vertex_array(program, [(vertices, "4f 4f", "aPosition", "aTexcoord")]).render(moderngl.TRIANGLE_FAN)
image = frame.read(components=4, alignment=1)
rows = [((colors[2] * (width // 2)) + (colors[3] * (width // 2))),
        ((colors[0] * (width // 2)) + (colors[1] * (width // 2)))]
expected = rows[0] * (height // 2) + rows[1] * (height // 2)
if image != expected:
    offset = next(i for i in range(len(expected)) if image[i] != expected[i])
    pos = offset // 4 * 4
    raise SystemExit(f"mismatch at ({pos//4%width},{pos//4//width}): {tuple(image[pos:pos+4])} != {tuple(expected[pos:pos+4])}")
print(f"CC_OPEN_LAUNCH_LINUX_PASS: {width*height} pixels matched RGBA with native launch coordinates")
