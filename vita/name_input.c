#include "name_input.h"
#include "platform.h"
#include <psp2/ime_dialog.h>
#include <stdio.h>
#include <string.h>

// The IME owns these addresses across swaps. Never retain a pointer into Mono.
static SceWChar16 heading[SCE_IME_DIALOG_MAX_TITLE_LENGTH+1];
static SceWChar16 initial[CC_NAME_LIMIT+1], entered[SCE_IME_DIALOG_MAX_TEXT_LENGTH+1];
static int showing;
int cc_dialog_active(void){return showing;}
static void copy_text(SceWChar16 *dest,int capacity,MonoString *src){
    int len=mono_string_length(src);
    if(len>capacity)len=capacity;
    const mono_unichar2 *text=mono_string_chars(src);
    if(len && (text[len-1]&0xfc00)==0xd800)--len;
    memcpy(dest,text,len*sizeof(*dest));dest[len]=0;
}
int cc_begin_name(MonoString *title,MonoString *value){
    if(showing)return 0;
    copy_text(heading,SCE_IME_DIALOG_MAX_TITLE_LENGTH,title);
    copy_text(initial,CC_NAME_LIMIT,value);
    entered[0]=0;
    SceImeDialogParam p;
    sceImeDialogParamInit(&p);
    p.type=SCE_IME_TYPE_DEFAULT;
    p.dialogMode=SCE_IME_DIALOG_DIALOG_MODE_WITH_CANCEL;
    p.textBoxMode=SCE_IME_DIALOG_TEXTBOX_MODE_WITH_CLEAR;
    p.title=heading;p.initialText=initial;p.inputTextBuffer=entered;
    p.maxTextLength=CC_NAME_LIMIT;
    int status=sceImeDialogInit(&p);
    if(status<0){
        char error[80];snprintf(error,sizeof(error),"sceImeDialogInit failed 0x%08x",(unsigned)status);
        cc_status(error);return 0;
    }
    showing=1;return 1;
}
int cc_read_name(MonoArray *output){
    if(!showing)return CC_EDIT_CANCEL;
    int status=sceImeDialogGetStatus();
    if(status==SCE_COMMON_DIALOG_STATUS_RUNNING)return CC_EDIT_WAIT;
    SceImeDialogResult result={0};
    int accept=status==SCE_COMMON_DIALOG_STATUS_FINISHED &&
        sceImeDialogGetResult(&result)>=0 && result.result==SCE_COMMON_DIALOG_RESULT_OK &&
        result.button==SCE_IME_DIALOG_BUTTON_ENTER;
    sceImeDialogTerm();
    showing=0;
    if(!accept || mono_array_length(output)<CC_NAME_LIMIT+1)return CC_EDIT_CANCEL;
    entered[CC_NAME_LIMIT]=0;
    memcpy(mono_array_addr(output,mono_unichar2,0),entered,sizeof(initial));
    return CC_EDIT_ACCEPT;
}
