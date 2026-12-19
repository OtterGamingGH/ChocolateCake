enum { SCE_AUDIO_OUT_PORT_TYPE_MAIN=0,SCE_AUDIO_OUT_MODE_STEREO=1 };
int sceAudioOutOpenPort(int type,int len,int rate,int mode);
int sceAudioOutReleasePort(int port);
int sceAudioOutOutput(int port,const void *samples);
