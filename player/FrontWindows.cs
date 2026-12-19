using System;
using System.IO;
using System.Linq;
using ChocolateCake;
using A=ESteamControllerDigitalAction;
using F=ChocolateCake.GameHud.Front;

sealed partial class Menu {
    void DrawMode(){
        hud.Begin();hud.SmallText();
        hud.PreviewMode(row,ngui.ModeTitle,ngui.ModeText);
        hud.Present();
    }
    void DrawFiles(){
        if(hud.OriginalFileWindow(pausedMenu,page==Page.Save,mode,row,fileEntries))return;
        hud.FileWindow(pausedMenu,page==Page.Save,BlueOptions);
        for(int i=0;i<3;i++){
            int y=134+i*94;
            hud.Text((i==row?"›  ":"   ")+cachedRows[i],195,y,273,16,1,i==row);
            if(saves[i]!=null)hud.Text(SaveDetail(i),212,y+25,256,12,3);
        }
        hud.Center(cachedRows[row],536,147,250,17,2);
        hud.Center(SaveDetail(row),545,208,235,14,9);
    }
    void DrawBrowser(){
        hud.BrowserWindow(feed==0,request!=0);
        for(int i=0;i<feeds.Length;i++)hud.Text(feeds[i],70+i*145,92,134,15,1,i==feed);
        int start=First(cachedRows.Length);
        for(int i=start;i<Math.Min(start+Visible,cachedRows.Length);i++){
            int y=150+(i-start)*39;
            hud.Text((i==row?">   ":"     ")+cachedRows[i],71,y,461,15,1,i==row);
            if(feed>0 && entries.Length>i)hud.Text(entries[i].VoteUps.ToString()+" +",564,y,70,13);
        }
        hud.Center(cachedRows[row],697,106,200,16,3);
        hud.Text(BrowserDetail(),697,174,205,13,16);
        if(feed!=0)hud.Text(entries.Length==12?"Triangle   Next page":offset>0?"Triangle   First page":"",63,443,238,12);
        hud.Center((row+1)+" / "+cachedRows.Length,282,443,125,13,1);
    }
    bool officialSorted;
    int[] officialRecorded;
    void DrawOriginalList(){
        if(page==Page.Scenarios&&hud.OfficialScenariosWindow(scenarios,row,officialRecorded))return;
        bool speed=page==Page.Speed;
        hud.ListWindow(speed?F.Speed:F.Official,cachedRows[row]);
        int start=First(cachedRows.Length);
        for(int i=start;i<Math.Min(start+Visible,cachedRows.Length);i++){
            int y=(speed?171:159)+(i-start)*34;
            hud.Text((i==row?">  ":"    ")+cachedRows[i],191,y,291,14,1,row==i);
        }
        hud.Center((row+1)+" / "+cachedRows.Length,271,speed?418:400,137,12,1);
        if(!speed)hud.Center(cachedRows[row],586,115,208,17,2);
        hud.Text(speed?Record(row):Detail(),586,174,204,13,14);
        if(!speed)hud.Center("Play",604,415,160,14,1);
    }
    void DrawDaily(){
        hud.MissionWindow(missions,row,MissionDetails(row));
    }
    string StatsDescription(){
        return row==0?"Online leaderboards are unavailable.":row==1?"View recorded games and speed run times.":AchievementProgress();
    }
    bool DrawFront(){
        switch(page){
        case Page.Outbreak:DrawDaily();break;
        case Page.Loadout:hud.OriginWindow(SelectedMission,row);break;
        case Page.Custom:DrawBrowser();break;
        case Page.Scenarios:case Page.Speed:DrawOriginalList();break;
        case Page.Load:case Page.Save:DrawFiles();break;
        case Page.Help:if(pausedMenu)return false;hud.HelpInfo(row);break;
        case Page.Stats:hud.StatsWindow(row,cachedRows[row],StatsDescription());break;
        case Page.Licenses:case Page.Privacy:hud.TextWindow(page==Page.Licenses?F.Licenses:F.Privacy,row);break;
        case Page.Report:
            hud.TextWindow(F.Report,0);
            hud.Text("Plague Inc : Evolved  01.25",204,136,534,16);
            hud.Text("Online bug reports are unavailable. The local log is saved in ux0:data/Evolved/runtime.log.",204,230,515,14,4);
            break;
        case Page.Credits:
            hud.TextWindow(F.Credits,row);
            for(int i=0;i<16 && i+row<credits.Length;i++)hud.Center(credits[row+i],216,116+i*18,532,13,1);
            break;
        default:return false;
        }
        return true;
    }
    void OpenTutorial(){
        scenarioSpecial=false;scenarioId=null;
        tutorialParent=page;mode=title.SelectMode(6);Open(Page.Tutorial);
    }
    bool FrontTap(int x,int y){
        int hit=-1;
        switch(page){
        case Page.Single:
            if(x>=518&&x<=678&&y>=414&&y<=448)return Activate();
            if(x>=518&&x<=678&&y>=357&&y<=395&&(row==0||row==2)){OpenTutorial();return true;}
            return false;
        case Page.Help:if(pausedMenu)return false;hit=hud.HelpHit(x,y);break;
        case Page.Stats:
            if(y>=413&&y<457){if(x<480)Back();else Activate();return true;}
            if(x>=260&&x<=450&&y>=180&&y<318)hit=(y-180)/46;break;
        case Page.Loadout:
            if(y>473&&x<200){Back();return true;}
            if(y>=100&&y<=427&&x>=110&&x<860)hit=(x-110)/250;break;
        case Page.Outbreak:
            if(y>465&&x<195){Back();return true;}
            if(x>690&&y>=428)return Activate();
            if(x<666)hit=hud.MissionHit(missions,x,y);break;
        case Page.Save:case Page.Load:
            if(hud.OriginalFileHit(pausedMenu,page==Page.Save,mode,x,y,out hit)){
                if(hit==3){Back();return true;}
                if(hit==4)return Activate();
                break;
            }
            if(y>=441&&y<=492){if(x<326)Back();else if(x>642)Activate();return true;}
            if(x>=168&&x<503&&y>=112&&y<394)hit=(y-112)/94;break;
        case Page.Scenarios:case Page.Speed:
            if(page==Page.Scenarios&&hud.OriginalOfficialAvailable()){
                hit=hud.OfficialScenarioHit(x,y);
                if(hit==-2){Back();return true;}
                if(hit==-3)return Activate();
                if(hit==-4)hit=Math.Max(0,row-1);
                if(hit==-5)hit=Math.Min(cachedRows.Length-1,row+1);
                if(hit==-6){dirty=true;return true;}
                if(hit>=0&&hit<cachedRows.Length){row=hit;dirty=true;}
                return true;
            }
            bool speed=page==Page.Speed;
            if(x>=560&&y>=392)return Activate();
            if(y>=(speed?430:403)&&x<=334){Back();return true;}
            if(x>=165&&x<=520&&y>=(speed?163:151))hit=First(cachedRows.Length)+(y-(speed?163:151))/34;
            break;
        case Page.Custom:
            if(y>465&&x<250){Back();return true;}
            if(y>=68&&y<=125&&x>=55&&x<635){Browse((x-55)/145);return true;}
            if(x>687&&y>=410)return Activate();
            if(x<643&&y>=143&&y<416)hit=First(cachedRows.Length)+(y-143)/39;
            if(feed>0&&x<304&&y>=429&&y<465){Browse(feed,entries.Length==12?offset+12:0);return true;}
            break;
        case Page.Credits:case Page.Report:case Page.Licenses:case Page.Privacy:
            if(y>415 && x<=360)Back();
            else {row=Math.Max(0,Math.Min(cachedRows.Length-1,row+(y<270?-1:1)));dirty=true;}
            return true;
        default:return false;
        }
        if(hit>=0&&hit<cachedRows.Length){
            bool choose=hit==row||page==Page.Loadout||page==Page.Help;
            row=hit;dirty=true;
            if(choose)Activate();
        }
        return true;
    }
}
