#pragma once
#include <stdint.h>
enum { CC_UPDATE, CC_SIM, CC_NGUI, CC_GL, CC_SWAP, CC_PHASES };
#ifdef CC_PROFILE
uint64_t cc_now(void);
void cc_phase(int);
void cc_end_scope(int *);
void cc_profile_frame(void);
void cc_profile_present(void);
void cc_profile_upload(unsigned);
void cc_profile_vertex_bytes(unsigned);
void cc_profile_ngui_geometry(unsigned,unsigned);
void cc_profile_ngui_upload(void);
void cc_profile_ngui_texture(unsigned checks,unsigned hint_hits);
void cc_profile_ngui_texture_upload(unsigned bytes,unsigned resident);
void cc_profile_ngui_report(void);
void cc_profile_widget(unsigned);
void cc_profile_draw(void);
void cc_profile_glyph(void);
void cc_profile_output_read(unsigned bytes);
void cc_profile_audio(unsigned bytes,unsigned missed,unsigned mix_us);
#define CC_SCOPE(phase) int cc_scope __attribute__((cleanup(cc_end_scope)))=0; cc_phase(phase)
#else
#define CC_SCOPE(p) ((void)0)
#define cc_profile_frame() ((void)0)
#define cc_profile_present() ((void)0)
#define cc_profile_upload(n) ((void)0)
#define cc_profile_vertex_bytes(n) ((void)0)
#define cc_profile_ngui_geometry(v,n) ((void)0)
#define cc_profile_ngui_upload() ((void)0)
#define cc_profile_ngui_texture(c,h) ((void)0)
#define cc_profile_ngui_texture_upload(b,r) ((void)0)
#define cc_profile_ngui_report() ((void)0)
#define cc_profile_widget(n) ((void)0)
#define cc_profile_draw() ((void)0)
#define cc_profile_glyph() ((void)0)
#define cc_profile_audio(b,n,m) ((void)0)
#endif
