"""Index the original streamed DXT1 background and the NGUI logo's uncompressed mip."""
import struct
import sys
import zlib
from pathlib import Path

import UnityPy


def logo_region(objects):
    name = b"Plague_Inc_Logo_Text"
    for obj in objects.values():
        if obj.type.name != "MonoBehaviour":
            continue
        buf = obj.get_raw_data()
        if name not in buf or len(buf) < 48:
            continue
        mat, count = struct.unpack_from("<qi", buf, 36)
        if not 0 < count < 10000 or mat not in objects or objects[mat].type.name != "Material":
            continue
        pos = 48
        for _ in range(count):
            length, = struct.unpack_from("<I", buf, pos)
            key = buf[pos+4:pos+4+length]
            pos = (pos+length+7)&~3
            box = struct.unpack_from("<4i", buf, pos)
            pos += 48
            if key == name:
                props = objects[mat].read().m_SavedProperties.m_TexEnvs
                return dict(props)["_MainTex"].m_Texture.deref().read(), box
    raise ValueError("Title logo sprite was not found")


def make_index(data, header):
    env = UnityPy.load(str(data / "sharedassets0.assets"))
    objects = {obj.path_id: obj for obj in env.objects}
    background = objects[416].read()
    logo, (x, y, w, h) = logo_region(objects)
    assert background.m_Name == "Virus_Background" and background.m_TextureFormat == 10
    assert logo.m_TextureFormat == 4
    assert x + w <= logo.m_Width and y + h <= logo.m_Height and 0 < w <= 1024
    assert background.m_StreamData.path == logo.m_StreamData.path == "sharedassets0.assets.resS"
    bw, bh = background.m_Width, background.m_Height
    assert (bw, bh) == (256, 256)
    offset = logo.m_StreamData.offset + ((logo.m_Height-1-y)*logo.m_Width+x)*4
    stride = logo.m_Width*4
    with (data / background.m_StreamData.path).open("rb") as f:
        f.seek(background.m_StreamData.offset)
        bg_crc = zlib.crc32(f.read(bw*bh//2))
        crc = 0
        for row in range(h):
            f.seek(offset-row*stride)
            scanline = f.read(w*4)
            if len(scanline) != w*4:
                raise ValueError("Truncated logo texture")
            crc = zlib.crc32(scanline, crc)
    values = {
        "BACKGROUND_OFFSET": background.m_StreamData.offset,
        "BACKGROUND_CRC": bg_crc,
        "LOGO_OFFSET": offset,
        "LOGO_WIDTH": w,
        "LOGO_HEIGHT": h,
        "LOGO_STRIDE": stride,
        "LOGO_CRC": crc,
    }
    header.write_text("/* Stream positions for the supplied game build. */\n" +
                      "".join(f"#define {name} {value}u\n" for name, value in values.items()))


if __name__ == "__main__":
    make_index(Path(sys.argv[1]), Path(sys.argv[2]))
