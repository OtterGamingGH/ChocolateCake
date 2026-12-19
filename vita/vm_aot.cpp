#include "vm.h"
#include "dn2cpp_core.h"
#include <climits>
#include <cstdlib>
#include <cstdio>
#include <gc.h>
#include <cstring>

#ifndef CC_AOT_ENTRY
#error CC_AOT_ENTRY must name the emitted Player.Main symbol
#endif
extern int32_t CC_AOT_ENTRY(Dn2CppArrayRef *);
extern const Dn2CppTypeInfo ti_arr_Byte, ti_arr_String;
extern "C" int il2cpp_init(const char *);
extern "C" void il2cpp_add_internal_call(const char *,void (*)());
extern "C" void *il2cpp_array_data_ptr(void *);
extern "C" void cc_register(void);
extern "C" void cc_status(const char *);
extern "C" void *cc_plague_symbol(const char *);

extern "C" int cc_vm_collections(){return static_cast<int>(GC_get_gc_no());}
extern "C" long long cc_vm_heap_size(){return static_cast<long long>(GC_get_heap_size());}
extern "C" size_t cc_vm_length(CcArray *a){
    return a ? static_cast<size_t>(dn2cpp_array_length_dyn(reinterpret_cast<Dn2CppObject*>(a))) : 0;
}
extern "C" void *cc_vm_data(CcArray *a){return a ? il2cpp_array_data_ptr(a) : nullptr;}
extern "C" int cc_vm_string_length(CcString *s){
    return s ? reinterpret_cast<Dn2CppString*>(s)->length : 0;
}
extern "C" const uint16_t *cc_vm_chars(CcString *s){
    return s ? reinterpret_cast<const uint16_t *>(reinterpret_cast<Dn2CppString*>(s)->chars) : nullptr;
}
extern "C" CcString *cc_vm_string(const char *utf8){
    if(!utf8)return nullptr;
    size_t n=std::strlen(utf8);
    if(n>INT_MAX)return nullptr;
    return reinterpret_cast<CcString *>(dn2cpp_string_from_utf8(utf8,static_cast<int>(n)));
}
extern "C" char *cc_vm_utf8(CcString *s){
    if(!s)return nullptr;
    auto *str=reinterpret_cast<Dn2CppString *>(s);
    int n=dn2cpp_string_to_utf8(str,nullptr,0);
    if(n<0)return nullptr;
    auto *out=static_cast<char *>(std::malloc(static_cast<size_t>(n)+1));
    if(!out)return nullptr;
    dn2cpp_string_to_utf8(str,out,n);
    out[n]='\0';
    return out;
}
extern "C" void cc_vm_free(void *memory){std::free(memory);}
extern "C" CcArray *cc_vm_bytes(size_t count){
    if(count>INT_MAX)return nullptr;
    return reinterpret_cast<CcArray *>(dn2cpp_newarr_n_atomic_t(static_cast<int>(count),1,&ti_arr_Byte));
}
extern "C" void cc_vm_register(const char *name,void *function){
    il2cpp_add_internal_call(name,reinterpret_cast<void(*)()>(function));
}

// Match only the owned local plugin's existing export table, never another
// native library or search path. All other imports use the regular resolver.
extern "C" void *cc_real_resolve(const char*,const char*,const char*,int32_t,int32_t)
    asm("__real__Z22dn2cpp_pinvoke_resolvePKcS0_S0_ii");
extern "C" void *cc_aot_resolve(const char*,const char*,const char*,int32_t,int32_t)
    asm("__wrap__Z22dn2cpp_pinvoke_resolvePKcS0_S0_ii");
extern "C" void *cc_aot_resolve(const char *library,const char *name,const char *assembly,int32_t hasPath,int32_t path){
    if(library && (!std::strcmp(library,"PlagueExternal") || !std::strcmp(library,"PlagueExternal.dll"))){
        if(name)if(void *p=cc_plague_symbol(name))return p;
        dn2cpp_throw_entry_point_not_found(name ? name : "");
    }
    return cc_real_resolve(library,name,assembly,hasPath,path);
}

extern "C" int cc_vm_execute(const char *content,const char *ngui,const char *data){
    try {
        if(!il2cpp_init("ChocolateCakeAOT")){cc_status("AOT initialization failed");return 4;}
        cc_register();
        auto *args=dn2cpp_newarr_ref_t(3,&ti_arr_String);
        const char *values[]={content,ngui,data};
        for(int i=0;i<3;i++){
            auto *value=reinterpret_cast<Dn2CppString*>(cc_vm_string(values[i]));
            if(!value){cc_status("Invalid AOT player argument");return 5;}
            dn2cpp_stelem_ref(args,i,value);
        }
        cc_status("Starting compiled AOT Player.Main");
        return CC_AOT_ENTRY(args);
    } catch (const Dn2CppException &exception) {
        char message[384]="AOT managed exception";
        if(exception.obj && exception.obj->type && exception.obj->type->name)
            std::snprintf(message,sizeof(message),"AOT managed exception: %s",exception.obj->type->name);
        cc_status(message);
        return 12;
    } catch (...) {
        cc_status("Unexpected native exception in AOT player");
        return 12;
    }
}
