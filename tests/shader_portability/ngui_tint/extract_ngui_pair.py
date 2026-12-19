"""Generate exact Cg for the configured vitaGL 76f43e6 textured-color FFP variant."""
import importlib.util
from pathlib import Path
import sys

sys.dont_write_bytecode = True
compiler, vitagl, dest = map(Path, sys.argv[1:])
spec = importlib.util.spec_from_file_location("real_corpus", compiler / "tools/real_corpus.py")
corpus = importlib.util.module_from_spec(spec)
sys.modules[spec.name] = corpus
spec.loader.exec_module(corpus)
dest.mkdir(exist_ok=True)
vertex = next(case.source for case in corpus.vitagl_cases(vitagl)
              if case.name == "ffp_v_texture1")
assert vertex.count("#define has_colors 0") == 1
vertex = vertex.replace("#define has_colors 0", "#define has_colors 1")
shaders = vitagl / "source/shaders"
helper = corpus.extract_raw_string(shaders / "tex_env.h", "modulate_src")
frag = corpus.extract_raw_string(shaders / "ffp_f.h", "ffp_frag_src") % (
    helper, 7, 1, 1, 3, 0, 0, 0, 0, 0, 0, 0, 0,
)
(dest / "ngui.v.cg").write_text(vertex, encoding="utf-8")
(dest / "ngui.f.cg").write_text(frag, encoding="utf-8")
