"""Build the Vita install pair from one stage without packing user files."""
from pathlib import Path
import argparse, hashlib, json, math, os, struct, tempfile, zipfile
from data_pack import COOKED

VERSION='01.25'
# Native-only revisions can reuse the previous data pack. The full manifest
# digest still changes if any managed code, audio or artwork changes.
DATA_VERSION='01.25'
VITA_FILES=('eboot.bin','sce_sys/param.sfo','sce_sys/icon0.png','sce_sys/pic0.png',
            'sce_sys/livearea/contents/template.xml','sce_sys/livearea/contents/bg0.png',
            'sce_sys/livearea/contents/startup.png','sce_sys/trophy/CHOC00001_01/TROPHY.TRP','sce_sys/trophy/CHOC00001_02/TROPHY.TRP')

OPEN_CODEC = 'modules/open_intro_codec.suprx'
OPEN_CODEC_NOTICES = ('LICENSE-FFmpeg-LGPL-2.1.txt','NOTICE-FFmpeg.txt')
WORLD_PORTRAIT = 'media/world-portrait.rgba'
FILE_ROWS = 'frontend/file-rows.bin'
ACHIEVEMENT_ROWS = 'frontend/achievements.bin'
TITLE_SIDEBAR = 'frontend/title-sidebar.bin'
AUTOPAUSE = 'frontend/auto-pause.bin'
OFFICIAL_SCENARIOS = 'frontend/official-scenarios.bin'
SPREAD_DOTS = 'media/spread-dots.bin'
SPREAD_DOTS_HEAD = struct.Struct('<4s3f256f')
SPREAD_DOTS_PALETTES = SPREAD_DOTS_HEAD.size + 128*64*4
SPREAD_DOTS_SIZE = SPREAD_DOTS_PALETTES + 6*32

def validate_spread_dots(raw):
    if len(raw) != SPREAD_DOTS_SIZE:
        raise ValueError('Unexpected spread sprite payload length')
    magic, scale, low, high, *area = SPREAD_DOTS_HEAD.unpack_from(raw)
    if (magic != b'CCD2' or not all(math.isfinite(x) for x in (scale, low, high, *area))
        or not 1 <= scale <= 200 or not 0 < low <= high <= 1
        or area[0] != 0 or any(not 0 <= x < 100000000 for x in area) or not any(area)):
        raise ValueError('Invalid spread sprite metadata')
    for i in range(6):
        ratios = struct.unpack_from('<3I', raw, SPREAD_DOTS_PALETTES + 32*i + 12)
        if not any(ratios) or max(ratios) > 1000:
            raise ValueError('Invalid spread sprite palette weights')

def validate_file_rows(raw):
    # Five controller records precede the fixed-width local atlas.
    head = 4+5*(2+8+4+1)*4
    if not head+8 < len(raw) <= 2200000 or raw[:4]!=b'CFS1':
        raise ValueError('Invalid file-slot companion')
    width,height=struct.unpack_from('<2I',raw,head)
    if width != 1024 or height not in (1,2,4,8,16,32,64,128,256,512):
        raise ValueError('Invalid file-slot atlas dimensions')
    count_pos=head+8+width*height*4
    if count_pos+4 >= len(raw) or not 1 <= struct.unpack_from('<I',raw,count_pos)[0] <= 16:
        raise ValueError('Invalid file-slot atlas payload')

def validate_achievement_rows(raw):
    head = 4+(12+3)*4
    if not head+40+8*8*4+20 < len(raw) <= 16384 or raw[:4]!=b'CAW1':
        raise ValueError('Invalid achievement companion')
    if struct.unpack_from('<2I',raw,head)!=(8,8):
        raise ValueError('Invalid achievement crop dimensions')

def validate_title_sidebar(raw):
    if not 24 <= len(raw) <= 4500000:
        raise ValueError('Invalid title sidebar length')
    magic, index_end, payload=struct.unpack_from('<4sqq',raw)
    if magic!=b'CPR1' or not 24 <= index_end <= 65536 or payload<=0 or index_end+payload!=len(raw):
        raise ValueError('Invalid title sidebar framing')

def validate_autopause(raw):
    if not 4+40+61*47*4 < len(raw) <= 32768 or raw[:4]!=b'COP1':
        raise ValueError('Invalid AutoPause companion')
    if struct.unpack_from('<2I',raw,4)!=(61,47):
        raise ValueError('Invalid AutoPause crop dimensions')

def validate_official_scenarios(raw):
    atlas_offset=4+(8+11+7+3)*4
    if not atlas_offset+8 < len(raw) <= 5000000 or raw[:4]!=b'COS1':
        raise ValueError('Invalid Official Scenarios companion')
    width,height=struct.unpack_from('<2I',raw,atlas_offset)
    if width!=1024 or height not in (1,2,4,8,16,32,64,128,256,512,1024,2048):
        raise ValueError('Invalid Official Scenarios atlas dimensions')
    count_pos=atlas_offset+8+width*height*4
    if count_pos+4>=len(raw) or not 1<=struct.unpack_from('<I',raw,count_pos)[0]<=32:
        raise ValueError('Invalid Official Scenarios atlas payload')

def optional_launch_media(stage):
    # This file is regenerated from the player's own game by the patcher.
    # App-local placement keeps old external pack fingerprints compatible.
    media={}
    spread = stage/'sce_sys'/SPREAD_DOTS
    if spread.exists() or spread.is_symlink():
        if spread.is_symlink() or not spread.is_file() or spread.stat().st_size != SPREAD_DOTS_SIZE:
            raise ValueError('Invalid staged spread sprite file')
        validate_spread_dots(spread.read_bytes())
        media[SPREAD_DOTS]=spread
    portrait=stage/'sce_sys'/WORLD_PORTRAIT
    if portrait.exists() or portrait.is_symlink():
        if portrait.is_symlink() or not portrait.is_file() or portrait.stat().st_size != 80*80*4:
            raise ValueError('Invalid staged World portrait')
        media[WORLD_PORTRAIT]=portrait
    rows=stage/'sce_sys'/FILE_ROWS
    if rows.exists() or rows.is_symlink():
        if rows.is_symlink() or not rows.is_file() or rows.stat().st_size>2200000:
            raise ValueError('Invalid staged file-slot companion')
        validate_file_rows(rows.read_bytes())
        media[FILE_ROWS]=rows
    awards=stage/'sce_sys'/ACHIEVEMENT_ROWS
    if awards.exists() or awards.is_symlink():
        if awards.is_symlink() or not awards.is_file() or awards.stat().st_size>16384:
            raise ValueError('Invalid staged achievement companion')
        validate_achievement_rows(awards.read_bytes())
        media[ACHIEVEMENT_ROWS]=awards
    side=stage/'sce_sys'/TITLE_SIDEBAR
    if side.exists() or side.is_symlink():
        if side.is_symlink() or not side.is_file() or side.stat().st_size>4500000:
            raise ValueError('Invalid staged title sidebar')
        validate_title_sidebar(side.read_bytes())
        media[TITLE_SIDEBAR]=side
    auto=stage/'sce_sys'/AUTOPAUSE
    if auto.exists() or auto.is_symlink():
        if auto.is_symlink() or not auto.is_file() or auto.stat().st_size>32768:
            raise ValueError('Invalid staged AutoPause companion')
        validate_autopause(auto.read_bytes())
        media[AUTOPAUSE]=auto
    official=stage/'sce_sys'/OFFICIAL_SCENARIOS
    if official.exists() or official.is_symlink():
        if official.is_symlink() or not official.is_file() or official.stat().st_size>5000000:
            raise ValueError('Invalid staged Official Scenarios companion')
        validate_official_scenarios(official.read_bytes())
        media[OFFICIAL_SCENARIOS]=official
    return media

def launcher_entries(stage):
    entries={name:stage/name for name in VITA_FILES}
    entries.update(optional_launch_media(stage))
    module=stage/OPEN_CODEC
    if module.exists() or module.is_symlink():
        for name in (OPEN_CODEC,*OPEN_CODEC_NOTICES):
            path=stage/name
            if (path.is_symlink() or not path.is_file() or
                not 0 < path.stat().st_size < 4*1024*1024):
                raise ValueError('Missing or invalid app-local decoder component '+name)
            entries[name]=path
        with module.open('rb') as binary:
            if binary.read(4)!=b'SCE\0':
                raise ValueError('Invalid app-local decoder binary')
    return entries

def sha(path):
    with path.open('rb') as f:
        return hashlib.file_digest(f,'sha256').hexdigest()

def content(stage):
    """Only take staged build outputs. Never walk ux0 or the PC installation."""
    result={}
    def add(key,p):
        if not p.is_file() or p.is_symlink() or p.stat().st_size==0:
            raise ValueError(f'Invalid external file {p}')
        if key in result or '..' in key.split('/') or ':' in key or '\\' in key:
            raise ValueError(f'Unsafe or duplicate path {key}')
        result[key]=p
    def tree(folder,target):
        for f in sorted(folder.rglob('*')):
            if f.is_file():add(target+'/'+f.relative_to(folder).as_posix(),f)
    for name in COOKED:add('Content/'+name,stage/name)
    compact=stage/'vita-compact'
    for name in ('sharedassets0.assets','sharedassets0.assets.resS'):
        key='PlagueIncEvolved_Data/'+name
        add('Content/'+key,compact/'data'/key)
    for group in ('media','frontend'):
        folder=stage/'sce_sys'/group
        for f in sorted(folder.rglob('*')):
            if not f.is_file():continue
            key=f.relative_to(stage/'sce_sys').as_posix()
            if key in (SPREAD_DOTS,WORLD_PORTRAIT,FILE_ROWS,ACHIEVEMENT_ROWS,TITLE_SIDEBAR,AUTOPAUSE,OFFICIAL_SCENARIOS):continue
            if key=='frontend/prefabs.bin':f=compact/'sce_sys'/key
            add('Content/'+key,f)
    for group in ('Managed','lib','etc'):tree(stage/group,'Runtime/'+group)
    tree(stage/'licenses','licenses')
    for key in ('Content/frontend/controllers.bin','Content/frontend/prefabs.bin',
                'Runtime/Managed/Flow.dll','Content/media/flow.bin','Content/media/cloud.rgba','Content/media/ocean.rgba',
                'Content/frontend/ngui.bin','Content/media/world.gz','Content/media/routes.bin','Content/media/intro.mp4',
                'Runtime/Managed/Player.exe','Runtime/Managed/ChocolateCake.dll',
                'Runtime/Managed/Assembly-CSharp.dll','Runtime/lib/mono/4.5/mscorlib.dll',
                'Runtime/etc/mono/config','licenses/Mono-LICENSE','licenses/vitaGL-COPYING'):
        if key not in result:raise ValueError('Missing '+key)
    for score in ('standard','neurax','necroa','vampire','cure','xenolith','simian','menu'):
        if f'Content/media/{score}_music.pcm' not in result:raise ValueError('Missing score '+score)
    sizes=tuple(result['Content/PlagueIncEvolved_Data/'+x].stat().st_size
                for x in ('sharedassets0.assets','sharedassets0.assets.resS'))
    with result['Content/frontend/prefabs.bin'].open('rb') as f:
        if struct.unpack('<4sqq',f.read(20))!=(b'CPF1',*sizes):
            raise ValueError('Prefab index and compact streams disagree')
    return dict(sorted(result.items()))

def manifest(files):
    return ''.join(f'{sha(f)}  {key}\n' for key,f in files.items()).encode('utf-8')

def pack_id(man):
    return (DATA_VERSION+' '+hashlib.sha256(man).hexdigest()+'\n').encode('ascii')

def header(files,man):
    lines=['// Generated from the matching external data pack.',
           'static const char cc_pack_id[] = '+json.dumps(pack_id(man).decode())+';',
           'static const struct cc_entry cc_data[]={']
    for key,f in files.items():
        if not key.startswith('licenses/'):
            lines.append('    { EVOLVED_DATA '+json.dumps('/'+key)+', '+str(f.stat().st_size)+'u },')
    return '\n'.join(lines+['};',''])

def check_sfo(raw):
    magic,_,keys,values,count=struct.unpack_from('<4sIIII',raw)
    if magic!=b'\x00PSF' or count>128:raise ValueError('Invalid param.sfo')
    fields={}
    for i in range(count):
        key,fmt,size,limit,pos=struct.unpack_from('<HHIII',raw,20+i*16)
        name=raw[keys+key:raw.index(b'\0',keys+key)].decode()
        if fmt==0x204:fields[name]=raw[values+pos:values+pos+size].rstrip(b'\0').decode()
    for key,value in dict(TITLE='Plague Inc : Evolved',STITLE='Plague Inc : Evolved',TITLE_ID='CHOC00001',APP_VER=VERSION).items():
        if fields.get(key)!=value:raise ValueError(f'Unexpected SFO {key} {fields.get(key)!r}')
    print('SFO verified',fields['TITLE'],fields['STITLE'],fields['TITLE_ID'],fields['APP_VER'])

def package(stage,build,vpk,data):
    launcher=launcher_entries(stage)
    files=content(stage)
    man=manifest(files)
    if (build/'cc_data_list.h').read_text()!=header(files,man):
        raise ValueError('Data changed during compilation. Rebuild the native launcher.')
    check_sfo((stage/'sce_sys/param.sfo').read_bytes())
    if vpk.resolve()==data.resolve():raise ValueError('Choose distinct outputs')
    for out in (vpk,data):
        if out.exists():raise FileExistsError(out)
        out.parent.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(dir=vpk.parent) as vd, tempfile.TemporaryDirectory(dir=data.parent) as dd:
        vp,dp=Path(vd)/'launcher.vpk',Path(dd)/'data.zip'
        with zipfile.ZipFile(vp,'w',zipfile.ZIP_DEFLATED) as z:
            for name,src in launcher.items():z.write(src,name)
        with zipfile.ZipFile(dp,'w',zipfile.ZIP_DEFLATED,compresslevel=4) as z:
            for name,src in files.items():z.write(src,'Evolved/'+name)
            z.writestr('Evolved/Content/pack.id',pack_id(man))
            z.writestr('Evolved/files.sha256',man)
        with zipfile.ZipFile(vp) as z:
            if z.testzip() or sorted(z.namelist())!=sorted(launcher):raise ValueError('Invalid VPK')
            for name in set(launcher)-set(VITA_FILES):
                if z.read(name)!=launcher[name].read_bytes():raise ValueError('Mismatched VPK media '+name)
        with zipfile.ZipFile(dp) as z:
            if z.read('Evolved/files.sha256')!=man or z.read('Evolved/Content/pack.id')!=pack_id(man):
                raise ValueError('Manifest mismatch')
            for line in man.decode().splitlines():
                digest,name=line.split('  ',1)
                with z.open('Evolved/'+name) as f:
                    if hashlib.file_digest(f,'sha256').hexdigest()!=digest:raise ValueError(name)
        os.replace(dp,data)
        os.replace(vp,vpk)
    for p in (vpk,data):print(p.name,p.stat().st_size,sha(p))
    print(len(files),'external payload files verified')

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('stage',type=Path)
    parser.add_argument('build',type=Path)
    parser.add_argument('--pack',nargs=2,type=Path,metavar=('VPK','DATA_ZIP'))
    args=parser.parse_args()
    if args.pack:
        package(args.stage,args.build,*args.pack)
    else:
        files=content(args.stage)
        (args.build/'cc_data_list.h').write_text(header(files,manifest(files)))
        print(VERSION)
