"""Index the original front-end widgets used by ChocolateCake.

The index holds file offsets, atlas rectangles and source IDs. The Vita opens
the original files for every transform, widget, font and texture it loads.
"""
import argparse
from io import BytesIO
import struct
import zlib
from pathlib import Path

import UnityPy


TITLE_ROWS = (
    "Button_01_Singleplayer", "Button_02_Load_Game", "Button_03_Multiplayer",
    "Button_01_Leaderboards", "Button_02_Options", "Button_03_Help_And_Info", "Button_04_Exit_Game",
)
MODE_ROWS = (
    "01_Toggle_GameMode_Classic", "02_Toggle_GameMode_Outbreak", "03_Toggle_GameMode_Cure",
    "06_Toggle_GameMode_Speedrun", "07_Toggle_GameMode_OfficialScenarios",
    "08_Toggle_GameMode_CustomScenario", "10_Toggle_GameMode_Tutorial",
)


def text(buf, at):
    size, = struct.unpack_from("<I", buf, at)
    start = at + 4
    stop = start + size
    return buf[start:stop].decode(), (stop + 3) & ~3


def put_text(out, value):
    raw = value.encode()
    if len(raw) >= 128:
        raise ValueError("Index name is too long")
    out.write(bytes([len(raw)]))
    out.write(raw)


# Original control nodes in the SocialPanel. Hit targets are their serialized
# UISprites (not whole-card rectangles drawn by the Vita front end).
SOCIAL_LINKS = (21370, 22065, 39776, 39915, 30901, 23479, 19152, 40065, 30847,
                35473, 35443, 26496, 32778, 34501,
                19575, 22762, 26007, 34700, 35466, 32730, 19097)
SOCIAL_DOTS = (118843, 104688, 105178)


def prefab_index(data, output, sidebar=False):
    source = data / "sharedassets0.assets"
    stream = data / "sharedassets0.assets.resS"
    assets = UnityPy.load(str(source)).assets[0]
    objects = assets.objects
    atlas_refs = {}
    fonts = set()
    regions = {}
    definitions = []

    def components(node):
        return [p.component.deref() for p in node.read().m_Component]

    def children(node):
        return [item.deref().read().m_GameObject.deref() for item in components(node)[0].read().m_Children]

    def named(parent, name):
        return next(node for node in children(parent) if node.read().m_Name == name)

    def atlas(path):
        if path in atlas_refs:
            return atlas_refs[path]
        raw = objects[path].get_raw_data()
        material, count = struct.unpack_from("<qi", raw, 36)
        if count == 0:
            file_id, base = struct.unpack_from("<iq", raw, 52)
            if file_id != 0 or not base or base == path:
                raise ValueError(f"Atlas {path} has no usable sprite table")
            atlas_refs[path] = atlas(base)
            return atlas_refs[path]
        assert 0 < count < 10000, (path, material, count)
        reader = dict(objects[material].read().m_SavedProperties.m_TexEnvs)["_MainTex"].m_Texture.deref()
        tex = reader.read()
        assert tex.m_TextureFormat in (4, 5), (path, tex.m_Name, tex.m_TextureFormat)
        inline = not tex.m_StreamData.path
        if inline:
            offset = reader.get_raw_data().find(bytes(tex.image_data))
            assert offset >= 0 and tex.image_data
            base = reader.byte_start + offset
        else:
            assert tex.m_StreamData.path == stream.name
            base = tex.m_StreamData.offset
        sprites = {}
        at = 48
        for _ in range(count):
            sprite, at = text(raw, at)
            sprites[sprite] = struct.unpack_from("<12i", raw, at)
            at += 48
        atlas_refs[path] = (tex, inline, base, sprites)
        return atlas_refs[path]

    def use_sprite(path, sprite):
        key = (path, sprite)
        if key in regions:
            return
        tex, inline, base, table = atlas(path)
        x, y, w, h, *edges = table[sprite]
        assert 0 < w <= 1024 and 0 < h <= 1024 and x + w <= tex.m_Width and y + h <= tex.m_Height
        stride = tex.m_Width * 4
        pos = base + (tex.m_Height - 1 - y) * stride + x * 4
        regions[key] = (pos, stride, w, h, tex.m_TextureFormat, int(inline), *edges)

    def add(root, selected, row_names=(), hero=False):
        nodes = []

        def walk(node, parent, inherited=-1):
            number = len(nodes)
            name = node.read().m_Name
            row = row_names.index(name) if name in row_names else inherited
            comps = components(node)
            children_of_node = children(node)
            members = []
            nodes.append((parent, row, node, comps[0], members, name in row_names))
            for obj in comps[1:]:
                if obj.type.name != "MonoBehaviour":
                    continue
                behaviour = obj.read(check_read=False)
                script = behaviour.m_Script.deref().read().m_ClassName
                raw = obj.get_raw_data()
                if script == "UISprite":
                    file_id, path = struct.unpack_from("<iq", raw, 68)
                    sprite, _ = text(raw, 80)
                    if file_id != 0 or path == 0 or not sprite:
                        continue
                    alt = ""
                    if row >= 0 and name == "Background":
                        candidate = sprite.removesuffix("_Normal") + "_Hover"
                        if candidate in atlas(path)[3]:
                            alt = candidate
                    replacement = {"Icon_GameModeDescription": "Classic_Mode_A",
                                   "Icon_GameModeDescription_Glow": "Classic_Mode_B"}.get(name, "") if hero else ""
                    use_sprite(path, sprite)
                    for variant in (alt, replacement):
                        if variant:
                            use_sprite(path, variant)
                    if name == "Controller_Glyph" and sprite == "shoulder_r" and root == single:
                        replacement = "PS4_Button_Circle"
                        use_sprite(121857, replacement)
                    members.append((0, obj, alt, replacement))
                elif script == "UILabel":
                    fid, font = struct.unpack_from("<iq", raw, 72)
                    if fid != 0 or font not in objects or objects[font].type.name != "Font":
                        continue
                    fonts.add(font)
                    members.append((1, obj, "", ""))
                elif script == "TweenAlpha":
                    members.append((2, obj, "", ""))
            for child in children_of_node:
                key = child.read().m_Name
                if node == root and key not in selected:
                    continue
                if sidebar and not child.read().m_IsActive:
                    continue
                if key in ("Button_04_ScenarioEditor", "GlyphControllerFocused", "CursorAnchor",
                           "Highlight (UNUSED)", "Checkmark"):
                    continue
                walk(child, number, row)

        walk(root, -1)
        definitions.append(nodes)

    if sidebar:
        add(objects[14673], {"Anchor-TopRight", "Anchor-BottomRight"})
        by_id = {node.path_id: i for i, (_, _, node, _, _, _) in enumerate(definitions[0])}
        sidebar_links = [by_id[i] for i in SOCIAL_LINKS]
        dot_names = []
        for component in SOCIAL_DOTS:
            raw = objects[component].get_raw_data()
            target, = struct.unpack_from("<q", raw, 112)
            atlas_id, = struct.unpack_from("<q", objects[target].get_raw_data(), 72)
            at = 120
            states = []
            for _ in range(4):
                name, at = text(raw, at)
                states.append(name)
            for name in (states[0], states[3]):
                use_sprite(atlas_id, name)
            dot_names.append((atlas_id, states[0], states[3]))
    else:
        single = objects[22944]
        title = objects[9053]
        add(title, {"Background", "Decoration", "Divider", "Text_Header", "UITable_Lower", "UITable_Upper"}, TITLE_ROWS)
        mode_panel = named(single, "SelectGameMode_Panel")
        modes = named(mode_panel, "SelectGameMode_ButtonsGrid")
        add(modes, set(MODE_ROWS) | {"05_Divider"}, MODE_ROWS)
        hero = named(single, "GameModeDescription_Panel")
        add(hero, {"Background_GameModeDescription_Icon", "Icon_GameModeDescription", "Icon_GameModeDescription_Glow"},
            hero=True)

        add(single, {"Background", "Button_Back", "Decoration"})
        add(hero, {"Background","Divider","Text_GameModeDescription_Title","Text_GameModeDescription_Details"})

    payload = BytesIO()
    def sidebar_chunk(raw):
        off = payload.tell()
        payload.write(raw)
        return off

    def span(out, obj):
        off = sidebar_chunk(obj.get_raw_data()) if sidebar else obj.byte_start
        out.write(struct.pack("<qi", off, obj.byte_size))

    with output.open("wb") as out, source.open("rb") as native, stream.open("rb") as streamed:
        out.write(struct.pack("<4sqqi", b"CPR1" if sidebar else b"CPF1",
                              source.stat().st_size, stream.stat().st_size, len(fonts)))
        for path in sorted(fonts):
            obj = objects[path]
            font = bytes(obj.read().m_FontData)
            start = obj.get_raw_data().find(font)
            assert start >= 0 and font[:4] == b"\0\1\0\0"
            off, length = (0, 0) if sidebar else (obj.byte_start + start, len(font))
            out.write(struct.pack("<iqiI", path, off, length, zlib.crc32(font)))
        out.write(struct.pack("<i", len(regions)))
        for (atlas_id, name), info in sorted(regions.items()):
            out.write(struct.pack("<i", atlas_id))
            put_text(out, name)
            if sidebar:
                off, stride, w, h, fmt, inline, *edges = info
                step = w*4
                block = streamed if not inline else native
                where = payload.tell() + (h-1)*step
                for y in reversed(range(h)):
                    block.seek(off-y*stride)
                    row = block.read(step)
                    if len(row) != step:
                        raise ValueError(f"Truncated original sprite {name}")
                    payload.write(row)
                info = (where, step, w, h, fmt, 1, *edges)
            out.write(struct.pack("<q13i", *info))
        out.write(struct.pack("<i", len(definitions)))
        for nodes in definitions:
            out.write(struct.pack("<i", len(nodes)))
            for parent, row, go, transform, members, button in nodes:
                out.write(struct.pack("<ii?i", parent, row, button, len(members)))
                span(out, go)
                span(out, transform)
                for kind, obj, hover, alternate in members:
                    out.write(bytes([kind]))
                    span(out, obj)
                    put_text(out, hover)
                    put_text(out, alternate)
        if sidebar:
            out.write(struct.pack("<" + "i"*len(sidebar_links), *sidebar_links))
            for source, normal, disabled in dot_names:
                out.write(struct.pack("<i", source))
                put_text(out, normal)
                put_text(out, disabled)
            header_end = out.tell()
            binary = payload.getbuffer()
            out.write(binary)
            out.seek(4)
            out.write(struct.pack("<qq", header_end, len(binary)))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("data", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--sidebar", action="store_true")
    args = parser.parse_args()
    prefab_index(args.data, args.output, args.sidebar)
