using System;
using System.IO;
using System.Linq;
using ChocolateCake;
using Action=ESteamControllerDigitalAction;

sealed partial class CampaignView {
    public enum Request { None, Load, Save, Restart, Options, Help }
    public Request Pending;
    public string Pathogen {get{return session.Disease.name;}}
    public string[] Genes {get{return session.Disease.genes.Select(g=>g.id).ToArray();}}
    bool autoPause,practice;
    string lastNews;
    bool savedDuringPlay;
    int confirmRow;
    public void Configure(bool fast,bool showClouds,bool auto,bool tutorial){
        multiplier=fast?1.75f:1f;clouds=showClouds;autoPause=auto;practice=tutorial;
        dirty=true;
    }
    bool PauseInput(bool back,bool tap,int x,int y){
        bool cancel=back||Press(Action.menu_back)||Press(Action.menu_close_pause_menu);
        if(screen==Screen.Confirm){
            if(cancel){screen=Screen.Pause;choice=confirmRow;dirty=true;return true;}
            MoveChoice(2);
            if(Press(Action.menu_left)||Press(Action.menu_right)){choice=1-choice;dirty=true;}
            int hit=tap?hud.PauseHit(IsCure,true,x,y):-1;
            bool click=hit>=0;
            if(click)choice=hit;
            if(click||Press(Action.menu_select)){
                if(choice==1 && confirmRow==6)return false;
                if(choice==1)Pending=Request.Restart;
                screen=Screen.Pause;choice=confirmRow;dirty=true;
            }
            return true;
        }
        if(cancel){ReturnToMap();return true;}
        MoveChoice(7);
        if(IsCure && choice==5)choice=Press(Action.menu_up)?4:6;
        int target=tap?hud.PauseHit(IsCure,false,x,y):-1;
        bool picked=target>=0;
        if(picked)choice=target;
        if(picked||Press(Action.menu_select)){
            dirty=true;
            switch(choice){
            case 0:ReturnToMap();break;
            case 1:Pending=Request.Load;break;
            case 2:if(session.Started)Pending=Request.Save;else notice="Choose a country first.";break;
            case 3:case 6:hud.RequestConfirm(IsCure,choice==3?GameHud.Prompt.Restart:GameHud.Prompt.Quit,savedDuringPlay);confirmRow=choice;choice=0;screen=Screen.Confirm;Platform.Status("Overlay Confirm");break;
            case 4:Pending=Request.Options;break;
            case 5:Pending=Request.Help;break;
            }
        }
        return true;
    }
    void DrawPause(){
        hud.SmallText();
        hud.PauseWindow(IsCure,screen==Screen.Confirm,choice);
        if(screen==Screen.Pause && !session.Started && notice=="Choose a country first.")
            hud.Text(notice,334,438,304,14,2);
    }
}

sealed partial class Menu {
    bool pausedMenu,replaceSave;
    int saveSlot;
    CampaignSave[] saves;
    ISaves.SaveMetaData[] fileEntries;
    static int SavePercent(double fraction){return double.IsNaN(fraction)?0:(int)Math.Max(0,Math.Min(100,fraction*100));}
    string SlotFolder(int i){return i==0?root:Path.Combine(root,"save-"+(i+1));}
    string[] SaveRows(){
        saves=Enumerable.Range(0,3).Select(i=>CampaignSave.Latest(SlotFolder(i))).ToArray();
        fileEntries=saves.Select((s,i)=>s==null?null:new ISaves.SaveMetaData{
            valid=true,saveSlot=i+1,gameTurn=s.Day,difficulty=(int)s.Difficulty,
            infectedPercent=SavePercent(s.Population>0?(double)s.Infected/s.Population:0),
            deadPercent=SavePercent(s.Population>0?(double)s.Dead/s.Population:0),
            curePercent=SavePercent(s.Research),diseaseName=s.Name??"",date=s.SavedAt,
            diseaseType=s.Type,scenario=s.Scenario??"",gameType=s.Mode,diseaseTypeGui=""
        }).ToArray();
        return saves.Select((s,i)=>(i+1)+"    "+(s==null?"Empty":string.IsNullOrEmpty(s.Name)?s.Type.ToString():s.Name)).ToArray();
    }
    string SaveDetail(int i){
        var s=saves[i];
        if(s==null)return page==Page.Save?"Create new save":"No saved campaign in this slot.";
        return Local(CGameManager.GetDiseaseName(s.Type))+"   /   "+s.Mode+"\n"+Local(CGameManager.DifficultyNames[s.Difficulty])+
            (s.Population<=0?"":"\n\nDay "+s.Day+"\nInfected   "+((double)s.Infected/s.Population).ToString("P2")+"\nDead   "+((double)s.Dead/s.Population).ToString("P2")+"\nResearch   "+s.Research.ToString("P1"));
    }
    void SelectSlot(){
        saveSlot=row;replaceSave=page==Page.Save;
        if(!replaceSave && saves[row]==null){notice="Empty slot";dirty=true;return;}
        if(pausedMenu && saves[row]!=null){Open(Page.Replace);return;}
        FinishSlot();
    }
    void CloseCampaign(){
        if(campaign!=null)campaign.Dispose();
        campaign=null;pausedMenu=false;Controls.Select(controller,ESteamControllerActionSet.Menu);
    }
    void FinishSlot(){
        if(replaceSave){
            string path=SlotFolder(saveSlot);
            try{
                if(saveSlot>0)Directory.CreateDirectory(path);
                if(campaign.Save(path)){ResumePause();return;}
            }catch(IOException e){Platform.Status(e.Message);}
            notice="Save failed";dirty=true;return;
        }
        var save=saves[saveSlot];
        CloseCampaign();
        mode=save.Mode;type=save.Type;scenarioId=save.Scenario;origin=Page.Load;originRow=saveSlot;levelIndex=(int)save.Difficulty;
        Open(Page.Load,saveSlot);Start(save);
    }
    void ResumePause(){
        pausedMenu=false;
        campaign.Configure(fast,clouds,autoPause,origin==Page.Tutorial);Open(Page.Map);
    }
    void UpdateCampaign(){
        if(!campaign.Update()){Back();return;}
        var request=campaign.Pending;campaign.Pending=CampaignView.Request.None;
        if(request==CampaignView.Request.None)return;
        if(request==CampaignView.Request.Restart){
            chosenName=campaign.Pathogen;slots=campaign.Genes;
            CloseCampaign();Open(origin,originRow);Start();return;
        }
        pausedMenu=true;
        Open(request==CampaignView.Request.Load?Page.Load:request==CampaignView.Request.Save?Page.Save:
             request==CampaignView.Request.Options?Page.Options:Page.Help);
    }
}
