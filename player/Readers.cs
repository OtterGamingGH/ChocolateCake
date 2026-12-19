using System;
using System.IO;
using System.Linq;
using ChocolateCake;
using A=ESteamControllerDigitalAction;

sealed partial class Menu {
    bool large,autoPause;
    string[][] helpCards;
    string[] credits;
    Page tutorialParent,infoParent;
    int infoRow,chapter;
    string infoTitle;
    string[][] ReadTable(string file){
        var path=Path.Combine(hud.AssetDirectory,file);
        return File.Exists(path)?File.ReadAllLines(path).Select(l=>l.Split('\t')).ToArray():new string[0][];
    }
    void Sprite(string name,int x,int y,int size){
        if(!hud.Skin(name,x,y,size,size))hud.Icon(name,x,y,size);
    }
    string Record(int i){
        int kind=i<7?i:(int)specialTypes[i-7];
        string path=Path.Combine(root,"speed-"+kind+"-1.txt");
        return "Normal difficulty\n\nYour record\n"+(File.Exists(path)?File.ReadAllText(path)+" days":"No time recorded");
    }
    string Licenses(){
        return "See the licenses folder in the application package for full terms.\n\nMono\nRadical\nvitaGL\nvitaShaRK\nstb_truetype";
    }
    void Info(string title,string text){
        infoParent=page;infoRow=row;infoTitle=title;guide=text;Open(Page.Info);
    }
    void Guide(bool first){
        if(helpCards.Length!=27){Info("How to Play",tips[0]);return;}
        guideParent=page;guideRow=row;chapter=0;Open(Page.Guide);
    }
    void DrawReader(){
        if(page==Page.Info && infoParent==Page.Stats && infoRow==1){
            hud.RecordsWindow(false,0,0);
            hud.Text("Single Player",194,95,260,16);
            hud.Text(guide,209,152,521,16,14);
            return;
        }
        if(page==Page.Info){hud.Window(Heading());hud.Text(guide,129,137,694,large?20:17,14);return;}
        hud.GuideScreen(pausedMenu,chapter);
    }
    bool ReaderInput(){
        int x,y;bool tap=Platform.Touch(out x,out y)!=0;
        if(tap && (page==Page.Guide?x>=165&&x<318&&y>=450:x>=750 && x<853 && y>=63 && y<=108)){Back();return true;}
        if(page==Page.Info){if(Press(A.menu_select)||(tap&&infoParent==Page.Stats&&x<339&&y>454))Back();return true;}
        if(tap && x>=165 && x<323 && y>=96 && y<420)chapter=(y-96)/36;
        else if(Press(A.menu_up)||Press(A.menu_left))chapter=(chapter+8)%9;
        else if(Press(A.menu_down)||Press(A.menu_right)||Press(A.menu_select))chapter=(chapter+1)%9;
        else return true;
        dirty=true;return true;
    }
    void DrawExit(){
        hud.PauseWindow(page==Page.Replace&&BlueOptions,true,row);
    }
    bool ExitInput(){
        int x,y;
        if(Platform.Touch(out x,out y)!=0){
            int hit=hud.PauseHit(page==Page.Replace&&BlueOptions,true,x,y);
            if(hit>=0){row=hit;return Activate();}
        }
        if(Press(A.menu_up)||Press(A.menu_left)||Press(A.menu_down)||Press(A.menu_right)){row=1-row;dirty=true;}
        return !Press(A.menu_select)||Activate();
    }
}
