"""Write just the generated fixture body and its three direct native imports."""
from pathlib import Path
import re
import sys

root = Path(sys.argv[1])
pattern = re.compile(r'^int32_t (Fixture_Main_[^(]+)\(\)\n\{.*?^\}', re.M | re.S)
bodies = [m for f in root.glob('*.cpp') for m in pattern.finditer(f.read_text())]
declarations = [line.replace('DN2CPP_PINVOKE_ASM(', 'asm(')
                for line in (root / 'generated.h').read_text().splitlines()
                if line.startswith('extern "C"') and 'DN2CPP_PINVOKE_ASM(' in line]
if len(bodies) != 1 or len(declarations) != 3:
    raise SystemExit('Unexpected fixture body or imports')
entry = bodies[0][1]
Path(sys.argv[2]).write_text('#include <cstdint>\n' + '\n'.join(declarations) + '\n' +
                             bodies[0][0] + f'\nint cc_fixture_entry() {{ return {entry}(); }}\n')
