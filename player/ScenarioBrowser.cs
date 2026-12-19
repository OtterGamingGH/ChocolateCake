using System;
using System.IO;
using System.Text;
using System.Linq;
using ChocolateCake;
using SimpleJSON;
using A=ESteamControllerDigitalAction;

sealed partial class Menu {
    static readonly string[] feeds={"Local","Featured","New","All"};
    const string server="https://s.ndemiccreations.com/plague/scenarios";
    CustomScenarioMetadata[] entries=new CustomScenarioMetadata[0];
    int feed,offset,request;
    long customId;
    bool discarded;
    string webNotice="";
    string[] BrowserRows(){
        if(feed==0){
            localRows=LocalScenarios.Index();
            return localRows.Length==0?new[]{"Local scenarios"}:localRows.Select(a=>a[1]).ToArray();
        }
        if(entries.Length==0)return new[]{feeds[feed]};
        return entries.Select(e=>e.Title).ToArray();
    }
    void RefreshBrowser(int focus=0){
        cachedRows=BrowserRows();row=Math.Max(0,Math.Min(focus,cachedRows.Length-1));dirty=true;
    }
    string BrowserDetail(){
        if(webNotice!="")return webNotice;
        if(feed==0)return localRows.Length>0?localRows[row][4]:"No local scenarios. Press Right to browse Featured, New or All.";
        if(entries.Length==0)return "No scenarios found.";
        return entries[row].Author+"\n"+entries[row].Description;
    }
    void BeginWeb(int stage,string url){
        if(request!=0)return;
        if(Platform.WebBegin(url)==0){webNotice="Could not start download.";dirty=true;return;}
        request=stage;discarded=false;
        webNotice=stage==1?"Loading scenarios...":"Downloading scenario...";
        Platform.Status("Scenario request stage="+stage+" feed="+feeds[feed]+" offset="+offset);
        dirty=true;
    }
    void Browse(int next,int from=0){
        if(request!=0)return;
        feed=next;offset=Math.Max(0,from);
        webNotice="";entries=new CustomScenarioMetadata[0];
        RefreshBrowser();
        if(feed!=0)BeginWeb(1,server+"?count=12"+(offset>0?"&from="+offset:"")+"&platform=windows&tab="+feeds[feed].ToLowerInvariant());
    }
    void UpdateWeb(){
        if(request==0)return;
        int code;byte[] data=Platform.WebPoll(out code);
        if(data==null)return;
        int stage=request;request=0;
        if(discarded || page!=Page.Custom)return;
        dirty=true;
        try{
            if(code!=200)throw new IOException(code<0?"Network error "+code:"Server response "+code);
            webNotice="";
            if(stage==1){
                var list=JSON.Parse(Encoding.UTF8.GetString(data))["scenarioMetaDataArray"].AsArray;
                if(list==null || list.Count>100)throw new InvalidDataException("Invalid catalog");
                entries=Enumerable.Range(0,list.Count).Select(i=>CustomScenarioMetadata.FromJson(list[i])).Where(m=>m.Id>0 && !string.IsNullOrEmpty(m.Title)).ToArray();
                RefreshBrowser();
                Platform.Status("Scenario catalog "+feeds[feed]+" results="+entries.Length);
            }else if(stage==2){
                string url=JSON.Parse(Encoding.UTF8.GetString(data))["downloadUrl"];
                if(string.IsNullOrEmpty(url))throw new IOException("No package available");
                BeginWeb(3,url);
            }else{
                ScenarioArchive.Install(customId,data);
                ShowInstalled();
            }
        }catch(Exception e){
            webNotice=e.Message+"\nPress Cross to retry.";
            Platform.Status("Scenario transfer failed stage="+stage+" "+e.GetType().Name+" status="+code);
        }
    }
    void ShowInstalled(){
        Browse(0);
        row=Math.Max(0,Array.FindIndex(localRows,s=>s[0]==ScenarioArchive.Key(customId)));
        dirty=true;
    }
    bool BrowseInput(){
        if(request!=0)return true;
        if(Press(A.menu_left)||Press(A.menu_right)){Browse((feed+(Press(A.menu_right)?1:3))%4);return true;}
        if(feed>0 && Press(A.menu_altsubmit)){Browse(feed,entries.Length==12?offset+12:0);return true;}
        return false;
    }
    bool DownloadSelected(){
        if(feed==0){if(localRows.Length==0){Browse(1);return true;}return false;}
        if(entries.Length==0){Browse(feed,offset);return true;}
        customId=entries[row].Id;
        if(Directory.Exists(Path.Combine(LocalScenarios.Folder,ScenarioArchive.Key(customId))))ShowInstalled();
        else BeginWeb(2,server+"_download?id="+customId);
        return true;
    }
}
