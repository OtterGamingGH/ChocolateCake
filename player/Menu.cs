using System;
using System.IO;
using System.Linq;
using ChocolateCake;
using UnityEngine;
using D=Disease.EDiseaseType;
using Mode=IGame.GameType;
using A=ESteamControllerDigitalAction;

sealed partial class Menu : IDisposable {
    enum Page { Title, Single, Load, Options, Help, Exit, Map, Plague, Trophies, Settings, Difficulty, Scenarios, Special, Cure, Guide, Genes, Name, Speed, Custom, Tutorial, About, Credits, Info, Save, Replace, Outbreak, Loadout, Stats, Licenses, Privacy, Report }
    readonly Scene scene;
    readonly CSteamControllerManager controller;
    readonly string root,content;
    readonly TitleRoutes title;
    readonly NguiMenu ngui;
    readonly GameHud hud;
    readonly string[][] scenarios,cures;
    string[][] localRows=new string[0][];
    EAchievement[] awards;
    readonly string[] titleRows={"Single Player","Load Game","","Stats & Leaderboards","Options","Help & Info","Exit Game"};
    readonly string[] modes={"Main Game","Outbreak","Cure Mode","Speed Run","Official Scenarios","Custom Scenarios"};
    readonly string[] standard={"Bacteria","Virus","Fungus","Parasite","Prion","Nano-Virus","Bio-Weapon"};
    readonly string[] specialIcons={"Neurax","Necroa","Simian_flu","Vampire","Xenolith_type"};
    readonly D[] specialTypes={D.NEURAX,D.NECROA,D.SIMIAN_FLU,D.VAMPIRE,D.XENOLITH_TYPE};
    readonly string[] tips={
        "Use the left stick to move the map cursor. Move the right stick up or down to zoom. Tap a country or press Cross to select it.",
        "Square opens evolution. Select a hex to inspect it. Cross evolves the selected trait. Triangle devolves it. Touch the tabs to change categories.",
        "Choose a headquarters in Cure Mode. Fund initiatives, monitor Authority and direct field operatives to a selected country.",
        "Start opens the pause menu. Save a campaign there and choose Load Game on the title screen to continue."
    };
    Page page,origin,guideParent;
    Mode mode;
    D type;
    string scenarioId,notice="",guide="";
    int row,titleRow,modeRow,originRow,settingsTab,held;
    string[] cachedRows;
    float repeat;
    bool custom,dirty;
    int music,effects;
    bool fast,clouds;
    CampaignView campaign;
    public Menu(Scene scene,CSteamControllerManager controller,string root,string uiPath,string content){
        this.scene=scene;this.controller=controller;this.root=root;this.content=content;
        fast=File.Exists(Path.Combine(root,"fast-cursor.cfg"));
        clouds=!File.Exists(Path.Combine(root,"clouds-off.cfg"));
        master=ReadVolume("master");music=ReadVolume("music");effects=ReadVolume("effects");
        autoPause=File.Exists(Path.Combine(root,"auto-pause.cfg"));large=File.Exists(Path.Combine(root,"large-text.cfg"));
        // Keep AOT campaign data separate, but carry over earned local records.
        Trophies.Open(root,root=="/ux0:data/ChocolateCake/AOT"?"/ux0:data/Evolved":null);
        CheckStandard(root);
        ngui=new NguiMenu(scene,uiPath,content);
        hud=ngui.CreateGameHud(Path.GetDirectoryName(uiPath));
        ApplyVolume();
        LocalScenarios.Folder=Path.Combine(root,"Scenarios");
        setupRules=ReadTable("rules.tsv");
        helpCards=ReadTable("guide.tsv");
        string creditsPath=Path.Combine(hud.AssetDirectory,"credits.txt");
        credits=File.Exists(creditsPath)?File.ReadAllLines(creditsPath).Distinct().Select(Local).Where(t=>t.Length>0 && !t.StartsWith("FE_")).ToArray():new[]{"Ndemic Creations"};
        var catalog=File.ReadAllLines(Path.Combine(hud.AssetDirectory,"scenarios.tsv")).Select(l=>l.Split('\t')).ToArray();
        scenarios=catalog.Where(s=>s[2]!="cure").OrderBy(s=>s[1],StringComparer.Ordinal).ToArray();
        Trophies.SetScenarios(scenarios.Select(s=>s[0]).ToArray());
        cures=catalog.Where(s=>s[2]=="cure").OrderBy(s=>Array.IndexOf(standard,s[1])<0?10:Array.IndexOf(standard,s[1])).ToArray();
        title=new TitleRoutes(scene,ShowRoute);ngui.BindRoutes(title);
        Controls.Select(controller,ESteamControllerActionSet.Menu);
        Open(Page.Title);
    }
    void ShowRoute(TitleRoutes.Route route){
        switch(route){
        case TitleRoutes.Route.SinglePlayer:Open(Page.Single);break;
        case TitleRoutes.Route.Load:Open(Page.Load);break;
        case TitleRoutes.Route.Options:Open(Page.Options);break;
        case TitleRoutes.Route.Speed:Open(Page.Speed);break;
        case TitleRoutes.Route.Official:Open(Page.Scenarios);break;
        case TitleRoutes.Route.Custom:Open(Page.Custom);break;
        case TitleRoutes.Route.Credits:Open(Page.Credits);break;
        case TitleRoutes.Route.Licenses:Open(Page.Licenses);break;
        case TitleRoutes.Route.Leaderboards:Open(Page.Stats);break;
        case TitleRoutes.Route.Guide:Guide(false);break;
        }
    }
    int ReadVolume(string key){int n;string f=Path.Combine(root,key+".cfg");return File.Exists(f)&&int.TryParse(File.ReadAllText(f),out n)?Math.Max(0,Math.Min(100,n)):100;}
    void Flag(string key,bool on){string f=Path.Combine(root,key+".cfg");if(on)File.WriteAllText(f,"1");else if(File.Exists(f))File.Delete(f);}
    void Open(Page next,int focus=0){
        Platform.Status("Menu transition from="+page+" row="+row+" to="+next+" focus="+focus+" mode="+mode);
        if(page==Page.Title)titleRow=row;
        if(page==Page.Single)modeRow=row;
        if(page==Page.Map && campaign!=null && !pausedMenu){campaign.Dispose();campaign=null;Controls.Select(controller,ESteamControllerActionSet.Menu);}
        if(next==Page.Title)title.ReturnToTitle();
        page=next;row=next==Page.Title?titleRow:focus;
        if(page==Page.Exit)hud.RequestConfirm(false,GameHud.Prompt.Exit,false,title);
        if(page==Page.Replace)hud.RequestConfirm(BlueOptions,replaceSave?GameHud.Prompt.Overwrite:GameHud.Prompt.Load);
        Platform.Status("Screen "+page);
        notice="";held=0;dirty=true;
        if(page==Page.Scenarios && hud.OriginalOfficialAvailable()){
            string picked=focus>=0&&focus<scenarios.Length?scenarios[focus][0]:null;
            if(!officialSorted){
                Array.Sort(scenarios,(a,b)=>{
                    int order=hud.OfficialCreatedOrder(b[0]).CompareTo(hud.OfficialCreatedOrder(a[0]));
                    return order!=0?order:StringComparer.Ordinal.Compare(a[1],b[1]);
                });
                officialSorted=true;
            }
            if(picked!=null && focus>0)row=Math.Max(0,Array.FindIndex(scenarios,s=>s[0]==picked));
            officialRecorded=Trophies.OfficialRecordedFloor(scenarios.Select(s=>s[0]).ToArray());
            hud.EnterOfficialScenarios();
        }
        if(page==Page.Trophies){
            originalAwards=hud.OriginalAwardsAvailable();
            var included=Enum.GetValues(typeof(EAchievement)).Cast<EAchievement>().Where(Trophies.Included);
            allAwards=(originalAwards?included:included.OrderByDescending(Trophies.Earned).ThenBy(a=>(int)a)).ToArray();
            SetAwardFilter(0);
        }
        cachedRows=page==Page.Map?null:Rows();if(Picker)InitPicker();
        custom=page!=Page.Map && (!ngui.Imported || page!=Page.Title && page!=Page.Single);
        hud.Hide();
        ngui.Select(custom || page==Page.Map?6:(int)page,row);
        Platform.Status("Menu bound page="+page+" row="+row+" rows="+(cachedRows==null?0:cachedRows.Length)+
            " prefab="+ngui.Imported+" managedBytes="+GC.GetTotalMemory(false));
    }
    bool scenarioSpecial;
    string[] Rows(){
        switch(page){
        case Page.Title:return titleRows;
        case Page.Single:return modes;
        case Page.Outbreak:return missions.Select(m=>m.name).ToArray();
        case Page.Loadout:return SelectedMission.loadoutOptions.Select(l=>Local(l.name)).ToArray();
        case Page.Plague:if(MainPicker)return hud.ActiveTypes(false).Select(t=>Local(CGameManager.GetDiseaseName(t))).ToArray();return Enumerable.Range(0,standard.Length).Select(i=>Local(CGameManager.GetDiseaseName((D)i))).Concat(scenarioSpecial?new[]{"Special Plagues"}:new string[0]).ToArray();
        case Page.Special:return specialTypes.Select(t=>Local(CGameManager.GetDiseaseName(t))).ToArray();
        case Page.Scenarios:return scenarios.Select(s=>s[1]).ToArray();
        case Page.Cure:return cures.Select(s=>s[1]).ToArray();
        case Page.Difficulty:return Enumerable.Range(0,4).Select(i=>Local(CGameManager.DifficultyNames[(uint)i])).ToArray();
        case Page.Speed:return standard.Concat(specialTypes.Select(t=>Local(CGameManager.GetDiseaseName(t)))).ToArray();
        case Page.Custom:return BrowserRows();
        case Page.Tutorial:return new[]{"Getting started","Practice game","How to Play"};
        case Page.About:return new[]{"Plague Inc: Evolved","Credits","Licenses","Achievements"};
        case Page.Credits:return credits;
        case Page.Info:return new[]{"Back"};
        case Page.Options:return new[]{"Audio","Graphics","Controls","Gameplay","Accessibility"};
        case Page.Settings:return settingsTab==0?new[]{"Master   "+master+"%","Music   "+music+"%","Sound effects   "+effects+"%"}:settingsTab==1?new[]{"Clouds   "+(clouds?"On":"Off")}:settingsTab==2?new[]{"Cursor speed   "+(fast?"Fast":"Normal")}:settingsTab==3?new[]{"Auto-pause news   "+(autoPause?"On":"Off")}:new[]{"Large descriptions   "+(large?"On":"Off")};
        case Page.Help:return pausedMenu?new[]{"How to Play","Tutorial","Map controls","Evolution","Cure Mode","Saving a game","About"}:new[]{"Report Bug","How to Play","Credits","Privacy Policy","Licenses","Back"};
        case Page.Stats:return new[]{"Leaderboards","Statistics","Achievements"};
        case Page.Privacy:case Page.Licenses:
            return Enumerable.Range(1,hud.CountPages(page==Page.Privacy?GameHud.Front.Privacy:GameHud.Front.Licenses)).Select(n=>n.ToString()).ToArray();
        case Page.Report:return new[]{"Back"};
        case Page.Exit:return new[]{"Keep playing","Exit game"};
        case Page.Save:case Page.Load:return SaveRows();
        case Page.Replace:return new[]{"Cancel",replaceSave?"Overwrite":"Load"};
        case Page.Trophies:return originalAwards?Array.Empty<string>():awards.Select(a=>Local(CGameManager.GetAchievementTitle(a))).ToArray();
        default:return new[]{"Back"};
        }
    }
    static string Local(string key){if(key=="STEAM_NanoVirus_Victory_Text")key="STEAM_Nano_Virus_Victory_Text";if(string.IsNullOrEmpty(key))return "";var t=CLocalisationManager.GetTextFromLanguage("English",key);return string.IsNullOrEmpty(t)||t.StartsWith("Cannot find ")?key:t;}
    string Heading(){
        switch(page){
        case Page.Plague:return mode==Mode.SpeedRun?"Speed Run  /  Plague Type":Local("FE_Plagues_Plague_Type_Title");
        case Page.Single:return "Single Player";
        case Page.Outbreak:return "Outbreak";
        case Page.Loadout:return "Select a Loadout";
        case Page.Cure:return "The Cure  /  Select Outbreak";
        case Page.Special:return "Special Plagues";
        case Page.Scenarios:return "Official Scenarios";
        case Page.Title:return "Main Menu";
        case Page.Exit:return "Exit Game";
        case Page.Help:return "Help & Info";
        case Page.Load:return "Load Game";
        case Page.Save:return "Save Game";
        case Page.Replace:return replaceSave?"Overwrite save?":"Load saved campaign?";
        case Page.Difficulty:return Local("FE_Plagues_Difficulty_Title");
        case Page.Speed:return "Speed Run";
        case Page.Custom:return "Custom Scenarios    <  "+feeds[feed]+"  >";
        case Page.Tutorial:return "Tutorial";
        case Page.Info:return infoTitle;
        case Page.Settings:return new[]{"Audio","Graphics","Controls","Gameplay","Accessibility"}[settingsTab];
        case Page.Guide:return "How to Play";
        case Page.Trophies:return "Achievements   "+awards.Count(Trophies.Earned)+" / "+awards.Length;
        default:return page.ToString();
        }
    }
    string Icon(int i){
        if(page==Page.Speed)return i<7?standard[i].Replace('-','_'):specialIcons[i-7];
        if(page==Page.Difficulty)return CGameManager.DifficultyIcons[(uint)i];
        if(page==Page.Plague)return i==standard.Length?specialIcons[0]:standard[i].Replace('-','_');
        if(page==Page.Special)return specialIcons[i];
        if(page==Page.Cure)return cures[i][1].Replace('-','_').Replace(' ','_');
        if(page==Page.Scenarios)return scenarios[i][3];
        if(page==Page.Trophies)return Trophies.Earned(awards[i])?awards[i].ToString():"Locked_Icon";
        return "";
    }
    string Detail(){
        if(notice.Length>0)return notice;
        switch(page){
        case Page.Outbreak:return MissionDetails(row);
        case Page.Loadout:return LoadoutDetails(row);
        case Page.Scenarios:return scenarios[row][4];
        case Page.Cure:return cures[row][4];
        case Page.Plague:return row==standard.Length?"Select a special plague for this scenario.":Local(CGameManager.DiseaseDescriptions[(D)row]);
        case Page.Special:return Local(CGameManager.DiseaseDescriptions[specialTypes[row]]);
        case Page.Trophies:return (Trophies.Earned(awards[row])?"Unlocked\n":"Locked\n")+Local(CGameManager.GetAchievementDescription(awards[row]));
        case Page.Help:return row==0?"Explore the nine chapters of the game guide.":row==1?"Learn how to start a new game.":row==6?"Game information, credits and licenses.":tips[row-2];
        case Page.Speed:return Record(row);
        case Page.Tutorial:return row==0?tips[0]:row==1?"Start a Casual Bacteria campaign with on-screen guidance.":"Browse all nine chapters.";
        case Page.Custom:return BrowserDetail();
        case Page.About:return row==0?"Ndemic Creations\nPlague Inc: Evolved":row==1?"View the original game credits.":row==2?"Third-party licenses.":AchievementProgress();
        case Page.Credits:return credits[row];
        case Page.Guide:return guide;
        case Page.Settings:return settingsTab==0?"Left / Right changes volume.":settingsTab==1?"Show moving clouds over the world map.":settingsTab==2?"Adjust how quickly the map cursor moves.":settingsTab==3?"Pause when a new report appears.":"Increase the text size in menu descriptions.";
        case Page.Exit:return "Are you sure you want to exit Plague Inc: Evolved?";
        case Page.Difficulty:return mode==Mode.Cure?Local(CGameManager.CureDifficultyLabel[row])+"\n"+string.Join("\n",CGameManager.CureDifficultyBullets[row].Select(Local).ToArray()):Local(CGameManager.DifficultyDescriptions[(uint)row]);
        case Page.Save:case Page.Load:return SaveDetail(row);
        case Page.Replace:return replaceSave?"Replace this saved game? The previous generation is retained for recovery.":"Unsaved progress in the current campaign will be lost.";
        default:return "";
        }
    }
    const int Visible=7,Top=125,Stride=48;
    int First(int count){return Math.Min(Math.Max(0,row-3),Math.Max(0,count-Visible));}
    string AchievementProgress(){
        var available=Enum.GetValues(typeof(EAchievement)).Cast<EAchievement>().Where(Trophies.Included).ToArray();
        return available.Count(Trophies.Earned)+" / "+available.Length;
    }
    bool retained;
    void DrawCustom(){
        Platform.Menu((int)page,row);
        if(Picker && page!=Page.Speed)Platform.Preview(Model(row),page==Page.Cure?1:0);
        else if(SetupView)Platform.Preview(SetupModel(),type==D.CURE?1:0);
        if(pausedMenu && campaign!=null){
            campaign.DrawMapBackdrop();
            hud.Dim();
        }else Platform.OriginalTitle();
        bool specimenPage=!pausedMenu && (SetupView || Picker && page!=Page.Speed);
        if(specimenPage && retained && Platform.UiLayer(Platform.ReuseLayer)!=0){
            Platform.PresentNgui();return;
        }
        hud.Begin();hud.SmallText();
        if(specimenPage){
            if(!SetupView)DrawPicker();
            // The moving specimen stays outside the cache. Record only the
            // settled widgets, including the final frame of the tint tween.
            retained=(SetupView || slide==0 && !hud.ChangingTint) && Platform.UiLayer(Platform.BeginLayer)!=0;
            if(retained){
                try {if(SetupView)DrawSetup();hud.Present(false);}
                finally {Platform.UiLayer(Platform.EndLayer);}
                Platform.PresentNgui();
            }else {if(SetupView)DrawSetup();hud.Present();}
            return;
        }
        if(DrawFront()){hud.Present();return;}
        if(Narrow){DrawNarrow();hud.Present();return;}
        if(page==Page.Options||page==Page.Settings){DrawOptions();hud.Present();return;}
        if(page==Page.Trophies){
            if(originalAwards&&hud.AchievementsWindow(awards,filter,row)){hud.Present();return;}
            DrawAwards();hud.Present(false);DrawAwardIcons();Platform.PresentNgui();return;
        }
        if(page==Page.Speed){DrawSpeed();hud.Present();return;}
        if(Picker){DrawPicker();hud.Present();return;}
        if(SetupView){DrawSetup();hud.Present();return;}
        bool blue=page==Page.Cure || page==Page.Difficulty && mode==Mode.Cure;
        if(page==Page.Guide||page==Page.Info){DrawReader();hud.Present();return;}
        if(page==Page.Exit||page==Page.Replace){DrawExit();hud.Present();return;}
        hud.Window(Heading(),blue);

        string[] rows=cachedRows;int first=First(rows.Length);
        for(int i=first;i<Math.Min(rows.Length,first+Visible);i++){
            if(page==Page.Title && titleRows[i].Length==0)continue;
            int y=Top+(i-first)*Stride;
            hud.Panel(116,y,346,40,i==row,blue);
            string icon=Icon(i);if(icon.Length>0)Sprite(icon,122,y+3,34);
            hud.Text(rows[i],icon.Length>0?165:134,y+9,icon.Length>0?290:315,19);
        }
        hud.Panel(480,Top,364,328,false,blue);
        string preview=Icon(row);
        if(page==Page.Difficulty)hud.Skin(new[]{"Difficulty_Casual","Difficulty_Normal","Difficulty_Brutal","Difficulty_Mega_Brutal"}[row],new[]{633,599,570,570}[row],149,new[]{74,140,202,202}[row],55,blue);
        else if(preview.Length>0)Sprite(preview,621,143,84);
        int textY=page==Page.Difficulty?214:preview.Length>0?231:156;
        hud.Text(rows[row],500,textY,330,23,2,true);
        hud.Text(Detail(),500,textY+49,324,large?18:15,large?7:9);
        if(page==Page.Scenarios){hud.Button("More Information",117,458,253,26,false);}
        if(rows.Length>Visible){
            hud.Panel(488,453,47,27,false,blue);hud.Text("<",505,457,22,16);
            hud.Text((row+1)+" / "+rows.Length,554,457,90,15);
            hud.Panel(653,453,47,27,false,blue);hud.Text(">",670,457,22,16);
        }
        if(page==Page.Scenarios || page==Page.Speed || page==Page.Custom || page==Page.Outbreak || page==Page.Loadout || page==Page.Difficulty){hud.Button("Continue",716,453,128,27,true,blue);}
        hud.Present();
    }
    bool warmingTitle;
    public void Warmup(){
        warmingTitle=true;
        try {Present();}
        finally {warmingTitle=false;dirty=true;ngui.Invalidate();}
    }
    public void Present(){
        if(page==Page.Map)return;
        if(custom){
            if(dirty)retained=false;
            if(dirty || (SetupView || Picker && page!=Page.Speed) && Time.unscaledTime>=nextPreview){
                dirty=false;nextPreview=Time.unscaledTime+.033f;DrawCustom();
            }
            return;
        }
        if(dirty){dirty=false;Platform.Menu((int)page,row);ngui.Select((int)page,row);}
        ngui.Present(page==Page.Title?(System.Action)DrawTitleRail:page==Page.Single?(System.Action)DrawMode:null);
    }
    void DrawTitleRail(){
        if(!ngui.OriginalSidebar){DrawSocial();return;}
        if(!warmingTitle)Platform.PresentNgui();
    }
    bool TitleRailTap(TitleSideAction action){
        switch(action){
        case TitleSideAction.None:return false;
        case TitleSideAction.Changed:ngui.Invalidate();return true;
        case TitleSideAction.Soundtrack:settingsTab=0;Open(Page.Settings);return true;
        case TitleSideAction.Cure:case TitleSideAction.Xenolith:
            scenarioSpecial=false;scenarioId=null;
            bool cure=action==TitleSideAction.Cure;
            mode=cure?Mode.Cure:Mode.Classic;modeRow=cure?2:0;
            Open(cure?Page.Cure:Page.Special,cure?0:4);return true;
        case TitleSideAction.Outbreak:
            scenarioSpecial=false;scenarioId=null;
            mode=title.SelectMode(1);modeRow=1;
            OutbreakEntry();return true;
        case TitleSideAction.Feedback:case TitleSideAction.Card:case TitleSideAction.Discord:case TitleSideAction.Mobile:
            // Local-only: these original buttons can open desktop store/community links.
            Platform.Status("NGUI title action "+action+" not opened (offline)");
            return true;
        default:return false;
        }
    }
    int promo; readonly string[] cards={"after_inc_logo","rebel_inc_logo","board_game_logo"};
	private void DrawSocial()
	{
		hud.Begin();
		hud.SmallText();
		for (int i = 0; i < 3; i++)
		{
			hud.Skin("Frontend_Social_Normal", 814 + i * 50, 11f, 44f, 38f);
		}
		hud.Skin("Discord", 827f, 19f, 19f, 22f);
		hud.Skin("Mobile", 880f, 19f, 12f, 21f);
		hud.Skin("icon_soundtrack", 920f, 14f, 32f, 32f);
		hud.Text("Our Other Games", 805, 218, 153, 13);
		hud.Skin(cards[promo], 805f, 235f, 146f, 177f);
		hud.Skin("Arrow_Previous_Cure", 827f, 419f, 12f, 13f);
		hud.Skin("Arrow_Next_Side_Cure", 926f, 419f, 12f, 13f);
		for (int j = 0; j < 3; j++)
		{
			hud.Opacity = (byte)((j != promo) ? 110 : byte.MaxValue);
			hud.Skin("Dot_Cure", 851 + j * 25, 419f, 14f, 14f);
		}
		hud.Opacity = byte.MaxValue;
		hud.Skin("Frontend_Social_Banner_Normal_Xenolith", 807f, 443f, 144f, 38f);
		hud.Skin("Xenolith_Crystal", 911f, 446f, 32f, 32f);
		hud.Center("ALIENS &\nANTI-VAXXERS", 815, 450, 93, 11, 2);
		hud.Skin("Frontend_Social_Banner_Normal_Cure", 807f, 491f, 144f, 38f);
		hud.Skin("DLC_CureInc", 911f, 494f, 32f, 32f);
		hud.Center("PLAGUE INC:\nTHE CURE", 815, 498, 93, 11, 2);
		hud.Present(!warmingTitle);
	}


    void Back(){
        if(pausedMenu && (page==Page.Save||page==Page.Load||page==Page.Options||page==Page.Help)){ResumePause();return;}
        switch(page){
        case Page.Replace:Open(replaceSave?Page.Save:Page.Load,saveSlot);break;
        case Page.Map:Open(origin,originRow);break;
        case Page.Title:Open(Page.Exit);break;
        case Page.Special:if(scenarioSpecial)Open(Page.Plague,standard.Length);else Open(Page.Single,modeRow);break;
        case Page.Loadout:Open(Page.Outbreak,missionIndex);break;
        case Page.Outbreak:case Page.Custom:case Page.Speed:case Page.Scenarios:case Page.Cure:Open(Page.Single,modeRow);break;
        case Page.Plague:if(mode==Mode.Official||mode==Mode.Custom)Open(mode==Mode.Custom?Page.Custom:Page.Scenarios,scenarioRow);else Open(Page.Single,modeRow);break;
        case Page.Difficulty:if(!skipGenes)Open(Page.Genes);else Open(origin,originRow);break;
        case Page.Settings:Open(Page.Options,settingsTab);break;
        case Page.Guide:Open(guideParent,guideRow);break;
        case Page.Tutorial:Open(tutorialParent,tutorialParent==Page.Help?1:modeRow);break;
        case Page.About:Open(Page.Help,6);break;
        case Page.Credits:Open(pausedMenu?Page.About:Page.Help,pausedMenu?1:2);break;
        case Page.Privacy:Open(Page.Help,3);break;
        case Page.Report:Open(Page.Help);break;
        case Page.Licenses:Open(pausedMenu?Page.About:Page.Help,pausedMenu?2:4);break;
        case Page.Trophies:Open(pausedMenu?Page.About:Page.Stats,pausedMenu?3:2);break;
        case Page.Info:Open(infoParent,infoRow);break;
        default:Open(Page.Title);break;
        }
    }
    int scenarioRow,guideRow;
    void Choose(D selected){origin=page;originRow=row;type=selected;PrepareSetup();}
    void Start(CampaignSave save=null){
        uint level=save==null?(uint)levelIndex:save.Difficulty;
        try{
            campaign=new CampaignView(scene,controller,hud,root,content,type,level,fast?1.75f:1f,save,mode,scenarioId,clouds,save==null?chosenName:"",save==null?slots:null,save==null && origin!=Page.Tutorial && mode==Mode.Classic?strain:Disease.ECheatType.NONE);
            ApplyVolume();
            campaign.Configure(fast,clouds,autoPause,origin==Page.Tutorial);Open(Page.Map);
        }catch(Exception e){
            Platform.Status("Campaign setup failed: "+e);
            notice="Could not start this campaign. "+e.Message;dirty=true;
        }
    }
    void ChangeSetting(int dir,int level=-1,bool focusChanged=false){
        bool visualChanged=true;
        if(settingsTab==0){
            int previous=VolumeLevel(row);
            int next=level<0?Math.Max(0,Math.Min(100,previous+10*dir)):level;
            visualChanged=previous!=next;
            if(row==0)master=next;else if(row==1)music=next;else effects=next;
            ApplyVolume();File.WriteAllText(Path.Combine(root,row==0?"master.cfg":row==1?"music.cfg":"effects.cfg"),VolumeLevel(row).ToString());
        }else if(settingsTab==1){clouds=!clouds;Flag("clouds-off",!clouds);}else if(settingsTab==2){fast=!fast;Flag("fast-cursor",fast);}else if(settingsTab==3){autoPause=hud.MoveAutoPause(BlueOptions,dir,autoPause);Flag("auto-pause",autoPause);}else{large=!large;Flag("large-text",large);}
        // Preserve the existing volume/config side effects, but do not
        // rebuild a front-end window when its value and focus are identical.
        if(!DirtyOnlyOptions || visualChanged || focusChanged){cachedRows=Rows();dirty=true;}
    }
    bool Activate(){
        Platform.Status("Menu activate page="+page+" row="+row+" mode="+mode);
        switch(page){
        case Page.Title:
            if(row==0)title.Press(TitleRoutes.Route.SinglePlayer);
            else if(row==1)title.Press(TitleRoutes.Route.Load);
            else if(row==3)title.Press(TitleRoutes.Route.Leaderboards);
            else if(row==4)title.Press(TitleRoutes.Route.Options);
            else if(row==5)Open(Page.Help);else if(row==6)Open(Page.Exit);break;
        case Page.Single:
            scenarioSpecial=false;scenarioId=null;mode=title.SelectMode(row);
            if(mode==Mode.SpeedRun || mode==Mode.Official || mode==Mode.Custom)title.Forward(mode);
            else if(mode==Mode.Tutorial){tutorialParent=page;Open(Page.Tutorial);}
            else if(mode==Mode.Cure)Open(Page.Cure);
            else if(mode==Mode.Outbreak)OutbreakEntry();
            else Open(Page.Plague);
            break;
        case Page.Outbreak:MissionSelect();break;
        case Page.Loadout:LoadoutSelect();break;
        case Page.Plague:if(MainPicker){
                D accepted;
                if(hud.AcceptDisease(Model(row),CGameManager.ActiveDiseases[row],locked[row],out accepted))Choose(accepted);
                else Platform.Status("Locked "+cachedRows[row]);
            }else if(row==standard.Length)Open(Page.Special);else Choose((D)row);break;
        case Page.Speed:Choose(row<7?(D)row:specialTypes[row-7]);break;

        case Page.Tutorial:if(row==1){mode=Mode.Classic;scenarioId=null;type=D.BACTERIA;origin=Page.Tutorial;originRow=1;levelIndex=0;slots=null;chosenName=Local("FE_Plagues_Default_Name");Start();}else Guide(row==0);break;
        case Page.About:if(row==3)Open(Page.Trophies);else if(row==1 || row==2)title.Press(row==1?TitleRoutes.Route.Credits:TitleRoutes.Route.Licenses);else Info(cachedRows[row],Detail());break;
        case Page.Credits:Info("Credits",string.Join("\n",credits.Skip(row).Take(9).ToArray()));break;
        case Page.Info:Back();break;
        case Page.Special:Choose(specialTypes[row]);break;
        case Page.Cure:scenarioId=cures[row][0];Choose(D.CURE);break;
        case Page.Custom:case Page.Scenarios:
            if(page==Page.Custom && DownloadSelected())break;
            var def=page==Page.Custom?localRows[row]:scenarios[row];
            scenarioRow=row;scenarioId=def[0];string key=def[2];scenarioSpecial=key==""||key=="0";
            D forced;if(key=="zombie")forced=D.NECROA;
            else if(!Enum.TryParse<D>(key,true,out forced) || key=="0"){Open(Page.Plague);break;}
            Choose(forced);break;
        case Page.Difficulty:levelIndex=row;Open(Page.Name);break;
        case Page.Settings:ChangeSetting(settingsTab==0 && VolumeLevel(row)==100?-1:1);break;
        case Page.Options:settingsTab=row;Open(Page.Settings);break;
        case Page.Stats:
            if(row==2)Open(Page.Trophies);
            else if(row==1)Info(cachedRows[row],AchievementProgress()+"\n\n"+string.Join("\n",standard.Select((s,i)=>s+"   "+Record(i).Split('\n').Last()).ToArray()));
            else Info(cachedRows[row],StatsDescription());
            break;
        case Page.Report:Back();break;
        case Page.Licenses:case Page.Privacy:
            if(row+1<cachedRows.Length){row++;dirty=true;}else Back();break;
        case Page.Help:
            if(!pausedMenu){
                if(row==0)Open(Page.Report);
                else if(row==1)title.Press(TitleRoutes.Route.Guide);
                else if(row==2)title.Press(TitleRoutes.Route.Credits);
                else if(row==3)Open(Page.Privacy);
                else if(row==4)title.Press(TitleRoutes.Route.Licenses);
                else Back();
                break;
            }
            if(row==0)title.Press(TitleRoutes.Route.Guide);else if(row==1){tutorialParent=page;Open(Page.Tutorial);}else if(row==6)Open(Page.About);else Info(cachedRows[row],Detail());break;
        case Page.Exit:if(row==1)return false;Back();break;
        case Page.Save:case Page.Load:SelectSlot();break;
        case Page.Replace:if(row==0)Back();else FinishSlot();break;
        case Page.Guide:Back();break;
        }
        return true;
    }
    bool Press(A action){return controller.GetActionDown(action);}
    public bool Update(){
        UpdateWeb();
        if(page==Page.Custom){
            if(Press(A.menu_back)){
                if(request!=0){discarded=true;Platform.WebCancel();}
                feed=0;webNotice="";Back();return true;
            }
            if(BrowseInput())return true;
        }
        if(page==Page.Map){UpdateCampaign();return true;}
        if(page==Page.Genes || page==Page.Name)return SetupInput();
        if(Press(A.menu_back)){Back();return true;}
        if(page==Page.Loadout && (Press(A.menu_left)||Press(A.menu_right))){
            row=(row+(Press(A.menu_left)?2:1))%3;dirty=true;return true;
        }
        if(page==Page.Options||page==Page.Settings)return OptionsInput();
        if(page==Page.Trophies)return AwardsInput();
        // CMainNewSubScreen.Initialise hides the seventh toggle. Its
        // PressTutorial event is attached to the preview and World action.
        if(page==Page.Single && (row==0 || row==2) && Press(A.menu_altsubmit)){
            OpenTutorial();return true;
        }
        if(page==Page.Single && Press(A.menu_continue)){
            scenarioSpecial=false;scenarioId=null;mode=Mode.Classic;Open(Page.Special);return true;
        }
        if(Picker)return PickerInput();
        if(page==Page.Difficulty)return DifficultyInput();
        if(page==Page.Guide||page==Page.Info)return ReaderInput();
        if(page==Page.Exit||page==Page.Replace)return ExitInput();
        if(page==Page.Scenarios && Press(A.menu_altsubmit)){
            if(hud.OriginalOfficialAvailable()){hud.AdvanceOfficialDescription();dirty=true;}
            else Info(scenarios[row][1],scenarios[row][4]);
            return true;
        }
        int tx,ty,count=cachedRows.Length;
        if(Platform.Touch(out tx,out ty)!=0){
            if(FrontTap(tx,ty))return true;
            if(page==Page.Title&&ngui.OriginalSidebar&&TitleRailTap(ngui.SidebarTouch(tx,ty)))return true;
            if (page == Page.Title && !ngui.OriginalSidebar && tx >= 802)
			{
				if (ty >= 441 && ty < 532)
				{
					scenarioSpecial = false;
					scenarioId = null;
					bool flag = ty >= 487;
					mode = (flag ? IGame.GameType.Cure : IGame.GameType.Classic);
					modeRow = ((!flag) ? 0 : 2);
					Open((!flag) ? Page.Special : Page.Cure, (!flag) ? 4 : 0);
				}
				else if (ty >= 230 && ty <= 440)
				{
					promo = ((ty < 413 || tx >= 922) ? ((promo + 1) % 3) : ((tx >= 845) ? Math.Min(2, (tx - 845) / 25) : ((promo + 2) % 3)));
					dirty = true;
				}
				else if (ty <= 56)
				{
					if (tx >= 910)
					{
						settingsTab = 0;
						Open(Page.Settings);
					}
					else
					{
						Info((tx >= 860) ? "Mobile" : "Discord", (tx >= 860) ? "Plague Inc. is also available on mobile." : "The Discord community link requires an external browser.");
					}
				}
				return true;
			}
			if(Narrow){
                int y=ty-(272-(count*45+100)/2+53);
                if(tx>=319&&tx<635&&y>=0&&y<count*45){row=y/45;return Activate();}
                if(tx>=319&&tx<470&&y>=count*45&&y<count*45+35)Back();
                return true;
            }
            if(custom && ty>=63 && ty<=107 && tx>=750 && tx<864 || page==Page.Single && tx>=288 && tx<=438 && ty>=417 && ty<=451){Back();return true;}
            if(page==Page.Scenarios && tx>=117 && tx<=370 && ty>=458 && ty<=484){Info(scenarios[row][1],Detail());return true;}
            if(custom && ty>=452 && ty<=481){
                if((page==Page.Scenarios || page==Page.Speed || page==Page.Custom || page==Page.Outbreak || page==Page.Loadout || page==Page.Difficulty) && tx>=716 && tx<=844)return Activate();
                if(count>Visible && ((tx>=488 && tx<=535)||(tx>=653 && tx<=700))){
                    row=Math.Max(0,Math.Min(count-1,row+(tx<550?-Visible:Visible)));dirty=true;return true;
                }
            }
            int hit=custom?(tx>=116 && tx<=462 && ty>=Top && ty<Top+Visible*Stride && (ty-Top)%Stride<40?First(count)+(ty-Top)/Stride:-1):ngui.Hit(tx,ty);
            if(hit>=0 && hit<count && !(page==Page.Title && titleRows[hit].Length==0)){bool inspect=(page==Page.Scenarios||page==Page.Custom||page==Page.Speed) && row!=hit;row=hit;dirty=true;return inspect || Activate();}
        }
        if((page==Page.Difficulty || page==Page.Scenarios || page==Page.Speed || page==Page.Custom) && Press(A.menu_continue))return Activate();
        if(page==Page.Settings && (Press(A.menu_left)||Press(A.menu_right))){ChangeSetting(Press(A.menu_right)?1:-1);return true;}
        Vector2 stick;controller.GetAction(ESteamControllerAnalogAction.menu_scroll_joystick,out stick);
        int dir=controller.GetAction(A.menu_up)||stick.y>.55?-1:controller.GetAction(A.menu_down)||stick.y<-.55?1:0;
        if(dir!=0 && (dir!=held || Time.unscaledTime>=repeat)){
            repeat=Time.unscaledTime+(dir!=held?.36f:.13f);
            do{row=(row+dir+count)%count;}while(page==Page.Title && titleRows[row].Length==0);
            dirty=true;notice="";
        }
        held=dir;
        return !Press(A.menu_select)||Activate();
    }
    public void Dispose(){campaign?.Dispose();}
}
