using System;
using System.IO;
using System.Linq;
using ChocolateCake;
using A=ESteamControllerDigitalAction;

sealed partial class Menu {
    int master=100,filter;
    bool originalAwards;
    EAchievement[] allAwards;
    static readonly int[] OptionsOrder={3,0,1,2,4};
    bool BlueOptions {get{return pausedMenu && mode==IGame.GameType.Cure;}}
    // Paused gameplay can have a changing world backdrop. Gate only the
    // front-end; the opt-out retains the original path for A/B tests.
    readonly bool dirtyOnlyOptions=Environment.GetEnvironmentVariable("CC_NGUI_DIRTY_ONLY")!="0";
    bool DirtyOnlyOptions {get{return dirtyOnlyOptions && !pausedMenu;}}
    int VolumeLevel(int n){return n==0?master:n==1?music:effects;}
    void ApplyVolume(){hud.SetVolumes(master,music,effects);}
    void SetAwardFilter(int value){
        filter=value;row=0;
        awards=originalAwards?allAwards.Where(a=>Trophies.Earned(a)==(value==0)).ToArray():
            allAwards.Where(a=>value==0||Trophies.Earned(a)==(value==1)).ToArray();
        if(!originalAwards)cachedRows=Rows();
        dirty=true;
    }
    void DrawOptions(){
        int tab=page==Page.Settings?settingsTab:row;
        hud.OptionsWindow(BlueOptions,tab,page==Page.Settings?row:-1,master,music,effects);
        if(hud.AutoPauseWindow(BlueOptions,tab,autoPause))return;
        if(tab!=0){
            string caption=tab==1?"Clouds":tab==2?"Cursor speed":tab==3?"Auto-pause news":"Large descriptions";
            string val=tab==2?(fast?"Fast":"Normal"):(tab==1?clouds:tab==3?autoPause:large)?"On":"Off";
            hud.Text("Vita port options",188,153,295,13);
            hud.Text(caption,188,180,295,18);
            hud.Text("<     "+val+"     >",534,180,215,18,1,page==Page.Settings);
            hud.Text(tab==1?"Show moving clouds above the world map.":tab==2?"Left stick   Move cursor\nRight stick   Zoom\nSquare   Disease\nTriangle   World\nStart   Pause":tab==3?"Stop time and open News when a new report appears.":"Increase description text size in supported menus.",188,229,573,16,6);
        }
    }
    bool OptionsInput(){
        int x,y;
        if(Platform.Touch(out x,out y)!=0){
            int level;
            int hit=hud.OptionsHit(BlueOptions,x,y,out level);
            if(hit==-2){Back();return true;}
            int tab=page==Page.Options?row:settingsTab;
            if(hit>=0 && level<0){
                if(page!=Page.Settings||settingsTab!=hit){settingsTab=hit;Open(Page.Settings);}
                return true;
            }
            if(tab==3&&hud.OriginalAutoPauseAvailable()){
                int dir=hud.AutoPauseHit(BlueOptions,x,y);
                if(dir!=0){
                    if(page==Page.Options){settingsTab=tab;Open(Page.Settings);}
                    ChangeSetting(dir);
                }
                return true;
            }
            if(hit>=0 && tab==0){
                if(page==Page.Options){settingsTab=0;Open(Page.Settings);}
                bool focusChanged=row!=hit;
                row=hit;
                ChangeSetting(0,level,focusChanged);
            }else if(tab!=0&&x>=515&&x<761&&y>=165&&y<218){
                if(page==Page.Options){settingsTab=tab;Open(Page.Settings);}
                ChangeSetting(1);
            }
            return true;
        }
        int dx=Press(A.menu_right)?1:Press(A.menu_left)?-1:0;
        int dy=Press(A.menu_down)?1:Press(A.menu_up)?-1:0;
        if(page==Page.Settings && dx!=0)ChangeSetting(dx);
        else if(page==Page.Options && (dx!=0||dy!=0)){row=OptionsOrder[(Array.IndexOf(OptionsOrder,row)+5+(dx!=0?dx:dy))%5];dirty=true;}
        else if(dx!=0||dy!=0){
            int next=(row+cachedRows.Length+(dy!=0?dy:dx))%cachedRows.Length;
            if(!DirtyOnlyOptions || row!=next)dirty=true;
            row=next;
        }
        return !Press(A.menu_select)||Activate();
    }
    void DrawAwards(){
        hud.RecordsWindow(true,allAwards.Count(Trophies.Earned),allAwards.Length);
        string[] names={"All","Completed","Incomplete"};
        for(int i=0;i<3;i++)hud.Text(names[i],196+i*152,94,144,14,1,filter==i);
        if(awards.Length==0){hud.Text("No achievements in this category.",200,198,480,17);return;}
        int first=Math.Min(Math.Max(0,row-2),Math.Max(0,awards.Length-5));
        for(int i=first;i<Math.Min(awards.Length,first+5);i++){
            int y=151+(i-first)*60;
            hud.Text(cachedRows[i],260,y,470,15,1,i==row);
            hud.Text(awards[i]==EAchievement.A_Fully_Evolved?"Unlock all other Trophies":Local(CGameManager.GetAchievementDescription(awards[i])),260,y+19,475,12,2);
        }
        hud.Text((row+1)+" / "+awards.Length,663,467,120,14);
    }
    void DrawAwardIcons(){
        int first=Math.Min(Math.Max(0,row-2),Math.Max(0,awards.Length-5));
        for(int i=first;i<Math.Min(awards.Length,first+5);i++)
            Sprite(Icon(i),204,149+(i-first)*60,42);
    }
    void ScrollAwards(int index){
        int next=Math.Max(0,Math.Min(hud.AwardScrollLimit(awards.Length),index));
        if(next==row)return;
        row=next;dirty=true;
    }
    bool OriginalAwardsInput(){
        int x,y;
        if(Platform.Touch(out x,out y)!=0){
            float fraction;
            switch(hud.AchievementsHit(x,y,out fraction)){
            case GameHud.AchievementAction.Complete:SetAwardFilter(0);break;
            case GameHud.AchievementAction.Incomplete:SetAwardFilter(1);break;
            case GameHud.AchievementAction.Back:Back();break;
            case GameHud.AchievementAction.Up:ScrollAwards(row-1);break;
            case GameHud.AchievementAction.Down:ScrollAwards(row+1);break;
            case GameHud.AchievementAction.Scroll:ScrollAwards(UnityEngine.Mathf.RoundToInt(fraction*hud.AwardScrollLimit(awards.Length)));break;
            }
            return true;
        }
        if(Press(A.menu_left)||Press(A.menu_right)){SetAwardFilter(1-filter);return true;}
        float wheel=Platform.Pinch();
        int dir=controller.GetAction(A.menu_up)||wheel>1.05f?-1:controller.GetAction(A.menu_down)||wheel<.95f?1:0;
        if(dir!=0 && (dir!=held||UnityEngine.Time.unscaledTime>=repeat)){
            repeat=UnityEngine.Time.unscaledTime+(dir!=held?.32f:.085f);
            ScrollAwards(row+dir);
        }
        held=dir;return true;
    }
    bool AwardsInput(){
        if(originalAwards)return OriginalAwardsInput();
        int x,y,n=awards.Length;
        if(Platform.Touch(out x,out y)!=0){
            if(x>=170&&x<329&&y>=455)Back();
            else if(x>=178&&x<634&&y>=77&&y<124)SetAwardFilter((x-178)/152);
            else if(n>0&&y>=143&&y<443&&x>=172&&x<809){
                row=x>=755?(y-143)*(n-1)/299:Math.Min(n-1,Math.Min(Math.Max(0,row-2),Math.Max(0,n-5))+(y-143)/60);
                dirty=true;
            }
            return true;
        }
        if(Press(A.menu_left)||Press(A.menu_right)){SetAwardFilter((filter+(Press(A.menu_right)?1:2))%3);return true;}
        float wheel=Platform.Pinch();
        int dir=controller.GetAction(A.menu_up)||wheel>1.05f?-1:controller.GetAction(A.menu_down)||wheel<.95f?1:0;
        if(n>0 && dir!=0 && (dir!=held||UnityEngine.Time.unscaledTime>=repeat)){
            repeat=UnityEngine.Time.unscaledTime+(dir!=held?.32f:.085f);
            row=(row+n+dir)%n;dirty=true;
        }
        held=dir;return true;
    }
    bool Narrow {get{return page==Page.About||page==Page.Help||page==Page.Tutorial;}}
    void DrawNarrow(){
        int top=272-(cachedRows.Length*45+100)/2;
        hud.Panel(292,top,376,cachedRows.Length*45+100);
        hud.Text(Heading(),321,top+14,320,22);
        hud.Skin("Header_Underline",315,top+42,320,6);
        for(int i=0;i<cachedRows.Length;i++)hud.Button(cachedRows[i],319,top+53+45*i,316,39,i==row);
        hud.Button("Back",319,top+53+45*cachedRows.Length,151,35,false);
    }
}
