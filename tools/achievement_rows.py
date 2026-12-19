"""Cook the original achievement row and its one missing region for the launcher."""
import struct
import sys
from pathlib import Path

from PIL import Image
import UnityPy
from prefabs import text


def bake(data, dest):
    objects = UnityPy.load(str(data / 'sharedassets0.assets')).assets[0].objects
    raw = lambda i: objects[i].get_raw_data()
    ref = lambda buf, off: struct.unpack_from('<q', buf, off)[0]
    owner = lambda i: objects[i].read(check_read=False).m_GameObject.m_PathID

    screen = raw(105154)
    row_controller = ref(screen, 92)
    bar = raw(ref(screen, 116))
    panel = raw(124178)
    links = (
        owner(ref(screen, 56)), owner(ref(screen, 68)), owner(ref(screen, 80)),
        owner(ref(screen, 104)), owner(ref(screen, 116)), ref(bar, 40), ref(bar, 52),
        owner(124178), owner(115452), owner(126473), ref(raw(116020), 40), ref(raw(132840), 40),
    )
    nodes, sprites = [], {}

    def visit(i, parent):
        go = objects[i].read()
        cs = [q.component.deref() for q in go.m_Component]
        t = cs[0].read()
        widgets = []
        for c in cs[1:]:
            if c.type.name != 'MonoBehaviour':
                continue
            kind = c.read(check_read=False).m_Script.deref().peek_name()
            if kind not in ('UISprite', 'UILabel'):
                continue
            z = c.get_raw_data()
            if kind == 'UISprite':
                name = text(z, 80)[0]
                sprites[name] = ref(z, 72)
            widgets.append((c.path_id, kind == 'UILabel', z))
        nodes.append((i, parent, go, t, widgets))
        for child in t.m_Children:
            visit(child.deref().read().m_GameObject.m_PathID, i)

    visit(owner(row_controller), 0)
    # The pinned 58-tree base archive already has the frame and lock.
    # Do not export the rest of the original atlas or modify that archive.
    thumb = 'MP_Scrollbar_Thumb'
    if set(sprites) != {'Dec_Frame_White_01', thumb, 'Locked_Icon'}:
        raise ValueError('Unexpected original achievement row sprite set')
    z = raw(sprites[thumb])
    material, n = struct.unpack_from('<qi', z, 36)
    info = objects[material].read().m_SavedProperties
    p = 48
    for _ in range(n):
        name, p = text(z, p)
        x, y, w, h, *edges = struct.unpack_from('<12i', z, p)
        p += 48
        if name == thumb:
            if (w, h) != (8, 8):
                raise ValueError('unexpected original achievement crop')
            source = dict(info.m_TexEnvs)['_MainTex'].m_Texture.deref().read().image
            tile = source.crop((x, y, x + w, y + h)).convert('RGBA')
            if material in (219, 221, 223, 224):
                tile = Image.frombytes('RGBa', tile.size, tile.tobytes()).convert('RGBA')
            break
    else:
        raise ValueError('Missing original achievement crop')
    with dest.open('wb') as f:
        def put(fmt, *v): f.write(struct.pack('<' + fmt, *v))
        def blob(val): put('I', len(val)); f.write(val)
        f.write(b'CAW1')
        put('12i', *links)
        put('3f', *(struct.unpack_from('<f', panel, p)[0] for p in (124, 132, 140)))
        put('10i', w, h, *edges[:8])
        f.write(tile.tobytes())
        put('4i', *(ref(raw(row_controller), p) for p in (36, 48, 60, 72)))
        put('i', len(nodes))
        for i, parent, go, tr, widgets in nodes:
            put('ii?', i, parent, go.m_IsActive)
            blob(go.m_Name.encode())
            for v in (tr.m_LocalPosition, tr.m_LocalScale, tr.m_LocalRotation):
                put('3f', v.x, v.y, v.z)
            put('f', tr.m_LocalRotation.w)
            put('i', len(widgets))
            for cid, label, z in widgets:
                put('i?', cid, label)
                blob(z)
    print(f'Original achievement row, one {w} × {h} region, {dest.stat().st_size} bytes')


if __name__ == '__main__':
    bake(Path(sys.argv[1]), Path(sys.argv[2]))
