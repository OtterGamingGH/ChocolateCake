"""Generate the actual vitaGL FFP state specialization for ChocolateCake's draw_terrain."""
import importlib.util
import pathlib
import sys
sys.dont_write_bytecode=True
compiler, vitagl, out = map(pathlib.Path,sys.argv[1:])
spec=importlib.util.spec_from_file_location('real_corpus',compiler/'tools/real_corpus.py')
corpus=importlib.util.module_from_spec(spec);sys.modules[spec.name]=corpus;spec.loader.exec_module(corpus)
sh=vitagl/'source/shaders'
v=corpus.extract_raw_string(sh/'ffp_v.h','ffp_vert_src')
f=corpus.extract_raw_string(sh/'ffp_f.h','ffp_frag_src')
mod=corpus.extract_raw_string(sh/'tex_env.h','modulate_src')
out.mkdir()
for name,lit in [('sea',0),('land',1)]:
    # clips,textures,color-array,lights,lighting,shading,normalize,fixed,position-fixed,WVP-on-GPU,perspective
    (out/(name+'.v.cg')).write_text(v % (0,1,0,lit,lit,0,0,0,0,0,0))
    # helper/alpha ALWAYS/texture count/color-array/fog disabled/modulate/light count/lighting/shading/sprite/half/srgb
    (out/(name+'.f.cg')).write_text(f % (mod,7,1,0,3,0,0,lit,lit,0,0,0,0))
