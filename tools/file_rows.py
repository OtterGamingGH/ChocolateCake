"""Cook original generated file-slot prefabs from the user's matching game."""
import struct
import sys
from pathlib import Path

from PIL import Image
import UnityPy
from prefabs import text


PREFABS = ((3487, 86234), (19701, 106179), (26608, 115600))
WINDOWS = (93340, 92121, 101210, 125909, 125782)
TABLES = (108584, 92125, 101217, 125908, 125788)


def bake(data, dest):
    objects = UnityPy.load(str(data / 'sharedassets0.assets')).assets[0].objects
    raw = lambda i: objects[i].get_raw_data()
    ref = lambda buf, off: struct.unpack_from('<q', buf, off)[0]

    regions = {}
    trees = []
    def visit(i, parent, nodes):
        go = objects[i].read()
        cs = [c.component.deref() for c in go.m_Component]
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
                n = text(z, 80)[0]
                if n in ("Biohazard", "Cure_Mode_A", "Outbreak_GameIcon"):
                    widgets.append((c.path_id, False, z))
                    continue
                atlas = ref(z, 72)
                # These empty aliases contain the real UIAtlas replacement PPtr.
                if atlas in (85224, 85244):
                    atlas = ref(raw(atlas), 56)
                if n in regions and regions[n] != atlas:
                    raise ValueError(f'conflicting row atlas for {n}')
                regions[n] = atlas
            widgets.append((c.path_id, kind == 'UILabel', z))
        nodes.append((i, parent, go, t, widgets))
        for child in t.m_Children:
            visit(child.deref().read().m_GameObject.m_PathID, i, nodes)

    for i, controller in PREFABS:
        z = raw(controller)
        links = [ref(z, p) for p in (44, 56, 68, 80, 92, 104, 128, 140, 152)]
        nodes = []
        visit(i, 0, nodes)
        if not set(links) <= {cid for _, _, _, _, ws in nodes for cid, label, _ in ws if label}:
            raise ValueError('missing serialized row label')
        trees.append((links, nodes))
    tiles = {}
    for aid in sorted(set(regions.values())):
        buf = raw(aid)
        mat, count = struct.unpack_from('<qi', buf, 36)
        pos = 48
        saved = objects[mat].read().m_SavedProperties
        image = dict(saved.m_TexEnvs)['_MainTex'].m_Texture.deref().read().image.convert('RGBA')
        for _ in range(count):
            name, pos = text(buf, pos)
            x, y, w, h, *edges = struct.unpack_from('<12i', buf, pos)
            pos += 48
            if regions.get(name) != aid:
                continue
            tile = image.crop((x, y, x + w, y + h))
            if mat in (219, 221, 223, 224):
                tile = Image.frombytes('RGBa', tile.size, tile.tobytes()).convert('RGBA')
            tiles[name] = tile, edges
    if tiles.keys() != regions.keys():
        raise ValueError(f'missing row atlas art: {set(regions) - set(tiles)}')

    # Preserve the source pixels and nine-slice borders without scaling.
    tops = [1] * 1024
    atlas = Image.new('RGBA', (1024, 512))
    packed = []
    for name, (tile, edges) in sorted(tiles.items(), key=lambda v: (-v[1][0].height, -v[1][0].width, v[0])):
        w, h = tile.size
        y, x = min((max(tops[u:u+w+2]), u) for u in range(1, 1024-w-1))
        if y + h >= atlas.height:
            raise ValueError('row atlas overflow')
        atlas.paste(tile, (x, y))
        tops[x:x+w+2] = [y+h+2]*(w+2)
        packed.append((name, x, y, w, h, *edges))
    atlas = atlas.crop((0, 0, atlas.width, 1 << (max(tops) - 1).bit_length()))
    with dest.open('wb') as f:
        def put(fmt, *v): f.write(struct.pack('<' + fmt, *v))
        def blob(val): put('I', len(val)); f.write(val)
        f.write(b"CFS1")
        # Original window table, description pane and eight label PPtrs.
        for controller, table in zip(WINDOWS, TABLES):
            z, t = raw(controller), raw(table)
            put('i', objects[ref(z, 104)].read(check_read=False).m_GameObject.m_PathID)
            put('i', ref(z, 164))
            put('8i', *(ref(z, p) for p in range(188, 273, 12)))
            put('4i', *(objects[ref(z, p)].read(check_read=False).m_GameObject.m_PathID for p in (56, 116, 128, 140)))
            put('f', struct.unpack_from('<f', t, 60)[0])
        put('2i', *atlas.size)
        f.write(atlas.tobytes())
        put('i', len(packed))
        for name, *bounds in packed:
            blob(name.encode())
            put('12i', *bounds)
        for links, nodes in trees:
            put('9i', *links)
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
    print(f'{len(trees)} original file rows, {len(packed)} regions, {dest.stat().st_size} bytes')


if __name__ == '__main__':
    bake(Path(sys.argv[1]), Path(sys.argv[2]))
