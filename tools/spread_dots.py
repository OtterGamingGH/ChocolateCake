"""Pack only the matched game's original land/route germ textures and map geometry."""
import math
from pathlib import Path
import struct
import sys
import numpy as np
from PIL import Image
import UnityPy
from scene_media import geometry, transform


def palettes(scene):
    main = scene.assets[0].objects[48171]
    if main.read(check_read=False).m_Script.deref().peek_name() != 'Main':
        raise ValueError('unrecognized disease color source')
    raw = main.get_raw_data()
    at = 32
    result = []
    for group in range(7):
        count = struct.unpack_from('<I',raw,at)[0] if group != 6 else 1
        if group != 6:
            at += 4
        if count != (4 if group == 0 else 1):
            raise ValueError('unexpected disease palette count')
        for index in range(count):
            if struct.unpack_from('<I',raw,at)[0] != 3 or struct.unpack_from('<I',raw,at+52)[0] != 3:
                raise ValueError('unexpected disease palette layout')
            live = struct.unpack_from('<12f',raw,at+4)
            ratios = struct.unpack_from('<3I',raw,at+56)
            # DiseaseTrailParticles forces alpha to 1 in non-Xenolith.
            route = (*struct.unpack_from('<3f',raw,at+84),1.)
            dead = struct.unpack_from('<4f',raw,at+116)
            at += 132
            if index != 0 or group == 5:  # no local multiplayer or Cure colors needed
                continue
            if not (0 < sum(ratios) < 1000 and all(0 <= c <= 1 for c in (*live,*dead,*route))):
                raise ValueError('malformed original disease palette')
            def rgba(values):
                return bytes(int(c*255+.5) for c in values)
            result.append(rgba(live)+struct.pack('<3I',*ratios)+rgba(dead)+rgba(route))
    return b''.join(result)


def bake(data, stage):
    scene = UnityPy.load(str(data/'level0'))
    root = next(r.read() for r in scene.objects
                if r.type.name == 'GameObject' and r.peek_name() == 'WorldMap')

    def kids(node):
        return [r.deref().read().m_GameObject.deref().read() for r in transform(node).m_Children]

    groups = {g.m_Name:g for g in kids(root)}
    points = np.concatenate([geometry(g)[1][:,:2] for g in kids(groups['LowPolyCountries'])])
    bounds = np.ptp(points, axis=0)
    scale = min(918/bounds[0], 363/bounds[1])
    countries = (stage/'countries.txt').read_text().splitlines()
    if not 0 < len(countries) < 240 or not 1 <= scale <= 200:
        raise ValueError('unsupported original Classic map')
    original = {g.m_Name:g for g in kids(groups['Countries'])}
    areas = [0.] * 256
    for i, name in enumerate(countries, 1):
        # CountryView.Awake selects the MeshFilter, Initialise reads the
        # corresponding renderer's world-space X/Y bounds, scaled by 25^2.
        extent = np.ptp(geometry(original[name])[1][:,:2], axis=0)
        areas[i] = float(extent[0]*extent[1]*625)
        if not math.isfinite(areas[i]) or not 0 < areas[i] < 100000000:
            raise ValueError('invalid collider bounds for '+name)

    assets = UnityPy.load(str(data/'sharedassets0.assets')).assets[0].objects
    prefab = assets[85181]
    if prefab.read(check_read=False).m_Script.deref().peek_name() != 'InfectionParticleSystem':
        raise ValueError('unrecognized land particle prefab')
    raw = prefab.get_raw_data()
    minimum, maximum = struct.unpack_from('<ff', raw, 116)
    if not 0 < minimum <= maximum <= 1:
        raise ValueError('invalid original germ size range')
    atlas = Image.new('RGBA',(128,64))
    for j, (field, label) in enumerate(((148,'partcle_germ_cell'), (160,'partcle_germ_cell_02'))):
        file_id, path_id = struct.unpack_from('<iq', raw, field)
        if file_id != 0 or assets[path_id].peek_name() != label:
            raise ValueError('unrecognized infection prefab image')
        original_image = assets[path_id].read().image.convert('RGBA')
        if original_image.size != (64,64):
            raise ValueError('unexpected original germ dimensions')
        atlas.paste(original_image, (j*64,0))
    output = stage/'sce_sys/media/spread-dots.bin'
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_bytes(struct.pack('<4s3f256f', b'CCD2',scale,minimum,maximum,*areas)
                       + atlas.tobytes() + palettes(scene))
    print(f'Baked {len(countries)} exact collider areas and original germ stamps ({scale:.3f}px/world unit).')

if __name__ == '__main__':
    bake(Path(sys.argv[1]), Path(sys.argv[2]))
