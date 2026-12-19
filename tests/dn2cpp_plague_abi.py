"""Cross-check the payload aligner without local game data.

Usage: python3 tests/dn2cpp_plague_abi.py CXX ARM_VITA_CXX
"""
import importlib.util
from pathlib import Path
import subprocess
import sys
import tempfile

tool = Path(__file__).resolve().parents[1] / "tools/dn2cpp_plague_abi.py"
spec = importlib.util.spec_from_file_location("payload", tool)
abi = importlib.util.module_from_spec(spec)
spec.loader.exec_module(abi)
TYPES = {
    "totalInfected": ("int64_t", 8),
    "killedPopulation": ("int64_t", 8),
    "_controlledInfected": ("int64_t", 8),
    "currentPopulation": ("int64_t", 8),
    "originalPopulation": ("int64_t", 8),
}
preamble = """
#include <stdint.h>
#include <stddef.h>
struct Dn2CppTypeInfo {};
struct Dn2CppObject { const Dn2CppTypeInfo* type; };
inline void* dn2cpp_pinned_data_addr(Dn2CppObject* o){ return o ? o+1 : nullptr; }
"""
declarations = []
objects = []
for name, (first, offsets) in abi.RECORDS.items():
    record = [f"struct t_{name} : Dn2CppObject {{", f"    int32_t f_{first};"]
    cursor = 4
    for field, offset in sorted(offsets.items(), key=lambda p:p[1]):
        typ, size = TYPES.get(field, ("int32_t", 4))
        # Leave the last step to the compiler if it is natural 64-bit padding.
        gap = offset - ((cursor + size - 1) & ~(size - 1))
        assert gap >= 0 and gap % 4 == 0
        if gap:
            record.append(f"    int32_t fake_before_{field}[{gap//4}];")
        record.append(f"    {typ} f_{field};")
        cursor = offset + size
    objects.extend(record + ["};"])
    declarations.append(f"extern const Dn2CppTypeInfo ti_{name};")
source = preamble + "\n".join(objects+declarations) + "\n"
with tempfile.TemporaryDirectory() as work:
    root = Path(work)
    code = root / "generated_b0.cpp"
    header = root / "generated.h"
    (root / "fixture_runtime.h").write_text(preamble)
    header.write_text('#include "fixture_runtime.h"\n' + source[len(preamble):])
    code.write_text("""#include "generated.h"
// dn2cpp_pinvoke_resolve("PlagueExternal", ...).
void* game(Dn2CppObject* o) {return dn2cpp_pinned_data_addr(o);}
""")
    assert abi.apply(root) == 1
    assert abi.NEW_CALL in code.read_text() and abi.OLD_CALL not in code.read_text()
    assert abi.OLD_CALL in header.read_text()
    common = ["-std=c++17", "-Werror", "-fsyntax-only", str(code)]
    subprocess.run([sys.argv[1], *common], check=True)
    subprocess.run([sys.argv[2], "-D__vita__=1", *common], check=True)
    # Pinning at the original 4-byte header boundary is the observed failure.
    old = header.read_text()
    header.write_text(old.replace("    alignas(8)\n", ""))
    bad = subprocess.run([sys.argv[2], "-D__vita__=1", *common],
                         capture_output=True, text=True)
    assert bad.returncode and "static assertion failed" in bad.stderr
print("x64 unchanged; explicit ARM payload boundaries and known offsets verified")
