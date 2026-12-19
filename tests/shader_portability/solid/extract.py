"""Generate exact Cg for pinned vitaGL's untextured, unlit variant."""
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
cases = {case.name: case.source for case in corpus.vitagl_cases(vitagl)}
for kind, tag in (("v","v"),("f","f")):
    with (dest / f"solid.{tag}.cg").open("x", encoding="utf-8") as file:
        file.write(cases[f"ffp_{kind}_baseline"])
