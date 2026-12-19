// SDL text events edit the actual name field on the desktop player.
#include "../vita/name_input.h"
static mono_unichar2 draft[CC_NAME_LIMIT+1];
static int editing,edited,draft_length,select_all;
int cc_dialog_active(void){return editing;}
int cc_begin_name(MonoString *title,MonoString *value){
    (void)title;
    if(editing)return 0;
    draft_length=mono_string_length(value);
    if(draft_length>CC_NAME_LIMIT)draft_length=CC_NAME_LIMIT;
    memcpy(draft,mono_string_chars(value),draft_length*sizeof(*draft));
    select_all=editing=1;edited=CC_EDIT_WAIT;SDL_StartTextInput();return 1;
}
static void edit_event(const SDL_Event *event){
    if(edited==CC_EDIT_ACCEPT || edited==CC_EDIT_CANCEL)return;
    if(event->type==SDL_TEXTINPUT){
        MonoString *s=mono_string_new(mono_domain_get(),event->text.text);
        if(!s)return;
        int n=mono_string_length(s);
        if(select_all)draft_length=select_all=0;
        if(n>CC_NAME_LIMIT-draft_length)n=CC_NAME_LIMIT-draft_length;
        const mono_unichar2 *text=mono_string_chars(s);
        if(n && (text[n-1]&0xfc00)==0xd800)--n;
        memcpy(draft+draft_length,text,n*sizeof(*draft));draft_length+=n;edited=CC_EDIT_PREVIEW;
    }else if(event->type==SDL_KEYDOWN){
        switch(event->key.keysym.sym){
        case SDLK_RETURN:case SDLK_KP_ENTER:edited=CC_EDIT_ACCEPT;break;
        case SDLK_ESCAPE:edited=CC_EDIT_CANCEL;break;
        case SDLK_END:case SDLK_RIGHT:select_all=0;break;
        case SDLK_a:if(event->key.keysym.mod&KMOD_CTRL)select_all=1;break;
        case SDLK_BACKSPACE:case SDLK_DELETE:
            if(select_all)draft_length=select_all=0;
            else if(draft_length && (draft[--draft_length]&0xfc00)==0xdc00 && draft_length)--draft_length;
            edited=CC_EDIT_PREVIEW;break;
        }
    }else if(event->type==SDL_CONTROLLERBUTTONDOWN){
        if(event->cbutton.button==SDL_CONTROLLER_BUTTON_A)edited=CC_EDIT_ACCEPT;
        if(event->cbutton.button==SDL_CONTROLLER_BUTTON_B)edited=CC_EDIT_CANCEL;
    }
}
int cc_read_name(MonoArray *out){
    int result=edited;
    if(!result)return CC_EDIT_WAIT;
    if(result!=CC_EDIT_PREVIEW){editing=0;SDL_StopTextInput();}
    draft[draft_length]=0;edited=CC_EDIT_WAIT;
    if(mono_array_length(out)<CC_NAME_LIMIT+1)return CC_EDIT_CANCEL;
    memcpy(mono_array_addr(out,mono_unichar2,0),draft,(draft_length+1)*sizeof(*draft));
    return result;
}
