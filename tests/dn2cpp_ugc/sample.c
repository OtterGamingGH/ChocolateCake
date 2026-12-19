#include <stddef.h>
#include <stdint.h>
#include <string.h>
#pragma pack(push, 8)
struct Stamp { uint64_t value; };
struct Result {
    struct Stamp stamp;
    int8_t signed_flag;
    uint8_t unsigned_flag;
    int32_t normal_flag;
    uint8_t bytes[129];
    uint32_t tail;
};
#pragma pack(pop)
_Static_assert(sizeof(struct Result) == 152, "native extent");
_Static_assert(offsetof(struct Result, signed_flag) == 8, "signed flag ABI");
_Static_assert(offsetof(struct Result, unsigned_flag) == 9, "unsigned flag ABI");
_Static_assert(offsetof(struct Result, normal_flag) == 12, "default flag ABI");
_Static_assert(offsetof(struct Result, bytes) == 16, "inline bytes ABI");
_Static_assert(offsetof(struct Result, tail) == 148, "sentinel ABI");
int32_t cc_ugc_test_out(struct Result *out) {
    if (out->stamp.value || out->signed_flag || out->unsigned_flag || out->normal_flag || out->bytes[0] || out->bytes[128] || out->tail) return 7;
    out->stamp.value = UINT64_C(0x8877665544332211);
    out->signed_flag = -7;
    out->unsigned_flag = 128;
    out->normal_flag = 256;
    memset(out->bytes, 33, sizeof(out->bytes));
    out->bytes[128] = 241;
    out->tail = UINT32_C(0xBAAD5678);
    return 0;
}
int32_t cc_ugc_test_ref(struct Result *inout) {
    if (inout->stamp.value != UINT64_C(0x8877665544332211) || inout->signed_flag != 1 || inout->unsigned_flag != 1 || inout->normal_flag != 1 || inout->bytes[0] != 33 || inout->bytes[128] != 241 || inout->tail != UINT32_C(0xBAAD5678)) return 8;
    inout->signed_flag = 0;
    inout->unsigned_flag = 0;
    inout->normal_flag = 0;
    inout->bytes[0] = 79;
    inout->tail = UINT32_C(0xABCD9876);
    return 0;
}
