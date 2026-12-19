// Simulate Mono arrays and the asynchronous Vita dialog for name_input.c.
#include <stdint.h>
#include <assert.h>
#include <string.h>
typedef uint16_t SceWChar16, mono_unichar2;
typedef struct { int length; uint16_t text[64]; } MonoString, MonoArray;
#define mono_string_length(s) ((s)->length)
#define mono_string_chars(s) ((s)->text)
#define mono_array_length(s) ((s)->length)
#define mono_array_addr(s,t,i) (&(s)->text[i])
enum {
    SCE_IME_DIALOG_MAX_TITLE_LENGTH=128, SCE_IME_DIALOG_MAX_TEXT_LENGTH=2048,
    SCE_IME_TYPE_DEFAULT=0, SCE_IME_DIALOG_DIALOG_MODE_WITH_CANCEL=1,
    SCE_IME_DIALOG_TEXTBOX_MODE_WITH_CLEAR=1, SCE_COMMON_DIALOG_STATUS_RUNNING=1,
    SCE_COMMON_DIALOG_STATUS_FINISHED=2, SCE_COMMON_DIALOG_RESULT_OK=0,
    SCE_IME_DIALOG_BUTTON_ENTER=2
};
typedef struct {
    int type,dialogMode,textBoxMode,maxTextLength;
    SceWChar16 *title,*initialText,*inputTextBuffer;
} SceImeDialogParam;
typedef struct { int result,button; } SceImeDialogResult;
static SceImeDialogParam saved;
static SceImeDialogResult response;
static int init_status, status, read_status, closed, errors;
static void sceImeDialogParamInit(SceImeDialogParam *p){memset(p,0,sizeof(*p));}
static int sceImeDialogInit(SceImeDialogParam *p){saved=*p;return init_status;}
static int sceImeDialogGetStatus(void){return status;}
static int sceImeDialogGetResult(SceImeDialogResult *r){*r=response;return read_status;}
static void sceImeDialogTerm(void){closed++;}
void cc_status(const char *msg){assert(strstr(msg,"sceImeDialogInit"));errors++;}
#include "../vita/name_input.c"

int main(void){
    MonoString title={1,{'N'}}, name={21,{0}};
    MonoArray out={21,{'!'}};
    for(int i=0;i<19;++i)name.text[i]='A';
    name.text[19]=0xd83e;name.text[20]=0xddec;
    assert(cc_read_name(&out)==CC_EDIT_CANCEL);
    init_status=-1;
    assert(!cc_begin_name(&title,&name) && !cc_dialog_active() && errors==1);
    init_status=0;
    assert(cc_begin_name(&title,&name) && cc_dialog_active());
    assert(!cc_begin_name(&title,&name));
    title.text[0]='?';name.text[0]='?';
    assert(saved.title[0]=='N' && saved.initialText[0]=='A');
    assert(saved.maxTextLength==20 && saved.initialText[18]=='A' && !saved.initialText[19]);
    assert(saved.dialogMode==SCE_IME_DIALOG_DIALOG_MODE_WITH_CANCEL);
    status=SCE_COMMON_DIALOG_STATUS_RUNNING;
    assert(cc_read_name(&out)==CC_EDIT_WAIT && closed==0 && cc_dialog_active());
    status=SCE_COMMON_DIALOG_STATUS_FINISHED;
    response.button=SCE_IME_DIALOG_BUTTON_ENTER;
    for(int i=0;i<22;i++)saved.inputTextBuffer[i]=0x03a9;
    assert(cc_read_name(&out)==CC_EDIT_ACCEPT && !cc_dialog_active() && closed==1);
    assert(out.text[0]==0x03a9 && out.text[19]==0x03a9 && !out.text[20]);
    for(int i=0;i<5;i++){
        assert(cc_begin_name(&title,&name));
        out.text[0]='!';
        out.length=i==0?20:21;
        response.button=i==1?0:SCE_IME_DIALOG_BUTTON_ENTER;
        response.result=i==2?1:SCE_COMMON_DIALOG_RESULT_OK;
        read_status=i==3?-1:0;
        status=i==4?-1:SCE_COMMON_DIALOG_STATUS_FINISHED;
        assert(cc_read_name(&out)==CC_EDIT_CANCEL && !cc_dialog_active());
        assert(out.text[0]=='!' && closed==i+2);
    }
    puts("Vita IME adapter PASS (simulated dialog and Mono buffers)");
    return 0;
}
