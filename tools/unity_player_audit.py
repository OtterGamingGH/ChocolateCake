"""List native Unity bindings in the supplied Win64 player. Requires pefile.
Use --decompile with angr for bounded, best-effort local pseudocode.
"""
import argparse,hashlib,struct
from pathlib import Path
import pefile
cli=argparse.ArgumentParser(description=__doc__)
cli.add_argument('player',type=Path)
cli.add_argument('--decompile',action='store_true')
cli.add_argument('--ui',action='store_true',help='Inspect transform, UI, camera and font entry points')
cli.add_argument('--select',help='Filter binding names by Python regular expression')
args=cli.parse_args()
if hashlib.sha256(args.player.read_bytes()).hexdigest()!='35f489b6a7753d536ce2e7b1bd1f729afb8b4e70b43caaa01af03d1c20f64d6c':
    cli.error('This table layout is specific to the audited Windows UnityPlayer.dll')
pe=pefile.PE(str(args.player),fast_load=True)
d=pe.get_memory_mapped_image()
base=pe.OPTIONAL_HEADER.ImageBase
def entry(at,i):
    return struct.unpack_from('<Q',d,at+8*i)[0]-base
wanted={'get_anyKey','get_anyKeyDown','GetKeyDownInt','GetKeyUpInt','get_deltaTime','get_unscaledDeltaTime','get_activeSelf_Injected','get_activeInHierarchy_Injected','get_localPosition_Injected'}
if args.decompile:
    import angr
    p=angr.Project(str(args.player),auto_load_libs=False)
for names,methods,count in [(0x1d24480,0x1d1c860,3972),(0x1d65f30,0x1d65c80,86)]:
    for i in range(count):
        off=entry(names,i)
        name=d[off:d.index(b'\0',off)].decode()
        if args.select:
            import re
            if not re.search(args.select,name):continue
        elif args.ui:
            if not name.startswith(('UnityEngine.Transform::','UnityEngine.RectTransform::','UnityEngine.Camera::','UnityEngine.Font::','UnityEngine.AnimationCurve::','UnityEngine.Screen::')):continue
        elif name.split('::')[-1] not in wanted and name not in ('UnityEngine.Screen::get_width','UnityEngine.Screen::get_height'):continue
        rva=entry(methods,i)
        target=rva
        # Short wrappers for curve evaluation and texture setters clear
        # an extra native argument before the tail call.
        if d[rva:rva+4] in (b'\x45\x33\xc0\xe9',b'\x45\x33\xc9\xe9',
                          b'\x45\x31\xc0\xe9',b'\x45\x31\xc9\xe9'):
            target+=3
        if d[target]==0xe9:
            target+=5+struct.unpack_from('<i',d,target+1)[0]
        print(name,hex(rva),'body',hex(target),flush=True)
        if not args.decompile:continue
        try:
            a=p.loader.main_object.mapped_base+target
            cfg=p.analyses.CFGFast(regions=[(a,a+0x100)],function_starts=[a],normalize=True,resolve_indirect_jumps=False,force_smart_scan=False,force_complete_scan=False,data_references=False)
            dec=p.analyses.Decompiler(cfg.kb.functions[a],cfg=cfg.model)
            print(dec.codegen.text if dec.codegen else 'No pseudocode',flush=True)
        except Exception as e:
            print('Analysis failed',e,flush=True)
