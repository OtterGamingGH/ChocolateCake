using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChocolateCake;
using UnityEngine;
using Action=ESteamControllerDigitalAction;

sealed partial class CampaignView : IDisposable {
    enum Screen { Map, Evolution, World, Pause, Confirm, Result, Actions, Manifest, News }

    const int Width=920,Height=365,VisibleTech=8;
    static readonly Technology.ETechType[] categories={
        Technology.ETechType.transmission,Technology.ETechType.symptom,Technology.ETechType.ability
    };
    static readonly string[] categoryNames={"Transmission","Symptoms","Abilities"};

    readonly CSteamControllerManager controls;
    readonly GameHud hud;
    readonly SeaFlow flow;
    readonly ClassicSession session;
    readonly string saveRoot;
    readonly Disease.EDiseaseType diseaseType;
    readonly uint difficulty;
    readonly byte[] ids;
    readonly Country[] countries;
    readonly Dictionary<Country,int> indices=new Dictionary<Country,int>();
    readonly string[] names; readonly int worldPortrait;
    readonly short[] markers;
    readonly MapSpreadDots spreadDots;
    readonly uint[] colors=new uint[256];
    readonly Vector2[] centers;
    float multiplier;

    readonly IGame.GameType mode;
    readonly string scenarioId;
    bool clouds;
    const float MinZoom=1.26f;
    float zoom=MinZoom,cameraX=480,cameraY=308;
    bool Alert {get{return screen==Screen.Map && session.Alerts.Count>0;}}
    readonly Dictionary<BonusIcon,float> born=new Dictionary<BonusIcon,float>();
    readonly List<BonusIcon> stale=new List<BonusIcon>();
    Country fromCountry; EAbilityType pendingAction; bool trojan;
    readonly List<Burst> bursts=new List<Burst>();
    readonly List<NecroaCount> necroaCounts=new List<NecroaCount>();
    struct NecroaCount { internal int Country; internal long Amount; internal float Started; }
    struct Burst{internal Vector2 point;internal int type;internal float time;internal bool expired;}
    bool IsCure {get{return mode==IGame.GameType.Cure;}}
    Screen screen;
    float x=Width/2,y=Height/2,nextDraw;
    int hover,selected,previousDay=-1,resumeSpeed=1,rememberedSpeed=1;
    int tab=-1,choice;
    Technology[] tech=new Technology[0];
    bool dirty=true;
    string notice="";

    public CampaignView(Scene scene,CSteamControllerManager controls,GameHud hud,string savePath,string content,Disease.EDiseaseType type,uint difficulty,float multiplier,CampaignSave save=null,IGame.GameType mode=IGame.GameType.Classic,string scenarioId=null,bool clouds=true,string chosenName="",string[] geneIds=null,Disease.ECheatType strain=Disease.ECheatType.NONE) {
        this.mode=mode;this.scenarioId=scenarioId;this.clouds=clouds;
        saveRoot=savePath;
        diseaseType=type;
        this.difficulty=difficulty;
        this.controls=controls;
        this.hud=hud;
        this.multiplier=multiplier;
        ids=File.ReadAllBytes(Path.Combine(content,"countries.id"));
        if(ids.Length!=Width*Height)throw new InvalidDataException("Map surface");
        var keys=File.ReadAllLines(Path.Combine(content,"countries.txt"));
        if(keys.Length>=255)throw new InvalidDataException("Map country count");
        worldPortrait=Array.IndexOf(keys,"united_kingdom")+1;centers=FindCenters(keys.Length+1);
        spreadDots=MapSpreadDots.Load(content,ids,keys.Length+1);
        markers=new short[(256+(spreadDots==null?0:MapSpreadDots.Limit))*3];
        session=new ClassicSession(scene,keys,type,difficulty,chosenName,mode,scenarioId,geneIds,strain,save!=null);
        try {
            LoadBubbles(content);
            flow=new SeaFlow(scene,content);flow.Update(session.Speed);
            session.SetRoutes(hud.LoadRoutes(keys));
            if(save!=null){
                session.Restore(save.State);
                session.SetSpeed(save.Speed);
                Platform.Status("Restored Classic campaign on day "+session.World.DiseaseTurn);
                selected=Math.Max(0,Math.Min(keys.Length,save.Selected));
                if(selected>0){x=centers[selected].x;y=centers[selected].y;}
            }
            countries=new Country[keys.Length+1];
            names=new string[keys.Length+1];
            names[0]="Ocean";
            for(int i=0;i<keys.Length;i++) {
                int id=i+1;
                var country=session.World.GetCountry(keys[i]);
                if(country==null)throw new InvalidDataException("Unknown map country: "+keys[i]);
                countries[id]=country;
                names[id]=Local(country.name);
                indices.Add(country,id);
            }
            if(spreadDots!=null){
                int starting;
                if(session.Started && indices.TryGetValue(session.Disease.nexus,out starting))spreadDots.Seed(starting);
                session.SpreadArrival+=(country,vehicleType,infected,position)=>{
                    int id;
                    if(!indices.TryGetValue(country,out id))return;
                    Vector2? anchor=null;
                    if(infected && (vehicleType==Vehicle.EVehicleType.Airplane || vehicleType==Vehicle.EVehicleType.Boat))
                        anchor=session.Routes?.Hub(id,vehicleType==Vehicle.EVehicleType.Boat);
                    else if(!infected && position.HasValue)
                        anchor=session.Routes?.ProjectPoint(position.Value,spreadDots.Projection);
                    spreadDots.Seed(id,anchor);
                };
            }
            session.NecroaDisplay+=(amount,key)=>{
                int id=Array.IndexOf(keys,key)+1;
                if(id<=0)return;
                if(necroaCounts.Count==16)necroaCounts.RemoveAt(0);
                necroaCounts.Add(new NecroaCount{Country=id,Amount=amount,Started=Time.time});
            };
        } catch {
            if(flow!=null)flow.Close();
            session.Dispose();
            throw;
        }
        int track=1;
        switch(type){
        case Disease.EDiseaseType.NEURAX:track=2;break;
        case Disease.EDiseaseType.NECROA:track=3;break;
        case Disease.EDiseaseType.SIMIAN_FLU:track=4;break;
        case Disease.EDiseaseType.VAMPIRE:track=5;break;
        case Disease.EDiseaseType.XENOLITH_TYPE:track=6;break;
        case Disease.EDiseaseType.CURE:track=7;break;
        }
        if(scenarioId=="hell_on_earth")track=5;
        Platform.Score(track);
        Platform.Status("Score "+track+" "+type);
        Controls.Select(controls,ESteamControllerActionSet.MainGame);
    }

    Vector2[] FindCenters(int count) {
        var averages=new Vector2[count];
        var centers=new Vector2[count];
        var pixels=new int[count];
        var nearest=new float[count];
        for(int i=0;i<ids.Length;i++) {
            int id=ids[i];
            if(id>=count)throw new InvalidDataException("Invalid map country ID");
            if(id==0)continue;
            averages[id]+=new Vector2(i%Width,i/Width);
            pixels[id]++;
        }
        for(int i=1;i<count;i++) {
            if(pixels[i]==0)throw new InvalidDataException("Country has no map pixels");
            averages[i]/=pixels[i];
            nearest[i]=float.MaxValue;
        }
        for(int i=0;i<ids.Length;i++) {
            int id=ids[i];
            if(id==0)continue;
            var sample=new Vector2(i%Width,i/Width);
            float distance=(sample-averages[id]).sqrMagnitude;
            if(distance>=nearest[id])continue;
            nearest[id]=distance;
            centers[id]=sample;
        }
        return centers;
    }

    static string Local(string key) {
        if(string.IsNullOrEmpty(key))return "";
        string value=CLocalisationManager.GetTextFromLanguage("English",key);
        return value==null || value.StartsWith("Cannot find ",StringComparison.Ordinal)?key:value;
    }
    static string Num(long value){return Math.Max(0,value).ToString("N0");}
    bool Press(Action action){return controls.GetActionDown(action);}

    public bool Update() {
        flow.Update(session.Speed);
        int tx=0,ty=0;
        if(Alert){
            if(Press(Action.main_select)||Press(Action.main_back_deselect)||Press(Action.main_chat)||
                (Platform.Touch(out tx,out ty)!=0 && hud.AcceptPopup(tx,ty))){
                session.Alerts.Dequeue();dirty=true;lastNews=session.LatestNews;Platform.Status("Popup dismissed");
            }
            Present();return true;
        }
        bool tap=screen!=Screen.Map && Platform.Touch(out tx,out ty)!=0;
        bool back=tap && tx>=862 && ty<53;
        switch(screen) {
        case Screen.Map: UpdateMap();break;
        case Screen.Manifest:UpdateManifest(tap,tx,ty,back);break;
        case Screen.Evolution: if(back)ReturnToMap();else UpdateEvolution(tap,tx,ty);break;
        case Screen.News:
            if(back||Press(Action.menu_back)||Press(Action.main_toggle_news_feed)){ReturnToMap();break;}
            int pageEnd=hud.NewsLimit(session);
            if(tap){
                float value;
                switch(hud.MapTouch(tx,ty,out value)){
                case GameHud.MapAction.NewsUp:choice--;break;
                case GameHud.MapAction.NewsDown:choice++;break;
                case GameHud.MapAction.NewsScroll:choice=Mathf.RoundToInt((1-value)*pageEnd);break;
                case GameHud.MapAction.NewsPanel:break;
                default:ReturnToMap();break;
                }
                dirty=true;
            }
            if(Press(Action.menu_up)){choice--;dirty=true;}
            if(Press(Action.menu_down)){choice++;dirty=true;}
            choice=Math.Max(0,Math.Min(pageEnd,choice));break;
        case Screen.Actions:
            if(back || Press(Action.menu_back)){ReturnToMap();break;}
            if(actions.Length==0)break;
            MoveChoice(actions.Length);
            bool pickedAction=tap && tx>=28 && tx<=520 && ty>=134 && ty<134+actions.Length*42;
            if(pickedAction)choice=(ty-134)/42;
            if(pickedAction || Press(Action.menu_select)){
                if(selected>0 && session.NeedsDestination(actions[choice])){
                    fromCountry=countries[selected];pendingAction=actions[choice];ReturnToMap();notice="Choose a destination";
                }else notice=selected==0?"Select a country on the map first":session.UseAction(actions[choice],countries[selected]);
                dirty=true;
            }
            break;
        case Screen.World:
            ReportInput(back,tap,tx,ty);
            break;
        case Screen.Pause:case Screen.Confirm:
            if(!PauseInput(back,tap,tx,ty))return false;
            break;
        case Screen.Result:
            if(back || tap&&tx>=743&&ty>=474 || Press(Action.menu_select) || Press(Action.menu_back))return false;
            break;
        }
        if(screen==Screen.Map && !Alert && session.Started && !session.Finished){Platform.Profile(1);session.Update();Platform.Profile(-1);}
        if(autoPause && !Alert && screen==Screen.Map && session.LatestNews!=null && lastNews!=session.LatestNews && !session.Finished){
            lastNews=session.LatestNews;OpenOverlay(Screen.News,ESteamControllerActionSet.Menu);
            choice=0;
        }
        if(session.Finished && screen!=Screen.Result) {
            screen=Screen.Result;
            if(session.Disease.numCheats==0 && session.World.gameWon)Menu.Won(saveRoot,mode,diseaseType,scenarioId,difficulty);
            if(session.Disease.numCheats==0 && mode==IGame.GameType.Classic && session.World.gameWon)Menu.UnlockGene(saveRoot,diseaseType);
            if(mode==IGame.GameType.SpeedRun && session.World.gameWon)RecordTime();
            dirty=true;
            Controls.Select(controls,ESteamControllerActionSet.Menu);
            Platform.Status("Campaign ended. Day "+session.World.DiseaseTurn+", victory "+session.World.gameWon+".");
        }
        // Original NewsItemObject integrates only this poll's game delta.
        // Advance it even when the map is not due to render or its layer
        // can be reused. History/other overlays keep their pause behavior.
        if(screen==Screen.Map && !Alert)hud.AdvanceTicker(session);
        Present();
        return true;
    }

    void UpdateMap() {
        Vector2 stick;
        controls.GetAction(ESteamControllerAnalogAction.main_cursor_joystick,out stick);
        float before=zoom;
        zoom=Mathf.Clamp(zoom*Platform.Pinch()*(float)Math.Exp(1.25f*Platform.Stick(3)*Math.Min(Time.unscaledDeltaTime,.1f)),MinZoom,3.5f);
        if(before!=zoom)dirty=true;
        float movement=285*multiplier/zoom*Math.Min(Time.unscaledDeltaTime,0.1f);
        x=Mathf.Clamp(x+movement*stick.x,0,Width-1);
        y=Mathf.Clamp(y-movement*stick.y,0,Height-1);
        float pan=1-MinZoom/zoom;
        cameraX=480+pan*(x+20-480);
        cameraY=308+pan*(y+114-308);
        int tx,ty;
        bool tap=Platform.Touch(out tx,out ty)!=0;
        if(tap){
            float fraction;
            var action=hud.MapTouch(tx,ty,out fraction);
            switch(action){
            case GameHud.MapAction.News:if(session.Started)OpenOverlay(Screen.News,ESteamControllerActionSet.Menu);return;
            case GameHud.MapAction.Disease:if(session.Started)OpenEvolution();return;
            case GameHud.MapAction.Context:OpenReport(selected>0?1:0);return;
            case GameHud.MapAction.World:OpenReport(0);return;
            case GameHud.MapAction.Options:OpenOverlay(Screen.Pause,ESteamControllerActionSet.Menu);return;
            case GameHud.MapAction.Pause:case GameHud.MapAction.Play:
            case GameHud.MapAction.Fast:case GameHud.MapAction.Faster:
                if(session.Started)SetSpeed((int)action-(int)GameHud.MapAction.Pause);
                return;
            case GameHud.MapAction.Zoom:
                zoom=Mathf.Lerp(MinZoom,3.5f,fraction);dirty=true;return;
            }
            if(ty>=90 && ty<130 && tx>=771 && session.Started && HasActions()){OpenActions();return;}
            if(tap){
                float screenY=ty-272,tilt=.10f+(zoom-1)*.16f,slope=.000055f+(zoom-1)*.00020f;
                float dy=screenY/(zoom*(float)Math.Cos(tilt)+slope*screenY);
                float px=(tx-480)*(1-slope*dy)/zoom+cameraX-20,py=dy+cameraY-114;
                if(px>=0 && py>=0 && px<Width && py<Height){x=px;y=py;}else tap=false;
            }
        }
        hover=ids[(int)y*Width+(int)x];
        if(tap || Press(Action.main_select) || Press(Action.main_chat)) {
            if(fromCountry!=null && hover>0 && countries[hover]!=fromCountry){
                if(trojan){session.Trojan(fromCountry,countries[hover]);notice="Trojan plane dispatched";}
                else notice=session.UseAction(pendingAction,countries[hover],fromCountry);
                fromCountry=null;trojan=false;dirty=true;return;
            }
            var icon=NearestBonus();
            if(session.Started && icon!=null && session.Click(icon)) {
                Platform.PlaySound(icon.type==BonusIcon.EBonusIconType.CURE?GameSound.Cure:
                    icon.type==BonusIcon.EBonusIconType.INFECT?GameSound.Infect:GameSound.Dna);
                int id;if(indices.TryGetValue(icon.country,out id))bursts.Add(new Burst{point=centers[id],type=BubbleType(icon),time=Time.unscaledTime});
                born.Remove(icon);kinds.Remove(icon);
                notice="Bonus collected";
                if(icon.type==BonusIcon.EBonusIconType.NEURAX){fromCountry=icon.country;trojan=true;notice="Choose a destination for the Trojan plane";}
                Platform.Status("Original bonus clicked: "+icon.type);
            } else if(hover!=0) {
                selected=hover;
                if(!session.Started && session.ChooseCountry(countries[hover].id)) {
                    spreadDots?.Seed(hover);
                    if(!HasActions() && !IsCure)selected=0;
                    Platform.PlaySound(GameSound.Start);
                    notice="Campaign began in "+names[hover];
                    Platform.Status(notice);
                    if(session.Disease.isFakeNews && !session.Disease.fakeNewsStarted){OpenManifest();return;}
                }
            }
            dirty=true;
        }
        if(Press(Action.main_scroll_aa_down) && HasActions()){OpenActions();return;}
        if(Press(Action.main_back_deselect)) {selected=0;fromCountry=null;trojan=false;dirty=true;}
        if(Press(Action.main_open_pause_menu)) {OpenOverlay(Screen.Pause,ESteamControllerActionSet.Menu);return;}
        if(Press(Action.main_toggle_news_feed) && session.Started){OpenOverlay(Screen.News,ESteamControllerActionSet.Menu);return;}
        if(Press(Action.main_open_world)) {OpenReport(selected>0?1:0);return;}
        if(!session.Started)return;
        if(Press(Action.main_open_disease)) {OpenEvolution();return;}
        if(Press(Action.main_toggle_pause)) SetSpeed(session.Speed==0?rememberedSpeed:0);
        if(Press(Action.main_decrease_speed))SetSpeed(Math.Max(1,session.Speed-1));
        if(Press(Action.main_increase_speed))SetSpeed(Math.Min(3,session.Speed+1));
        if(Press(Action.main_scroll_events_down) && session.Bonuses.Count!=0) {
            int id;
            var icon=session.Bonuses.FirstOrDefault(b=>b.country!=null && b.delay<=0);
            if(icon!=null && indices.TryGetValue(icon.country,out id)) {
                var p=centers[id];x=p.x;y=Math.Max(0,p.y-height[BubbleFrame(icon)]*22f/zoom);
                dirty=true;
            }
        }
    }

    int manifestStep;
    readonly Technology[] choices=new Technology[4];
    static readonly string[] manifestTitles={"Subject","Delivery","Source","Motive"};
    Technology[] options;
    void ManifestStep(int step){manifestStep=step;options=session.ManifestOptions(step);choice=Math.Max(0,Array.IndexOf(options,choices[step]));dirty=true;}
    void OpenManifest(){
        OpenOverlay(Screen.Manifest,ESteamControllerActionSet.Menu);ManifestStep(0);
    }
    void UpdateManifest(bool tap,int tx,int ty,bool back){
        if(back || Press(Action.menu_back)){if(manifestStep>0)ManifestStep(manifestStep-1);else ReturnToMap();return;}
        MoveChoice(options.Length);
        int first=Math.Max(0,Math.Min(choice-3,options.Length-7));
        if(tap && tx>=32 && tx<503 && ty>=132 && ty<426){
            int hit=first+(ty-132)/42;if(hit<options.Length){choice=hit;dirty=true;}
        }
        if(options.Length>0 && (Press(Action.menu_select) || tap && tx>=673 && ty>=463)){
            choices[manifestStep]=options[choice];
            if(manifestStep==3){if(session.PublishManifest(choices)){ReturnToMap();notice="Manifesto published";}}
            else ManifestStep(manifestStep+1);
        }
    }
    void DrawManifest(){
        Header("Create a manifesto");
        hud.SmallText();hud.Text(manifestTitles[manifestStep]+"   "+(manifestStep+1)+" / 4",34,98,680,20,1,true);
        int first=Math.Max(0,Math.Min(choice-3,options.Length-7));
        for(int i=first;i<Math.Min(first+7,options.Length);i++){
            int y=132+42*(i-first);hud.Panel(32,y,471,39,i==choice);hud.Text(Local(options[i].name),44,y+8,446,18);
        }
        if(options.Length>0)hud.Text(Local(options[choice].description),533,146,388,18,9);
        hud.Panel(673,464,249,46,true);hud.Text(manifestStep==3?"Publish manifesto":"Continue",694,474,215,20);
    }
    EAbilityType[] actions=new EAbilityType[0];
    bool HasActions(){return session.Started && (IsCure || (int)diseaseType>=7);}
    void OpenActions(){
        actions=session.Actions();
        if(actions.Length==0){OpenOverlay(Screen.Actions,ESteamControllerActionSet.Menu);notice=IsCure?"Fund Deploy Field Operatives in Operations to send a team.":"Evolve an active ability first.";return;}
        OpenOverlay(Screen.Actions,ESteamControllerActionSet.Menu);notice="";
    }
    void SetSpeed(int speed) {
        if(session.Speed>0)rememberedSpeed=session.Speed;
        session.SetSpeed(speed);
        if(speed>0)rememberedSpeed=speed;
        dirty=true;
    }

    void OpenOverlay(Screen next,ESteamControllerActionSet actions) {
        if(screen==Screen.Map) {
            resumeSpeed=session.Speed;
            session.SetSpeed(0);
        }
        screen=next;choice=0;dirty=true;Platform.Status("Overlay "+next);
        Controls.Select(controls,actions);
    }

    void ReturnToMap() {
        session.SetSpeed(resumeSpeed);
        screen=Screen.Map;dirty=true;Platform.Status("Overlay Map");
        Controls.Select(controls,ESteamControllerActionSet.MainGame);
    }

    void OpenEvolution() {
        if(session.Disease.isFakeNews && !session.Disease.fakeNewsStarted){OpenManifest();return;}
        OpenOverlay(Screen.Evolution,ESteamControllerActionSet.DiseaseScreen);
        historyOffset=0;
        SelectTechTab(0);
    }

    void SelectTechTab(int step) {
        tab=(tab+step+5)%4-1;
        Platform.Status("Disease tab "+(tab==-1?"Overview":TabName(tab)));
        if(tab<0){symptomIndex=-1;RefreshChanges(session.Disease);choice=0;notice="";dirty=true;return;}
        tech=session.Disease.technologies.Where(t=>t.gridType==categories[tab])
            .OrderBy(t=>t.gridPosition).ToArray();
        var disease=session.Disease;
        int affordable=Array.FindIndex(tech,t=>!disease.IsTechEvolved(t) && disease.CanEvolve(t) &&
            disease.GetEvolveCost(t)<=disease.evoPoints);
        choice=Math.Max(0,affordable);
        notice="";dirty=true;
    }

    Vector2 HexPoint(Technology t){
        // CTechTreeSubScreen lays out alternating six- and five-cell columns.
        int n=Math.Max(0,t.gridPosition-1);n+=n/11;
        int column=n/6;
        return new Vector2(52+column*55.42f,152+(n%6+(column%2)*.5f)*63.92f);
    }
    string TabName(int index){
        if(IsCure)return new[]{"Quarantine","Response","Operations"}[index];
        if(index==2 && diseaseType==Disease.EDiseaseType.VAMPIRE)return Local("Vampires");
        return categoryNames[index];
    }
    void UpdateEvolution(bool tap,int tx,int ty) {
        if(Press(Action.disease_close)){ReturnToMap();return;}
        if(Press(Action.disease_tab_left) || Press(Action.disease_left))SelectTechTab(-1);
        if(Press(Action.disease_tab_right) || Press(Action.disease_right))SelectTechTab(1);
        if(tap && ty>=64 && ty<109 && tx>=18 && tx<634){
            SelectTechTab((tx-18)/154-1-tab);return;
        }
        if(tab<0){
            if(tap && IsCure && tx<625 && ty>=108 && ty<394)InspectSymptom(tx,ty);
            if(Press(Action.disease_down)||tap&&tx>=635&&ty>388){historyOffset++;dirty=true;}
            if(Press(Action.disease_up)||tap&&tx>=635&&ty>262&&ty<=388){historyOffset=Math.Max(0,historyOffset-1);dirty=true;}
            if(Press(Action.disease_select))SelectTechTab(1);
            return;
        }
        if(tech.Length==0)return;
        if(tap && tx<633 && ty>=114){
            var point=new Vector2(tx,ty);
            for(int i=0;i<tech.Length;i++)if((HexPoint(tech[i])-point).sqrMagnitude<=29*29){choice=i;dirty=true;notice="";return;}
        }
        int step=Press(Action.disease_up)?-1:Press(Action.disease_down)?1:0;
        if(step!=0){choice=(choice+step+tech.Length)%tech.Length;dirty=true;notice="";}
        var item=tech[choice];
        bool evolved=session.Disease.IsTechEvolved(item);
        if((tap && tx>=649 && tx<792 && ty>=476 && ty<528) || Press(Action.disease_select) || Press(Action.disease_evolve)) {
            if(evolved)notice="Already evolved";
            else if(session.Evolve(item)) {
                Platform.PlaySound(GameSound.Evolve);
                notice="Evolved "+Local(item.name);
                Platform.Status(notice);
            } else notice=session.Disease.CanEvolve(item)?"Not enough DNA":"Requires another evolution";
            dirty=true;
        }
        if((tap && tx>=802 && tx<946 && ty>=476 && ty<528) || Press(Action.disease_open_world)) {
            if(evolved && session.Devolve(item)){
                Platform.PlaySound(GameSound.Devolve);
                notice="Devolved "+Local(item.name);
            } else notice="This upgrade cannot be devolved now";
            dirty=true;
        }
    }

    void RecordTime(){
        string path=Path.Combine(saveRoot,"speed-"+(int)diseaseType+"-"+difficulty+".txt");
        int current=session.World.DiseaseTurn,previous;
        if(!File.Exists(path) || !int.TryParse(File.ReadAllText(path),out previous) || current<previous){
            File.WriteAllText(path,current.ToString());notice="Personal best: "+current+" days";
        }else notice="Personal best: "+previous+" days";
    }
    public bool Save(string folder){
        try{
            new CampaignSave{Type=diseaseType,Difficulty=difficulty,Selected=selected,
                Speed=resumeSpeed,State=session.SaveState(),Mode=mode,Scenario=scenarioId,
                Name=session.Disease.name,Day=session.World.DiseaseTurn,Population=session.World.totalPopulation,
                Infected=session.Disease.totalInfected,Dead=session.Disease.totalDead,Research=session.Disease.cureCompletePercent}.Write(folder);
            savedDuringPlay=true;notice="Saved on day "+session.World.DiseaseTurn;
            Platform.Status(notice);
        }catch(Exception error){notice="Save failed";Platform.Status(notice+": "+error.Message);return false;}
        dirty=true;return true;
    }
    void MoveChoice(int count) {
        if(Press(Action.menu_up) || Press(Action.menu_down)) {
            choice=(choice+(Press(Action.menu_up)?count-1:1))%count;
            dirty=true;
        }
    }

    int BuildMap() {
        var disease=session.Disease;
        bool overlay=!disease.isXenolithType && !disease.isCure;
        colors[0]=disease.isXenolithType?0xfe000000u|(uint)(255*Mathf.Clamp01(session.SeaTint)):
            overlay?MapInfectionOverlay.Mode:0xff34271c;
        var palette=MapInfectionOverlay.Palette.Standard;
        if(overlay)switch(disease.diseaseType){
        case Disease.EDiseaseType.NEURAX:
            palette=disease.scenario=="cuddlebug"?MapInfectionOverlay.Palette.Cuddlebug:MapInfectionOverlay.Palette.Neurax;break;
        case Disease.EDiseaseType.NECROA:palette=MapInfectionOverlay.Palette.Necroa;break;
        case Disease.EDiseaseType.SIMIAN_FLU:palette=MapInfectionOverlay.Palette.Simian;break;
        case Disease.EDiseaseType.VAMPIRE:palette=MapInfectionOverlay.Palette.Shadow;break;
        }
        for(int i=1;i<countries.Length;i++) {
            var local=disease.GetLocalDisease(countries[i]);
            double highlight;
            if(disease.isXenolithType){
                float terrain=Mathf.Clamp01(countries[i].crystalTerrain);
                highlight=terrain>0?.23+.77*Math.Sqrt(terrain):0;
            }else if(disease.isCure){
                // Cure uses a different original material and overlay path.
                float amount=(float)(local.infectedPopulation/(double)Math.Max(1,countries[i].originalPopulation));
                highlight=!CGameManager.game.CanSeeDots(disease,countries[i]) || amount<=0?0:Math.Min(1,0.22+0.78*Math.Pow(amount,0.22));
            }else{
                colors[i]=MapInfectionOverlay.Pack(palette,local.infectedPercent,local.zombiePercent,local.deadPercent);
                continue;
            }
            uint red=(uint)(56+135*highlight),green=(uint)(82-29*highlight),blue=(uint)(88-36*highlight);
            colors[i]=0xff000000 | red | green<<8 | blue<<16;
        }
        int count=0;
        spreadDots?.BeginRoutes();
        foreach(var vehicle in session.Vehicles) {
            if(vehicle.type==Vehicle.EVehicleType.Meteor)continue;
            int origin,dest;
            if(vehicle.delay>0 || !indices.TryGetValue(vehicle.source,out origin) ||
               !indices.TryGetValue(vehicle.destination,out dest))continue;
            Vector2 point,direction;
            float distance;
            if(session.Routes==null || !session.Routes.Sample(vehicle,out distance,out point,out direction)){
                point=Vector2.Lerp(centers[origin],centers[dest],vehicle.travelProgress);
                direction=centers[dest]-centers[origin];
            }
            if(spreadDots!=null && overlay && (vehicle.type==Vehicle.EVehicleType.Boat ||
               vehicle.type==Vehicle.EVehicleType.Airplane) && (vehicle.infectedTotal>0 || vehicle.zombieTotal>0 ||
               vehicle.actingDisease==disease) && CGameManager.game.CanSeeDots(disease,vehicle.source))
                spreadDots.Track(vehicle,point);
            int heading=(int)Math.Round(Math.Atan2(direction.x,-direction.y)*128/Math.PI)&255;
            Mark(ref count,point,4+heading+(vehicle.type==Vehicle.EVehicleType.Boat?256:0));
        }
        DrawBubbles(ref count);
        if(session.Routes!=null)for(int id=1;id<countries.Length;id++){
            var c=countries[id];
            Vector2? air=session.Routes.Hub(id,false),port=session.Routes.Hub(id,true);
            if(c.hasAirports && air.HasValue)Mark(ref count,air.Value,c.airportStatus?600:602);
            if(c.hasPorts && port.HasValue)Mark(ref count,port.Value,c.portStatus?601:603);
        }
        return spreadDots!=null?spreadDots.Append(markers,count,colors,session,countries):count;
    }
    void Mark(ref int count,Vector2 point,int type) {
        if(count>=256)return;
        markers[count*3]=(short)point.x;
        markers[count*3+1]=(short)point.y;
        markers[count*3+2]=(short)type;
        count++;
    }

    public void DrawMapBackdrop(){
        flow.Draw(zoom,cameraX,cameraY,clouds);
        int count=BuildMap();
        Platform.CampaignCanvas(ids,colors,markers,count,(int)x,(int)y,selected);
    }

    bool mapLayer;
    int recordedPoints,recordedSpeed;
    string recordedNews;
    void Present() {
        int day=session.World.DiseaseTurn;
        if(screen==Screen.Map && !dirty && day==previousDay) {
            if(Time.unscaledTime<nextDraw)return;

        } else if(!dirty && screen!=Screen.Map)return;
        // Reuse only the UI surface. Vehicles, cloud flow and bubbles are
        // rendered into the main framebuffer on each scheduled draw.
        // Do not bake a moving/fading feedback label into the retained HUD.
        bool stable=screen==Screen.Map && necroaCounts.Count==0 && !session.Disease.isXenolithType &&
            !Alert && mode!=IGame.GameType.Tutorial;
        bool reuse=stable && mapLayer && !dirty && previousDay==day &&
            recordedPoints==session.Disease.evoPoints && recordedSpeed==session.Speed && recordedNews==session.LatestNews;
        mapLayer=false;
        dirty=false;
        nextDraw=Time.unscaledTime+0.05f;
        previousDay=day;

        if(screen==Screen.Map || screen==Screen.News || screen==Screen.Pause || screen==Screen.Confirm) {
            DrawMapBackdrop();
        } else Platform.CampaignCanvas(null,null,null,0,0,0,0);

        if(reuse && Platform.UiLayer(Platform.ReuseLayer)!=0){
            mapLayer=true;hud.PresentTicker();Platform.PresentNgui();return;
        }
        if(stable && Platform.UiLayer(Platform.BeginLayer)!=0){
            try {hud.Begin();DrawMapHud(day);hud.Present(false);}
            finally {Platform.UiLayer(Platform.EndLayer);}
            recordedPoints=session.Disease.evoPoints;recordedSpeed=session.Speed;recordedNews=session.LatestNews;
            mapLayer=true;hud.PresentTicker();Platform.PresentNgui();return;
        }
        hud.Begin();
        switch(screen) {
        case Screen.Map: DrawMapHud(day);break;
        case Screen.Manifest:DrawManifest();break;
        case Screen.News:DrawMapHud(day);break;
        case Screen.Evolution: DrawEvolution();break;
        case Screen.World: DrawWorld();break;
        case Screen.Actions:
            Header("Country actions");
            for(int i=0;i<actions.Length;i++){
                var a=actions[i];hud.Panel(28,134+i*42,492,39,choice==i,IsCure);
                hud.Text(Local(CGameManager.game.GetActiveAbility(a).aaTitle)+"   "+CGameManager.GetActiveAbilityCost(a,session.Disease),41,141+i*42,462,18);
            }
            hud.Text(selected==0?"Select a country":names[selected],554,146,362,22,2,true);
            hud.Text(notice,554,217,362,17,6);break;
        case Screen.Pause:case Screen.Confirm:hud.Dim();DrawPause();break;
        case Screen.Result:
            Header(session.World.gameWon?"Victory":"Defeat","Day "+day+"    "+session.Disease.name+"    "+notice);
            DrawTrend();hud.Button("Continue",743,474,192,43,true,IsCure);
            break;
        }
        hud.Present();
    }

    void Header(string title,string help=null) {
        hud.SmallText();hud.Panel(8,7,944,48,false,IsCure);
        hud.Text(title,20,15,820,25);
        if(help!=null)hud.Text(help,20,64,920,17);
        hud.Button("Back",856,13,91,33,false,IsCure);
    }

    string VaccineStage(){
        string key=session.Disease.vaccineStage.ToString().Replace("VACCINE_","").Replace('_',' ').ToLowerInvariant();
        return char.ToUpperInvariant(key[0])+key.Substring(1);
    }
    string Cure() {
        if(session.Disease.isXenolithType){
            var stage=session.Disease.GetXenolithResearchBarParameters();
            return stage.isVisible?stage.valueText:"0%";
        }
        return (Mathf.Clamp01(session.Disease.cureCompletePercent)*100f).ToString("0.#")+"%";}

    void DrawMapHud(int day) {
        var disease=session.Disease;
        var country=selected>0?countries[selected]:null;
        bool xeno=disease.isXenolithType;
        string headline=fromCountry!=null?notice:session.Started?null:(IsCure?"Choose a headquarters":"Choose a starting country");
        if(string.IsNullOrEmpty(headline))headline="";
        hud.MapWidgets(session,country,selected==0?worldPortrait:selected,day,
            Alert?0:session.Speed,(zoom-MinZoom)/(3.5f-MinZoom),Alert?"":headline,screen==Screen.News?choice:-1);
        if(practice){
            string tip=!session.Started?"Select a starting country.":session.Disease.technologies.Any(t=>session.Disease.IsTechEvolved(t))?"Use World to review spread and research.":"Collect DNA bubbles, then open Disease to evolve.";
            hud.Panel(161,49,637,34,true);hud.Text(tip,182,56,600,16);
        }
        if(xeno){
            foreach(var meteor in session.Vehicles){
                int dest;
                if(meteor.type!=Vehicle.EVehicleType.Meteor || !indices.TryGetValue(meteor.destination,out dest))continue;
                var center=centers[dest];float t=Mathf.Clamp01(meteor.travelProgress);
                float dx=center.x+20-cameraX,dy=center.y+114-cameraY;
                float scale=zoom/(1-(.000055f+(zoom-1)*.00020f)*dy);
                hud.Icon("xenolith_meteorite",460+dx*scale+130*(1-t),252+dy*scale*(float)Math.Cos(.10f+(zoom-1)*.16f)-225*(1-t),40);
            }
        }
        DrawNecroaCounts();
        if(HasActions()){hud.Panel(772,92,181,32,false,IsCure);hud.Text("Country actions",780,99,165,15);}
        if(selected>0 && !IsCure && !xeno && HasActions()){
            Country c=countries[selected];var ld=disease.GetLocalDisease(c);
            string detail=c.hasAliveFort?"Templar fort":c.hasApeLab?"Ape research lab":c.hasApeColony?"Ape colony":
                diseaseType==Disease.EDiseaseType.NECROA?"Zombies   "+Num(ld.zombiePopulation):"";
            if(detail.Length>0){hud.Panel(293,429,372,25,false,IsCure);hud.Text(detail,311,434,341,15);}
        }
        if(mode==IGame.GameType.SpeedRun){
            hud.Panel(8,52,168,31,false,false);
            hud.Text("Speed Run   "+day+" days",15,59,160,15);
        }
        if(Alert){
            var a=session.Alerts.Peek();
            hud.OriginalPopup(a);
        }

    }

    void DrawNecroaCounts(){
        if(necroaCounts.Count==0)return;
        for(int i=necroaCounts.Count-1;i>=0;i--)
            if(Time.time-necroaCounts[i].Started>=1.5f)necroaCounts.RemoveAt(i);
        if(screen!=Screen.Map || Alert)return;
        byte opacity=hud.Opacity;
        foreach(var count in necroaCounts){
            var center=centers[count.Country];
            float dx=center.x+20-cameraX,dy=center.y+114-cameraY;
            float scale=zoom/(1-(.000055f+(zoom-1)*.00020f)*dy);
            float age=Time.time-count.Started;
            int x=(int)(480+dx*scale),y=(int)(272+dy*scale*(float)Math.Cos(.10f+(zoom-1)*.16f)-age*24);
            hud.Opacity=(byte)(opacity*Mathf.Clamp01((1.5f-age)*2f));
            hud.Center(count.Amount.ToString(),x-54,y,108,16,1);
        }
        hud.Opacity=opacity;
    }

    void DrawEvolution() {
        var disease=session.Disease;
        hud.SmallText();
        hud.Panel(6,7,948,47,false,IsCure);
        hud.Text(Local("IG_Overview").ToUpperInvariant().Replace("%S",disease.name),20,17,407,24);
        hud.Text((IsCure?"Resources   ":"DNA   ")+disease.evoPoints,673,20,150,19,1,true);
        hud.Text("Back",882,19,70,18);
        for(int i=-1;i<3;i++){
            int left=18+(i+1)*154;
            hud.Skin(i==tab?"Tab_Middle_Tabbed":"Tab_Middle_Normal",left,64,151,41,IsCure);
            hud.Text(i<0?(IsCure?"CONTROL":"DISEASE"):TabName(i),left+12,75,136,16);
        }
        if(tab<0){DrawDiseaseOverview();return;}
        hud.Panel(18,115,602,395,false,IsCure);
        for(int i=0;i<tech.Length;i++){
            var entry=tech[i];var pos=HexPoint(entry);
            bool evolved=disease.IsTechEvolved(entry),available=disease.CanEvolve(entry);
            string frame=evolved?"Hex_Evolved":!available?"Hex_Future":disease.GetEvolveCost(entry)>disease.evoPoints?"Hex_Expensive":"Hex_Unevolved";
            hud.Icon(frame,pos.x-31,pos.y-31,62);
            hud.Icon(entry.baseGraphic,pos.x-19,pos.y-19,38);
            if(!string.IsNullOrEmpty(entry.graphicOverlay))hud.Icon(entry.graphicOverlay,pos.x+3,pos.y+4,20);
            if(i==choice)hud.Icon("Frame_Hex",pos.x-32,pos.y-32,64);
        }
        hud.Panel(636,65,310,400,false,IsCure);
        if(tech.Length==0)return;
        var item=tech[choice];
        hud.Icon(item.baseGraphic,754,82,67);
        hud.Text(Local(item.name),652,158,276,22,2,true);
        hud.Text(Local(item.description),652,218,276,17,6);
        bool owned=disease.IsTechEvolved(item);
        hud.Text(owned?"Evolved":!disease.CanEvolve(item)?"Prerequisite required":"Cost   "+disease.GetEvolveCost(item),652,357,280,18);
        hud.Text(notice,652,393,277,16,3,true);
        hud.Panel(648,477,145,45,false,IsCure);hud.Panel(802,477,144,45,false,IsCure);
        hud.Text(IsCure?"Fund":"Evolve",662,488,122,19);hud.Text("Devolve",815,488,121,19);

    }

    void DrawWorld() {
        var disease=session.Disease;
        bool local=reportTab==1 && selected>0;
        Country country=local?countries[selected]:null;
        long pop=local?country.originalPopulation:session.World.totalPopulation;
        var infection=local?disease.GetLocalDisease(country):null;
        long sick=local?infection.infectedPopulation:disease.totalInfected;
        long dead=local?country.deadPopulation:disease.totalDead;
        hud.SmallText();
        ReportTabs();
        if(reportTab==2){DrawRankings();return;}
        if(reportTab==3){DrawTrend();return;}
        hud.Panel(20,115,447,304,false,IsCure);hud.Panel(481,115,457,304,false,IsCure);
        hud.Text("Population",35,131,399,22,1,true);
        hud.Text(Num(pop),35,172,399,29);
        hud.Text("Healthy   "+Num(pop-sick-dead),35,232,395,20);
        hud.Text("Infected   "+Num(sick),35,275,390,20);
        hud.Text("Dead   "+Num(dead),35,318,390,20);
        hud.Text(IsCure?"Outbreak response":disease.isXenolithType?"Xenolith response":"Cure research",497,131,402,22,1,true);
        hud.Text(IsCure?"Authority   "+disease.authority.ToString("P0"):"Research   "+Cure(),497,175,418,23);
        if(IsCure)hud.Text("Vaccine   "+VaccineStage(),497,215,410,20);
        if(local){
            hud.Text("Country factbook",497,238,407,18,1,true);
            hud.Text((country.wealthy?"Wealthy":country.poverty?"Poor":"Middle income")+"   /   "+(country.urban?"Urban":country.rural?"Rural":"Mixed"),497,270,411,16);
            hud.Text((country.hot?"Hot":country.cold?"Cold":"Temperate")+"   /   "+(country.humid?"Humid":country.arid?"Arid":"Moderate"),497,299,411,16);
            hud.Text("Airport   "+(!country.airport?"None":country.airportStatus?"Open":"Closed")+"      Port   "+(!country.hasPorts?"None":country.portStatus?"Open":"Closed"),497,328,410,16);
            hud.Text("Medical research   "+infection.localCureResearch.ToString("N1"),497,357,399,16);
            hud.Button("Previous",20,443,186,42,false,IsCure);hud.Button("Next country",220,443,200,42,false,IsCure);
        }else{
        hud.Text("Latest report",497,266,407,18,1,true);
        hud.Text(session.LatestNews??"No reports yet",497,299,403,17,5);
        }
        if(local && IsCure)hud.Text(infection.hasIntel?"Monitoring established":"Intelligence unavailable",33,377,399,17,1,true);

    }

    public void Dispose() {
        flow.Close();
        Platform.Score(0);
        hud.Hide();
        session.Dispose();
    }
}
