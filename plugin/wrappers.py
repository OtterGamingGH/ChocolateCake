"""Emit ARM C ABI wrappers for the managed game's imported signatures."""
import argparse,csv,re
from pathlib import Path
import pefile
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument("dll",type=Path)
parser.add_argument("out",type=Path)
parser.add_argument("--imports",type=Path,default=Path(__file__).resolve().parents[1]/"evidence/native-imports.tsv")
args=parser.parse_args()
dll,out=args.dll,args.out
symbols={s.name.decode():s.address for s in pefile.PE(str(dll)).DIRECTORY_ENTRY_EXPORT.symbols}
types=dict(IntPtr='void *',Int32='int32_t',Int64='int64_t',Single='float',Void='void')
table=args.imports
code=['#include "symbols.h"'];lookup=[]
for row in csv.DictReader(table.open(),delimiter='\t'):
    if row['module']!='PlagueExternal':continue
    name=row['entry_point']
    if name not in symbols:continue
    ret,args=re.match(r'System\.(\w+) .*?\((.*)\)',row['managed_signature']).groups()
    args=[s.split('.')[-1] for s in args.split(',') if s]
    params=','.join(types[t]+' a'+str(i) for i,t in enumerate(args))
    code.append(f'{types[ret]} cc_{name}({params})'+'{\n Cpu cpu={0}; Cpu*c=&cpu; _Alignas(16) uint8_t stack[4096]; uint8_t *sp=stack+sizeof(stack)-136;put8(sp,0);put8(c->r+OFF_RSP,(uintptr_t)sp);')
    for i,t in enumerate(args):
        slot='sp+'+str(8+i*8) if i>=4 else 'c->r+OFF_'+('XMM'+str(i) if t=='Single' else ['RCX','RDX','R8','R9'][i])
        val=('(uintptr_t)' if t=='IntPtr' else '')+f'a{i}'
        code.append(('putf' if t=='Single' else 'put8')+f'({slot},{val});')
    code.append(f'f{symbols[name]:x}(c);')
    if ret!='Void':code.append('return '+('readf(X(0))' if ret=='Single' else '(int32_t)G(RAX)')+';')
    code.append('}')
    lookup.append(f' {{"{name}",(void*)cc_{name}}},')
(out/'exports.h').write_text('\n'.join(code+['const CakeSymbol cc_plague_exports[]={']+lookup+
    [' {NULL,NULL}};', 'void *cc_plague_symbol(const char*name){',
     ' for(const CakeSymbol*s=cc_plague_exports;s->name;s++)if(!strcmp(name,s->name))return s->address;',
     ' return NULL;', '}']))
