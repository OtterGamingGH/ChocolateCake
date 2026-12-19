"""Prepare map vertex buffers, material textures and PCM from the matching PC build."""
import gzip
import struct
import subprocess
import sys
from pathlib import Path

import numpy as np
import UnityPy
from offline_fsb import first_subsound_wav
from PIL import Image
from UnityPy.helpers.MeshHelper import MeshHandler
from world import matrix
from prefabs import text


def transform(node):
    return node.m_Component[0].component.deref().read()


def geometry(node):
    mesh = next(p.component.deref().read() for p in node.m_Component if p.component.deref().type.name == 'MeshFilter')
    data = MeshHandler(mesh.m_Mesh.deref().read())
    data.process()
    local = transform(node)
    world = matrix(local)
    while local.m_Father.m_PathID:
        local = local.m_Father.deref().read()
        world = matrix(local) @ world
    positions = np.asarray(data.m_Vertices)[:, :3] @ world[:3, :3].T + world[:3, 3]
    return data, positions


def title_background(assets, dest):
    objects = assets.assets[0].objects
    title = objects[9053].read()
    menu = transform(title).m_Father.deref().read().m_Father.deref().read()

    def child(parent, name):
        return next(t.deref().read() for t in parent.m_Children
                    if t.deref().read().m_GameObject.deref().peek_name() == name)

    def widget(node, script):
        for field in node.m_GameObject.deref().read().m_Component[1:]:
            obj = field.component.deref()
            if obj.type.name == 'MonoBehaviour' and obj.read(check_read=False).m_Script.deref().peek_name() == script:
                return obj.get_raw_data()
        raise ValueError(script)

    center = child(menu, 'Anchor-Center')
    panel = child(center, 'Bg_Panel')
    raw = widget(child(panel, 'Bg_Red'), 'UISprite')
    atlas_id, = struct.unpack_from('<q', raw, 72)
    sprite, _ = text(raw, 80)
    atlas = objects[atlas_id].get_raw_data()
    mat, count = struct.unpack_from('<qi', atlas, 36)
    source = dict(objects[mat].read().m_SavedProperties.m_TexEnvs)['_MainTex'].m_Texture.deref().read().image
    at = 48
    for _ in range(count):
        key, at = text(atlas, at)
        x, y, w, h = struct.unpack_from('<4i', atlas, at)
        at += 48
        if key == sprite:
            base = source.crop((x, y, x+w, y+h)).resize((960,544), Image.Resampling.LANCZOS).convert('RGBA')
            break
    else:
        raise ValueError(sprite)
    bio = widget(child(center, 'Biohazard'), 'UITexture')
    w, h = struct.unpack_from('<ii', bio, 52)
    material, = struct.unpack_from('<q', bio, 112)
    tex = dict(objects[material].read().m_SavedProperties.m_TexEnvs)['_MainTex'].m_Texture.deref().read().image
    image = tex.resize((round(w*.32),round(h*.32)),Image.Resampling.LANCZOS).convert('RGBA')
    alpha, = struct.unpack_from('<f', bio, 44)
    image.putalpha(image.getchannel('A').point(lambda a: round(a*alpha)))
    rgb=np.array(base,dtype=np.float32);y=(544-image.height)//2;x=(960-image.width)//2
    rgb[y:y+image.height,x:x+image.width,:3]+=np.array(image.getchannel('A'),dtype=np.float32)[:,:,None]/255.*np.array([201,15,51])
    base=Image.fromarray(np.minimum(255,rgb).astype('uint8'))
    with gzip.GzipFile(dest/'title.gz','wb',compresslevel=3,mtime=0) as out:
        out.write(base.tobytes())


def export(data, stage):
    dest = stage/'sce_sys/media'
    dest.mkdir(parents=True, exist_ok=True)
    scene = UnityPy.load(str(data/'level0'))
    root = next(o.read() for o in scene.objects if o.type.name == 'GameObject' and o.peek_name() == 'WorldMap')
    def children(node):
        return [t.deref().read().m_GameObject.deref().read() for t in transform(node).m_Children]
    groups = {g.m_Name:g for g in children(root)}
    points = np.concatenate([geometry(g)[1][:, :2] for g in children(groups['LowPolyCountries'])])
    lo, hi = points.min(0), points.max(0)
    scale = min(918/(hi-lo)[0], 363/(hi-lo)[1])
    names = (stage/'countries.txt').read_text().splitlines()
    batches = []
    textures = {}
    ocean = next(g for g in children(groups['Non Interactive World Geometry']) if g.m_Name == 'world_planeSea_Flow')
    seabed = next(g for g in children(groups['Non Interactive World Geometry']) if g.m_Name == 'SeaBed_Plane')
    for node in [seabed, ocean, *children(groups['Countries']), groups['Arctic_Plane'], groups['Antarctic_Plane']]:
        mesh, pos = geometry(node)
        render = next(p.component.deref().read() for p in node.m_Component if p.component.deref().type.name == 'MeshRenderer')
        country = names.index(node.m_Name)+1 if node.m_Name in names else 0
        for indices, material in zip(mesh.get_triangles(), render.m_Materials):
            mat = material.deref().read()
            props = dict(mat.m_SavedProperties.m_TexEnvs)
            slot = props.get('_FlowTexture') if node is ocean else props.get('_MainTex')
            if not slot or not slot.m_Texture.m_PathID: continue
            tex = slot.m_Texture.deref()
            if tex.path_id not in textures:
                im = tex.read().image.convert('RGBA')
                if country or node is seabed:
                    # The terrain alpha is a shader mask. Preserve its RGB even at zero alpha.
                    im = im.convert('RGB')
                im.thumbnail((1024,1024), Image.Resampling.LANCZOS)
                im = im.convert('RGBA')
                textures[tex.path_id] = (len(textures), im.transpose(Image.Transpose.FLIP_TOP_BOTTOM))
            xy = (pos[:,:2]-(hi+lo)/2)*[scale,-scale]+[480,296.5]
            uv = np.asarray(mesh.m_UV0)[:,:2]*[slot.m_Scale.x,slot.m_Scale.y]+[slot.m_Offset.x,slot.m_Offset.y]
            vertices = np.column_stack((xy,pos[:,2]*scale,uv))[np.asarray(indices).reshape(-1)].astype('<f4')
            batches.append((textures[tex.path_id][0],country,vertices))
    with gzip.GzipFile(dest/'world.gz','wb',compresslevel=3,mtime=0) as out:
        out.write(struct.pack('<4sII',b'CCM1',len(textures),len(batches)))
        for _,im in textures.values():
            out.write(struct.pack('<II',*im.size)); out.write(im.tobytes())
        for tex,country,vertices in batches:
            out.write(struct.pack('<III',tex,country,len(vertices))); out.write(vertices.tobytes())
    print('Map textures, batches, triangles:',len(textures),len(batches),sum(len(v)//3 for _,_,v in batches))
    archive = UnityPy.load(str(data/'sharedassets0.assets'))
    title_background(archive, dest)
    export_audio(data, archive, dest)


def export_audio(data, archive, dest):
    clips = {o.peek_name(): o for o in archive.assets[0].objects.values() if o.type.name == 'AudioClip'}

    def samples(name):
        clip = clips[name].read()
        ref = clip.m_Resource
        with (data/Path(ref.m_Source).name).open('rb') as source:
            source.seek(ref.m_Offset)
            encoded = source.read(ref.m_Size)
        if len(encoded) != ref.m_Size:
            raise ValueError(f'Truncated audio data for {name}')
        wav = first_subsound_wav(encoded, name, clip.m_Channels, clip.m_Frequency)
        run = subprocess.run(['ffmpeg','-loglevel','error','-i','pipe:0','-ar','48000','-ac','2',
                              '-f','s16le','pipe:1'],input=wav,stdout=subprocess.PIPE,check=True)
        return np.frombuffer(run.stdout,dtype='<i2')

    cues = {'frontend_buttonclick':'menu','evolvebutton':'evolve','devolvebutton':'devolve',
            'dna_pop_sfx':'dna_spawn','infect_pop_sfx':'infect_spawn','cure_pop_sfx':'cure_spawn',
            'start_pop':'start','dna_push_sfx':'dna','infect_push_sfx':'infect','cure_push_sfx':'cure'}
    for clip, name in cues.items():
        samples(clip).tofile(dest/(name+'.pcm'))

    # DynamicMusic.SetupSoundSources and its Update*Sound faders, in serialized order.
    # An eighth clip exists in the Simian and Necroa arrays, but has no active fader.
    banks={
        'neurax':([2263,2356,2398,2406,2400,2361,2296],[0,-3,-21,0,-4,-1,-4]),
        'necroa':([2306,2354,2267,2287,2350,2284,2388],[-2,-3,-21,-1,-7,-2,-5]),
        'simian':([2366,2392,2346,2255,2365,2321,2351],[0,-3,-21,0,-4,-1,-4]),
        'vampire':([2301,2330,2318,2390],[-2,-3,-21,0]),
        'xenolith':([2403],[0]), 'cure':([2247],[0])
    }
    for track,(ids,levels) in banks.items():
        mixed=None
        for clip,level in zip(ids,levels):
            if level==-21:continue
            name=archive.assets[0].objects[clip].peek_name()
            buf=samples(name).astype(np.float32)
            if mixed is None:mixed=np.zeros_like(buf)
            # Follow the shortest loop (the main score on Shadow Plague).
            mixed=mixed[:len(buf)]
            mixed+=buf[:len(mixed)]*np.float32((level+21)/26)
        peak=float(np.max(np.abs(mixed)))
        if peak<100:raise ValueError('Silent soundtrack '+track)
        gain=min(.82 if len(ids)==1 else .55,29000/peak)
        (mixed*gain).astype('<i2').tofile(dest/(track+'_music.pcm'))
        print(track,len(mixed)/96000,'seconds, gain',gain,flush=True)
    # DynamicMusic's standardTracks are phase-aligned 189-second loops. The
    # original UpdateStandardSound routes its faders in the order below.
    layers = [('Layer 1 - Global Ambience Birdless',-5),('Layer 2 - Human Peace',-21),
              ('Layer 3 - Human Panic',-21),('Layer 4 - Baseline Music',-4),
              ('Layer 5 - Infection',0),('Layer 6 - Cure',-6),
              ('Layer 7 - Death',0),('Layer 8 - World Awareness',-7)]
    mix = None
    for name, level in layers:
        pcm = samples(name)
        if name == 'Layer 4 - Baseline Music':
            pcm.tofile(dest/'menu_music.pcm')
        if mix is None:
            mix = np.zeros(pcm.shape, np.float32)
        if mix.shape != pcm.shape:
            raise ValueError(f'Unexpected loop length for {name}')
        mix += pcm * np.float32((level+21)/26)
    # Headroom for the simultaneous stems and live effects on the Vita.
    np.clip(mix*0.5,-32768,32767).astype('<i2').tofile(dest/'standard_music.pcm')


if __name__ == '__main__':
    export(Path(sys.argv[1]),Path(sys.argv[2]))
