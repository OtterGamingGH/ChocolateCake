#pragma once
enum cc_clip { CC_MENU=1, CC_EVOLVE, CC_DEVOLVE, CC_DNA, CC_INFECT, CC_CURE, CC_START, CC_DNA_SPAWN, CC_INFECT_SPAWN, CC_CURE_SPAWN, CC_CLIP_COUNT };
int cc_audio_check_core(void);
int cc_audio_start(void);
void cc_audio_game(int active);
void cc_audio_play(int clip);
void cc_audio_stop(void);

void cc_volume(int music,int effects);
void cc_audio_report(void);
