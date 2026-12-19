import os
"""Compare the Windows machine code and native translation on synthetic game records."""
import csv,ctypes as C,sys,struct,math
from pathlib import Path
import pefile
from unicorn import Uc,UC_ARCH_X86,UC_MODE_64
from unicorn.x86_const import *
pe=pefile.PE(sys.argv[1]);lib=C.CDLL(sys.argv[2]);base=pe.OPTIONAL_HEADER.ImageBase
symbols={s.name.decode():s.address for s in pe.DIRECTORY_ENTRY_EXPORT.symbols}
types={'IntPtr':C.c_void_p,'Int32':C.c_int32,'Int64':C.c_int64,'Single':C.c_float,'Void':None}
rows=list(csv.DictReader(Path(os.environ.get('CC_NATIVE_IMPORTS', Path(__file__).resolve().parents[1]/'evidence/native-imports.tsv')).open(),delimiter='\t'))
from arm_reference import ArmReference
arm=ArmReference(sys.argv[3]) if len(sys.argv)>3 else None
n=0
# Include both sides of the signed delay gate, not just zeroed records.
for row,delay in [(r,None) for r in rows]+[(r,d) for r in rows if r['entry_point']=='DiseaseUpdate' for d in (-4,-1,0,1,3)]:
    name=row['entry_point']
    if row['module']!='PlagueExternal' or name not in symbols or name.startswith('Set') and name.endswith('Function'):continue
    u=Uc(UC_ARCH_X86,UC_MODE_64);u.mem_map(base,0x40000);u.mem_write(base,pe.get_memory_mapped_image())
    u.reg_write(UC_X86_REG_MXCSR,0x1f80)
    u.mem_map(0x100000,0x100000);sp=0x1f0008;end=0x1ff000
    u.reg_write(UC_X86_REG_RSP,sp);u.mem_write(sp,struct.pack('<Q',end))
    # The CRT raises a continuable floating-point status exception on domain errors.
    # Windows normally resumes at the next instruction for the default masked FP mode.
    for dep in pe.DIRECTORY_ENTRY_IMPORT:
        for imp in dep.imports:
            if imp.name==b'RaiseException':
                u.mem_write(imp.address,struct.pack('<Q',0x1c0000));u.mem_write(0x1c0000,b'\xc3')
    hooks=[('SetDebugFunction',0x9b78,None,[C.c_char_p],lambda s:None,b'\xc3'),('SetFloatRandFunction',0x9b70,C.c_float,[C.c_float,C.c_float],lambda a,b:a,b'\xc3'),('SetIntRandFunction',0x9b68,C.c_int,[C.c_int,C.c_int],lambda a,b:a,b'\x89\xc8\xc3'),('SetOutbreakGeneBonusValueFunction',0x9b60,C.c_int,[C.c_float,C.c_int],lambda a,b:0,b'\x31\xc0\xc3')]
    refs=[]
    for i,(setter,off,ret,params,fn,ins) in enumerate(hooks):
        addr=0x1d0000+i*32;u.mem_write(addr,ins);u.mem_write(base+0x2c000+off,struct.pack('<Q',addr))
        cb=C.CFUNCTYPE(ret,*params)(fn);refs.append(cb);getattr(lib,'cc_'+setter)(cb)
    sig=row['managed_signature'];ret=sig.split()[0].split('.')[-1];ts=[t.split('.')[-1] for t in sig.split('(')[1][:-1].split(',')]
    native=getattr(lib,'cc_'+name);native.restype=types[ret];native.argtypes=[types[t] for t in ts]
    args=[];bufs=[]
    for i,t in enumerate(ts):
        if t=='IntPtr':
            value=0x100000+i*0x4000;b=C.create_string_buffer(0x4000);bufs.append((b,value));args.append(C.addressof(b))
        else:value=7;args.append(value)
        if t=='Single':value=int.from_bytes(struct.pack('<f',value),'little')
        if i>=4:u.mem_write(sp+8+8*i,struct.pack('<Q',value))
        else:u.reg_write(([UC_X86_REG_XMM0,UC_X86_REG_XMM1,UC_X86_REG_XMM2,UC_X86_REG_XMM3] if t=='Single' else [UC_X86_REG_RCX,UC_X86_REG_RDX,UC_X86_REG_R8,UC_X86_REG_R9])[i],value)
    if delay is not None:
        b,addr=bufs[0]
        struct.pack_into('<ff',b,0x20,3.,31.)
        struct.pack_into('<ff',b,0x150,0.5,1.)
        struct.pack_into('<i',b,0x2a4,delay)
        u.mem_write(addr,b.raw)
    if name=="LocalDiseaseApeRampageUpdate":
        # An empty population enters Windows CRT domain-error handling in this routine.
        for b,addr in bufs:
            for offset in (0x10,0x20,0x118):struct.pack_into('<q',b,offset,1000)
            u.mem_write(addr,b.raw)
    if arm:
        arm.reset()
        for b,addr in bufs:arm.u.mem_write(addr,b.raw)
        arm.call(name,ts,[0x100000+i*0x4000 if t=='IntPtr' else args[i] for i,t in enumerate(ts)])
    u.emu_start(base+symbols[name],end,count=1000000)
    assert u.reg_read(UC_X86_REG_RIP)==end,name
    result=native(*args)
    if ret=='Single':
        expected=struct.unpack('<f',struct.pack('<I',u.reg_read(UC_X86_REG_XMM0)&0xffffffff))[0]
        assert result==expected or math.isnan(result) and math.isnan(expected),name
    elif ret=='Int32':assert result==C.c_int32(u.reg_read(UC_X86_REG_RAX)).value,name
    if arm and ret!='Void':
        from unicorn.arm_const import UC_ARM_REG_R0,UC_ARM_REG_S0
        word=arm.u.reg_read(UC_ARM_REG_S0 if ret=='Single' else UC_ARM_REG_R0)
        assert word==(u.reg_read(UC_X86_REG_XMM0 if ret=='Single' else UC_X86_REG_RAX)&0xffffffff),name
    for b,addr in bufs:
        if arm:
            arm_data,windows=arm.u.mem_read(addr,len(b)),u.mem_read(addr,len(b))
            for offset in range(0,len(b),4):
                a,w=arm_data[offset:offset+4],windows[offset:offset+4]
                if a!=w:
                    assert math.isnan(struct.unpack('<f',a)[0]) and math.isnan(struct.unpack('<f',w)[0]),(name,offset,a,w)

        expected=u.mem_read(addr,len(b));assert b.raw==expected,(name,[i for i,(a,bv) in enumerate(zip(b.raw,expected)) if a!=bv][:20])
    if delay is None:n+=1
    print(name if delay is None else f'{name} delay={delay}',flush=True)
print('Matched',n,'native functions')
