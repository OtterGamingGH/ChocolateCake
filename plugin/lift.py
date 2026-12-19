"""Ahead-of-time translate only the functions of the supplied single-player game DLL.
Requires pefile, capstone 5 and pypcode 4.1. Generated files belong in the build tree.
"""
import argparse, csv, hashlib
from pathlib import Path
import capstone as cs, pefile, pypcode as pc

BASE=0x180000000
FIRST,END=0x1000,0xe144
CRT={0x216b0:'pow',0x20e90:'floorf',0x13e40:'round',0x20dd0:'floor',0x1eac0:'ceil',
     0x21ec0:'powf',0x214e0:'logf',0x21120:'log10f',0x2970:'format',0xe160:'cookie'}
T={n:f'uint{8*n}_t' for n in (1,2,4,8)}
def imm(x):return f'UINT64_C({hex(x & ((1<<64)-1))})'
def run(dll,out,imports=None):
    pin=(Path(__file__).resolve().parents[1]/'evidence/input-sha256.txt').read_text()
    hashes={path:digest for digest,path in (line.split("  ",1) for line in pin.splitlines())}
    if hashlib.sha256(dll.read_bytes()).hexdigest()!=hashes["Plugins/x86_64/PlagueExternal.dll"]:
        raise ValueError("Single-player plugin differs from the supported build")
    pe=pefile.PE(str(dll)); image=pe.get_memory_mapped_image()
    exports={s.address:s.name.decode() for s in pe.DIRECTORY_ENTRY_EXPORT.symbols}
    ctx=pc.Context('x86:LE:64:default'); md=cs.Cs(cs.CS_ARCH_X86,cs.CS_MODE_64); md.detail=True
    ins={i.address-BASE:i for i in md.disasm(image[FIRST:END],BASE+FIRST)}
    if imports is None:
        imports=Path(__file__).resolve().parents[1]/"evidence/native-imports.tsv"
    with imports.open() as f:
        names={r["entry_point"] for r in csv.DictReader(f,delimiter="\t") if r["module"]=="PlagueExternal"}
    targets={rva for rva,name in exports.items() if name in names}
    for i in ins.values():
        if i.mnemonic=='call' and i.operands[0].type==cs.CS_OP_IMM:
            a=i.operands[0].imm-BASE
            if FIRST<=a<END and a not in CRT and not 0x2960<=a<0x29d0:targets.add(a)
    out.mkdir(exist_ok=True,parents=True)
    with (out/'image.h').open('w') as f:
        f.write('static uint8_t data[0x10000]={\n')
        # Preserve the original little-endian floating constants, strings, cookie and callback slots.
        for a in range(0x2c4d0,0x35b88,16):
            data=image[a:a+16]
            if any(data):f.write(f'[{a-0x2c000}]='+','.join(map(str,data))+',\n')
        f.write('};\n')
        for name in ['RAX','RSP','RCX','RDX','R8','R9']+[f'XMM{x}' for x in range(4)]:
            f.write(f'#define OFF_{name} {ctx.registers[name].offset}\n')
    lines=['#include "machine.h"','#include "image.h"','#include "abi.h"']
    lines.extend(f'static void f{a:x}(Cpu*c);' for a in sorted(targets))
    for a in sorted(targets):
        todo=[a]; done=set(); body=[]
        while todo:
            ip=todo.pop()
            while ip not in done:
                done.add(ip); i=ins[ip]; end=ip+i.size
                if i.mnemonic in ('int3','nop') and i.mnemonic!='nop':raise ValueError(hex(ip))
                ops=[op for op in ctx.translate(bytes(i.bytes),base_address=BASE+ip).ops if op.opcode.name!='IMARK']
                local={}
                # Preserve overlapping Sleigh temporary varnodes within each instruction.
                used=sorted((v.offset,v.offset+v.size) for op in ops for v in list(op.inputs)+([op.output] if op.output else []) if v.space.name=='unique')
                merged=[]
                for l,h in used:
                    if merged and l<=merged[-1][1]:merged[-1][1]=max(merged[-1][1],h)
                    else:merged.append([l,h])
                count=0
                for l,h in merged:
                    for off in range(l,h):local[off]=count+off-l
                    count+=h-l
                def loc(v):
                    space=v.space.name;o=v.offset
                    if space=='register':
                        assert o+v.size<=8192
                        return f'c->r+{o}'
                    if space=='unique':return f't+{local[o]}'
                    if space=='ram':
                        assert 0x2c000<=o-BASE<0x3c000,hex(o)
                        return f'data+{o-BASE-0x2c000}'
                    raise ValueError(space)
                def get(v,typ=''):
                    # A zero immediate in INT_SLESS must be signed too. Otherwise
                    # C promotes a negative register to uint64_t before the comparison.
                    if v.space.name=='const':
                        literal=imm(v.offset)
                        return f'((int{v.size*8}_t){literal})' if typ=='s' else literal
                    exp=f'read{typ if typ in ("f","d") else v.size}({loc(v)})'
                    if typ=='s':return f'((int{v.size*8}_t){exp})'
                    return exp
                body.append(f'L{ip:x}: {{ /* {i.mnemonic} {i.op_str} */')
                if count:body.append(f'uint8_t t[{count}];')
                jump=False
                for j,op in enumerate(ops):
                    k=op.opcode.name;v=op.inputs;o=op.output
                    def x(n=0,typ=''):return get(v[n],typ)
                    def fl(n):return x(n,'f' if v[n].size==4 else 'd')
                    def addr(n):return f'address({x(n)})'
                    def put(expr,typ=None):
                        body.append(f'put{typ or o.size}({loc(o)},{expr});')
                    if k=='COPY':put(x())
                    elif k=='LOAD':put(f'read{o.size}({addr(1)})')
                    elif k=='STORE':body.append(f'put{v[2].size}({addr(1)},{x(2)});')
                    elif k in ('BRANCH','CBRANCH'):
                        if v[0].space.name=='const':
                            dest=j+int.from_bytes(v[0].offset.to_bytes(8,'little'), 'little',signed=True)
                            label=f'I{ip:x}_{dest}'
                        else:
                            dest=v[0].offset-BASE;label=f'L{dest:x}';todo.append(dest)
                        body.append((f'if({x(1)}) ' if k=='CBRANCH' else '')+f'goto {label};')
                        if k=='BRANCH' and v[0].space.name=='ram':jump=True
                    elif k in ('CALL','CALLIND'):
                        if k=='CALL':
                            dest=v[0].offset-BASE
                            if dest in CRT:body.append(f'crt_{CRT[dest]}(c); popret(c);')
                            else:body.append(f'f{dest:x}(c);')
                        else:body.append(f'callback(c,{x()});popret(c);')
                    elif k=='RETURN':body.append('return;');jump=True
                    elif k=='SUBPIECE':
                        put(f'read{o.size}(({loc(v[0])})+{v[1].offset})')
                    elif k in ('INT_ZEXT','INT_SEXT'):
                        if o.size==16:put(f'wide({x(0,"s") if k=="INT_SEXT" else x()},{x(0,"s")}<0?UINT64_MAX:0)' if k=='INT_SEXT' else f'wide({x()},0)')
                        else:put(x(0,'s') if k=='INT_SEXT' else x())
                    elif k in ('INT_SCARRY','INT_SBORROW','INT_CARRY'):
                        n=v[0].size*8;aa=x();bb=x(1)
                        if k=='INT_CARRY':expr=f'({T[v[0].size]})({aa}+{bb})<{aa}'
                        elif k=='INT_SCARRY':expr=f'(~({aa}^{bb})&({aa}^({aa}+{bb})))'
                        else:expr=f'(({aa}^{bb})&({aa}^({aa}-{bb})))'
                        if k!='INT_CARRY':expr=f'(({expr})>>{n-1})&1'
                        put(expr)
                    elif k=='POPCOUNT':put(f'__builtin_popcountll({x()})')
                    elif k=='BOOL_NEGATE':put(f'!{x()}')
                    elif k=='FLOAT_TRUNC':put(f'truncbits({fl(0)},{o.size})')
                    elif k in ('FLOAT_INT2FLOAT','FLOAT_FLOAT2FLOAT'):
                        put(x(0,'s') if k=='FLOAT_INT2FLOAT' else fl(0),'f' if o.size==4 else 'd')
                    elif k=='FLOAT_NAN':put(f'isnan({fl(0)})')
                    elif k.startswith('FLOAT_'):
                        oper={'FLOAT_ADD':'+','FLOAT_MULT':'*','FLOAT_SUB':'-','FLOAT_DIV':'/','FLOAT_EQUAL':'==','FLOAT_LESS':'<'}[k]
                        put(f'{fl(0)}{oper}{fl(1)}',None if o.size==1 else 'f' if o.size==4 else 'd')
                    elif v[0].size==16:
                        if k=='INT_NOTEQUAL':put(f'({x()}.lo!={x(1)}.lo || {x()}.hi!={x(1)}.hi)')
                        elif k in ('INT_SDIV','INT_SREM'):put(f'wdiv({x()},{x(1)},{int(k=="INT_SREM")})')
                        else:put(f'{dict(INT_OR="wor",INT_LEFT="wshl",INT_MULT="wmul")[k]}({x()},{x(1)})')
                    else:
                        oper={'INT_ADD':'+','INT_SUB':'-','INT_MULT':'*','INT_OR':'|','INT_AND':'&','INT_XOR':'^','INT_LEFT':'<<','INT_RIGHT':'>>','INT_SRIGHT':'>>','INT_SLESS':'<','INT_LESS':'<','INT_EQUAL':'==','INT_NOTEQUAL':'!=','BOOL_OR':'|','BOOL_AND':'&','INT_SDIV':'/','INT_SREM':'%'}[k]
                        signed=k in ('INT_SLESS','INT_SRIGHT','INT_SDIV','INT_SREM')
                        put(f'{x(0,"s" if signed else "")}{oper}{x(1,"s" if k in ("INT_SLESS","INT_SDIV","INT_SREM") else "")}')
                # Emit micro-branches only where Sleigh actually uses one (before their target).
                # All conditional instructions in this fixed build use RAM branches except cmov.
                if any(op.opcode.name in ('BRANCH','CBRANCH') and op.inputs[0].space.name=='const' for op in ops):
                    # Insert a label for the native conditional move's end-of-instruction.
                    dests={j+op.inputs[0].offset for j,op in enumerate(ops) if op.opcode.name in ('BRANCH','CBRANCH') and op.inputs[0].space.name=='const'}
                    assert dests=={len(ops)},(i.mnemonic,dests)
                    body.append(f'I{ip:x}_{len(ops)}:;')
                if not jump:body.append(f'goto L{end:x};')
                body.append('}')
                if jump:break
                ip=end
        lines.append(f'static void f{a:x}(Cpu*c){{goto L{a:x};\n'+'\n'.join(body)+'\n}')
    (out/'translated.c').write_text('\n'.join(lines)+'\n#include "exports.h"\n')
    return exports

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('dll',type=Path);p.add_argument('out',type=Path)
    p.add_argument("--imports",type=Path)
    args=p.parse_args();run(args.dll,args.out,args.imports)
