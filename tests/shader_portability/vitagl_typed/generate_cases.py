"""Generate the sampled exact vitaGL variants and two singleton specializations."""
import importlib.util
import pathlib
import sys
sys.dont_write_bytecode = True

open_src, vitagl, out = map(pathlib.Path, sys.argv[1:])
spec = importlib.util.spec_from_file_location('open_shader_corpus', open_src / 'tools/real_corpus.py')
corpus = importlib.util.module_from_spec(spec)
sys.modules[spec.name] = corpus
spec.loader.exec_module(corpus)
exact = out / 'exact-cg'
scoped = out / 'scoped-cg'
exact.mkdir()
scoped.mkdir()
cases = {c.name: c.source for c in corpus.vitagl_cases(vitagl)}
frag = vitagl / 'source/shaders/ffp_f.h'
modulate = corpus.extract_raw_string(vitagl / 'source/shaders/tex_env.h', 'modulate_src')
cases['ngui_texture1_color'] = corpus.extract_raw_string(frag, 'ffp_frag_src') % (
    modulate, 7, 1, 1, 3, 0, 0, 0, 0, 0, 0, 0, 0
)
assert len(cases) == 25
for name, source in cases.items():
    (exact / (name + '.cg')).write_text(source, encoding='utf-8')

# Applies only to these one-texture programs. Uniform and sampler names stay
# intact, as do the transform and texel/tint calculations. Multi-texture cases
# deliberately keep their original array indexing.
for name in ['ffp_v_texture1', 'ffp_f_texture1', 'ngui_texture1_color']:
    src = cases[name]
    if name.startswith('ffp_v'):
        assert src.count('uniform float4x4 Ktexmat[num_textures],') == 1
        src = src.replace('uniform float4x4 Ktexmat[num_textures],',
                          'uniform float4x4 Ktexmat,').replace('Ktexmat[0]', 'Ktexmat')
    else:
        assert src.count('uniform sampler2D tex[num_textures],') == 1
        src = src.replace('uniform sampler2D tex[num_textures],',
                          'uniform sampler2D tex,').replace('pass0_func(tex[0],', 'pass0_func(tex,')
    (scoped / (name + '.cg')).write_text(src, encoding='utf-8')
