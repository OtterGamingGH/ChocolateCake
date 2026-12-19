using System;
using System.IO;
using UnityEngine;
using ChocolateCake;
using D=Disease.EDiseaseType;
using A=ESteamControllerDigitalAction;

sealed partial class Menu {
    bool Picker {get{return page==Page.Plague||page==Page.Special||page==Page.Cure||page==Page.Speed;}}
    const int Centre=272;
    float Pitch {get{return hud.RowPitch;}}
    float slide,slideStart,nextPreview;
    string[] descriptions,ratings,records;
    static readonly string[] metals={"Rating_Copper","Rating_Silver","Rating_Gold","Rating_Mega"};
    bool MainPicker {get{return page==Page.Plague && mode==IGame.GameType.Classic;}}
    bool[] locked;
    int plagueCount;
    int Model(int i){
        if(MainPicker){
            var kind=CGameManager.ActiveDiseases[i];int idx=Array.IndexOf(specialTypes,kind);
            return idx<0?(int)kind:7+idx;
        }
        return page==Page.Special?i+7:page==Page.Cure && i==7?12:i;}
    string Emblem(int i){
        int m=Model(i);
        return m==12?"scenario_frozen_virus_small":m<7?standard[m].Replace('-','_'):specialIcons[m-7];
    }
    void InitPicker(){
        if(page!=Page.Speed)hud.PreparePicker();
        slide=nextPreview=0;
        locked=new bool[cachedRows.Length];plagueCount=cachedRows.Length;
        descriptions=new string[cachedRows.Length];ratings=new string[cachedRows.Length];records=new string[cachedRows.Length];
        for(int i=0;i<cachedRows.Length;i++){
            int m=Model(i);
            if(!MainPicker && page==Page.Plague && i==7){descriptions[i]="Select a special plague for this scenario.";continue;}
            D kind=m==12?D.DISEASEX:m<7?(D)m:specialTypes[m-7];
            string key;
            var dict=page==Page.Cure?CGameManager.CureDiseaseDescriptions:CGameManager.DiseaseDescriptions;
            descriptions[i]=dict.TryGetValue(kind,out key)?Local(key):page==Page.Cure?cures[i][4]:"";
            if(page==Page.Speed)records[i]=Record(i);
            var file=RatingPath(root,page==Page.Speed?IGame.GameType.Classic:mode,kind,page==Page.Cure?cures[i][0]:scenarioId);
            int level;
            if(File.Exists(file)&&int.TryParse(File.ReadAllText(file),out level)&&level>=0&&level<4)ratings[i]=metals[level];
        }
        if(MainPicker)for(int i=0;i<locked.Length;i++){
            D kind=CGameManager.ActiveDiseases[i];
            var prev=CGameManager.GetDiseasePrev(kind);
            if(!prev.HasValue || ratings[i]!=null)continue;
            int prior=Array.IndexOf(CGameManager.ActiveDiseases,prev.Value);
            if(prior>=0 && ratings[prior]!=null && ratings[prior]!=metals[0])continue;
            locked[i]=true;
        }
        if(MainPicker)plagueCount=(int)Math.Round(hud.DiseaseProgress(locked)*locked.Length);
        PickerStatus();
    }
    void PickerStatus(){Platform.Status("Picker "+page+" "+row+" "+cachedRows[row]);}
    static string RatingPath(string root,IGame.GameType mode,D kind,string scenario){
        return Path.Combine(root,"completion-"+mode+"-"+(mode==IGame.GameType.Cure?"outbreak":kind.ToString())+"-"+Path.GetFileName(scenario??"")+".txt");
    }
    static void CheckStandard(string root){
        if(CGameManager.StandardDiseases==null || CGameManager.StandardDiseases.Length==0)return;
        if(Trophies.Earned(EAchievement.A_Disease_Master) && Trophies.Earned(EAchievement.A_UnlockCheats))return;
        int lowest=3;
        foreach(D kind in CGameManager.StandardDiseases){
            string file=RatingPath(root,IGame.GameType.Classic,kind,null);
            int level;
            if(!File.Exists(file) || !int.TryParse(File.ReadAllText(file),out level) || level<1 || level>3)return;
            lowest=Math.Min(lowest,level);
        }
        Trophies.Award(EAchievement.A_UnlockCheats);
        if(lowest==3)Trophies.Award(EAchievement.A_Disease_Master);
    }
    public static void Won(string root,IGame.GameType mode,D kind,string scenario,uint level){
        if(mode==IGame.GameType.SpeedRun)return;
        string path=RatingPath(root,mode,kind,scenario);int old;
        if(!File.Exists(path)||!int.TryParse(File.ReadAllText(path),out old)||level>old)File.WriteAllText(path,level.ToString());
        if(mode==IGame.GameType.Classic)CheckStandard(root);
    }
    float Offset(){
        if(slide==0)return 0;
        slide*=1f-NGUIMath.SpringLerp(10f,Time.unscaledTime-slideStart);
        slideStart=Time.unscaledTime;
        if(Math.Abs(slide)<.25f)slide=0;
        return slide;
    }
    void SelectRow(int i){
        if(i==row)return;
        slide=Math.Max(-Pitch,Math.Min(Pitch,Offset()+(i-row)*Pitch));
        if(Time.unscaledDeltaTime>=.19f)slide=0;
        slideStart=Time.unscaledTime;row=i;dirty=true;PickerStatus();
    }
    bool PickerInput(){
        int x,y,n=cachedRows.Length;
        if(Platform.Touch(out x,out y)!=0){
            if(page==Page.Speed)return FrontTap(x,y);
            if(y>=474 && y<536){
                if(x>=773)return Activate();
                if(x<=185){Back();return true;}
            }
            if(x>=909 && x<=959 && y>=70 && y<=469){
                if(y<=105)SelectRow((row+n-1)%n);
                else if(y>=433)SelectRow((row+1)%n);
                else SelectRow((int)Math.Round((y-105)*(n-1)/328.0));
            }else if(x>=644 && x<909){
                int hit=row+(int)Math.Round((y-Centre-Offset())/Pitch);
                if(hit>=0&&hit<n&&y>=69&&y<=470)SelectRow(hit);
            }
            return true;
        }
        if(Press(A.menu_select)||Press(A.menu_continue))return Activate();
        Vector2 stick;controller.GetAction(ESteamControllerAnalogAction.menu_scroll_joystick,out stick);
        int dir=controller.GetAction(A.menu_up)||stick.y>.55?-1:controller.GetAction(A.menu_down)||stick.y<-.55?1:0;
        float wheel=Platform.Pinch();
        int step=wheel>1.05f?-1:wheel<.95f?1:Press(A.menu_left)?-1:Press(A.menu_right)?1:0;
        if(dir!=0&&(dir!=held||Time.unscaledTime>=repeat)){
            step=dir;repeat=Time.unscaledTime+(dir!=held?.36f:.13f);
        }
        held=dir;
        if(step!=0)SelectRow((row+n+step)%n);
        return true;
    }
    void DrawSpeed(){
        hud.Panel(84,58,792,415);
        hud.Text("Speed Run",112,77,490,25);hud.Skin("Header_Underline",106,108,739,6);
        int start=First(cachedRows.Length);
        for(int i=start;i<start+Visible;i++){
            int y=Top+(i-start)*Stride;
            hud.Panel(106,y,369,44,i==row);Sprite(Emblem(i),118,y+3,37);
            hud.Text(cachedRows[i],167,y+10,284,19,1,i==row);
        }
        hud.Skin("Scrollbar_Frame",477,Top,13,330);
        hud.Skin("Scroller_Red_Normal_01",476,Top+row*290/(cachedRows.Length-1),15,40);
        hud.Panel(502,Top,349,330);
        Sprite(Emblem(row),523,147,73);
        hud.Text(cachedRows[row],612,160,222,21,2,true);
        hud.Skin("Header_Divider_White",522,230,301,3);
        hud.Text(records[row],530,249,295,19,4);
        hud.Text(descriptions[row],530,362,297,15,4);
        BottomButtons("Select");
    }
    void DrawPicker(){
        bool blue=page==Page.Cure;
        int n=cachedRows.Length;
        hud.BeginPicker(row,n,plagueCount,locked[row],blue);
        float motion=Offset();
        for(int i=0;i<n;i++){
            int m=Model(i);
            D kind=m==12?D.DISEASEX:m<7?(D)m:specialTypes[m-7];
            bool gateway=!MainPicker && page==Page.Plague && i==standard.Length;
            hud.OriginalChoice(m,kind,blue,i==row,locked[i],Array.IndexOf(metals,ratings[i]),(i-row)*Pitch+motion,gateway);
        }
    }
}
