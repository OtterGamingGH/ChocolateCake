"""Execute the VitaSDK-compiled ABI wrappers under ARMv7 instruction emulation."""
import struct
from elftools.elf.elffile import ELFFile
from unicorn import Uc,UC_ARCH_ARM,UC_MODE_ARM,UC_HOOK_CODE
from unicorn.arm_const import *

class ArmReference:
    def __init__(self,path):
        with open(path,'rb') as stream:
            elf=ELFFile(stream)
            self.symbols={s.name:s.entry.st_value for s in elf.get_section_by_name('.symtab').iter_symbols()}
            self.segments=[(s.header.p_vaddr,s.header.p_memsz,s.data()) for s in elf.iter_segments() if s.header.p_type=='PT_LOAD']
    def reset(self):
        u=self.u=Uc(UC_ARCH_ARM,UC_MODE_ARM)
        lo=min(a for a,_,_ in self.segments)&~4095;hi=max(a+n for a,n,_ in self.segments)
        u.mem_map(lo,(hi-lo+4095)&~4095)
        for addr,size,data in self.segments:u.mem_write(addr,data)
        u.mem_map(0x100000,0x100000)
        u.reg_write(UC_ARM_REG_C1_C0_2,0xf00000);u.reg_write(UC_ARM_REG_FPEXC,0x40000000)
        def memory(u,addr,size,kind):
            dest=u.reg_read(UC_ARM_REG_R0);src=u.reg_read(UC_ARM_REG_R1);n=u.reg_read(UC_ARM_REG_R2)
            payload=bytes([src&255])*n if kind=='sceClibMemset' else bytes(u.mem_read(src,n))
            if n:u.mem_write(dest,payload)
            u.reg_write(UC_ARM_REG_PC,u.reg_read(UC_ARM_REG_LR))
        for name in ('sceClibMemcpy','sceClibMemmove','sceClibMemset'):
            if name not in self.symbols:continue  # Some SDKs link a local libc implementation.
            a=self.symbols[name]&~1;u.hook_add(UC_HOOK_CODE,memory,name,a,a)
        def libc_thread(u,addr,size,user):
            u.reg_write(UC_ARM_REG_R0,0x1a0000);u.reg_write(UC_ARM_REG_PC,u.reg_read(UC_ARM_REG_LR))
        a=self.symbols['__getreent_for_thread']&~1;u.hook_add(UC_HOOK_CODE,libc_thread,None,a,a)
        def debug_format(u,addr,size,user):
            dest=u.reg_read(UC_ARM_REG_R0);cap=u.reg_read(UC_ARM_REG_R1)
            fmt=bytes(u.mem_read(u.reg_read(UC_ARM_REG_R2),16)).split(b'\0')[0].decode()
            sp=u.reg_read(UC_ARM_REG_SP)
            if fmt.endswith('f'):value=struct.unpack('<d',u.mem_read(sp,8))[0]
            elif 'll' in fmt:value=struct.unpack('<q',u.mem_read(sp,8))[0]
            else:value=struct.unpack('<i',struct.pack('<I',u.reg_read(UC_ARM_REG_R3)))[0]
            msg=(fmt.replace('ll','').replace('lf','f')%value).encode()
            if cap:u.mem_write(dest,msg[:cap-1]+b'\0')
            u.reg_write(UC_ARM_REG_R0,len(msg));u.reg_write(UC_ARM_REG_PC,u.reg_read(UC_ARM_REG_LR))
        a=self.symbols['snprintf']&~1;u.hook_add(UC_HOOK_CODE,debug_format,None,a,a)
        for i,setter in enumerate(('SetDebugFunction','SetFloatRandFunction','SetIntRandFunction','SetOutbreakGeneBonusValueFunction')):
            addr=0x1d0000+i*32
            # First hard-float/integer argument already occupies the return register.
            u.mem_write(addr,(bytes.fromhex('0000a0e3') if i==3 else b'')+bytes.fromhex('1eff2fe1'))
            self.call(setter,['IntPtr'],[addr])
    def call(self,name,types,values):
        u=self.u;sp=0x1e0000;u.reg_write(UC_ARM_REG_SP,sp);u.reg_write(UC_ARM_REG_LR,0x1ff000)
        regs=[UC_ARM_REG_R0,UC_ARM_REG_R1,UC_ARM_REG_R2,UC_ARM_REG_R3]
        core=fp=0
        for t,v in zip(types,values):
            if t=='Single':
                u.reg_write(UC_ARM_REG_S0+fp,struct.unpack('<I',struct.pack('<f',v))[0]);fp+=1;continue
            if t=='Int64':core=(core+1)&~1
            for j in range(2 if t=='Int64' else 1):
                word=(v>>(32*j))&0xffffffff
                if core<4:u.reg_write(regs[core],word)
                else:u.mem_write(sp+4*(core-4),struct.pack('<I',word))
                core+=1
        try:u.emu_start(self.symbols['cc_'+name],0x1ff000,count=10000000)
        except Exception as error:raise RuntimeError((name,hex(u.reg_read(UC_ARM_REG_PC)),hex(u.reg_read(UC_ARM_REG_LR)))) from error
        assert u.reg_read(UC_ARM_REG_PC)==0x1ff000,name
