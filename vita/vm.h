#pragma once
#include <stddef.h>
#include <stdint.h>
#ifdef __cplusplus
extern "C" {
#endif

#ifdef CC_AOT
typedef struct CcString CcString;
typedef struct CcArray CcArray;
size_t cc_vm_length(CcArray *array);
void *cc_vm_data(CcArray *array);
int cc_vm_string_length(CcString *string);
const uint16_t *cc_vm_chars(CcString *string);
CcString *cc_vm_string(const char *utf8);
char *cc_vm_utf8(CcString *string);
void cc_vm_free(void *memory);
CcArray *cc_vm_bytes(size_t count);
void cc_vm_register(const char *name,void *function);
int cc_vm_execute(const char *content,const char *ngui,const char *data);
#else
#include <mono/metadata/object.h>
#include <mono/metadata/appdomain.h>
typedef MonoString CcString;
typedef MonoArray CcArray;
#define cc_vm_length(a) mono_array_length(a)
#define cc_vm_data(a) mono_array_addr_with_size((a),1,0)
#define cc_vm_string_length(s) mono_string_length(s)
#define cc_vm_chars(s) mono_string_chars(s)
#define cc_vm_string(s) mono_string_new(mono_domain_get(),(s))
#define cc_vm_utf8(s) mono_string_to_utf8(s)
#define cc_vm_free(p) mono_free(p)
#define cc_vm_bytes(n) mono_array_new(mono_domain_get(),mono_get_byte_class(),(n))
#define cc_vm_register(name,fn) mono_add_internal_call((name),(fn))
#endif

#define cc_vm_items(a,T) ((T *)cc_vm_data(a))
#ifdef __cplusplus
}
#endif
