#include <stdint.h>
void overwrite_bool32(int32_t *value){*value=256;}
void invert_bool8(uint8_t *value){*value=!*value;}
void set_signed_bool8(int8_t *value){*value=-1;}
