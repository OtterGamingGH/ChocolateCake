using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using static ChocolateCake.PrefabMenu;

namespace ChocolateCake {
    public sealed partial class GameHud {
        const int MapKey=1000000;
        sealed class MapRef {
            internal string Kind;
            internal int Owner;
            internal byte[] Data;
            internal int Link(int offset){return Int(Data,offset);}
        }
        readonly Dictionary<int,MapRef> mapLinks=new Dictionary<int,MapRef>();
        readonly HashSet<int> uppercaseMap=new HashSet<int>();
        readonly Dictionary<int,Instance> mapGroups=new Dictionary<int,Instance>();
        readonly Dictionary<int,CHUDContextSubScreen> contexts=new Dictionary<int,CHUDContextSubScreen>();
        UIAtlas mapSheet;
        GameObject mapRoot;
        bool showMap;
        void ReadMapLinks(BinaryReader r,Record n){
            int count=r.ReadInt32();
            for(int i=0;i<count;i++){
                string name=Encoding.UTF8.GetString(Bytes(r));
                int cid=r.ReadInt32();
                mapLinks.Add(cid,new MapRef{Kind=name,Owner=n.Id,Data=Bytes(r)});
                if(name=="UILabelAutoupper")uppercaseMap.Add(n.Widget);
            }
        }
        void ReadMap(){
            if(mapRoot!=null)return;
            OpenUi();
            using(var r=new BinaryReader(File.OpenRead(Path.Combine(assets,"hud.rgba")))){
                if(r.ReadUInt32()!=0x31474e48)throw new InvalidDataException("HUD needs HNG1 data");
                mapSheet=ReadSheet(r,true);
                int count=r.ReadInt32();
                for(int i=0;i<count;i++){
                    int key=MapKey+r.ReadInt32();
                    ReadNodes(r,templates[key]=new Tree(),true);
                }
                if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("Unexpected end of HUD");
                Platform.Status("NGUI HUD "+count+" hierarchies "+mapSheet.spriteList.Count+" atlas sprites");
            }
            mapRoot=Canvas("HUDPanel",new Vector3(480,-272,0));
        }
        Instance Group(int id,float x,float y,int depth=0){
            Instance v;
            if(!mapGroups.TryGetValue(id,out v)){
                mapGroups[id]=v=Instantiate(MapKey+id,mapRoot,new Vector3(x,y,0),depth);
                foreach(var obj in v.Objects.Values)if(obj.name=="Bar_Fill_Preview")obj.SetActive(false);
            }
            v.Root.SetActive(true);
            return v;
        }
        // CHUDContextSubScreen owns the demographic bars and their minimum visible
        // fractions. Resolve its component references by path ID, never by row order.
        HudBarObject PopulationBar(Instance v,int id){
            var info=mapLinks[id];
            var bar=AttachOnly(new HudBarObject(),v.Objects[info.Owner]);
            bar.infected=v.Objects[info.Link(36)];bar.dead=v.Objects[info.Link(48)];
            if(info.Link(60)!=0)bar.healthy=v.Objects[info.Link(60)];
            bar.tooltip=AttachOnly(Bare<TooltipPopulationBarAll>(),bar.gameObject);
            if(info.Link(84)!=0)bar.healthySprite=(UISprite)v.Widgets[info.Link(84)];
            if(info.Link(96)!=0)bar.infectedSprite=(UISprite)v.Widgets[info.Link(96)];
            if(info.Link(108)!=0)bar.deadSprite=(UISprite)v.Widgets[info.Link(108)];
            return bar;
        }
        UILabelAutotranslate AutoText(Instance v,int id){
            var o=v.Objects[mapLinks[id].Owner];
            return AttachOnly(new UILabelAutotranslate(),o);
        }
        HudTextObject PopulationText(Instance v,int id){
            var link=mapLinks[id];
            HudTextObject text=link.Kind=="HudTextObjectCure"?new HudTextObjectCure():new HudTextObject();
            AttachOnly(text,v.Objects[link.Owner]);
            text.infectedSprite=(UISprite)v.Widgets[link.Link(36)];
            text.infectedNum=(UILabel)v.Widgets[link.Link(48)];
            text.deadSprite=(UISprite)v.Widgets[link.Link(72)];
            text.deadNum=(UILabel)v.Widgets[link.Link(84)];
            if(link.Link(60)!=0)text.infectedText=AutoText(v,link.Link(60));
            if(link.Link(96)!=0)text.deadText=AutoText(v,link.Link(96));
            var cure=text as HudTextObjectCure;
            if(cure!=null){
                cure.nonComplianceSprite=(UISprite)v.Widgets[link.Link(108)];
                cure.nonComplianceNum=(UILabel)v.Widgets[link.Link(120)];
                cure.mortalityRateSprite=(UISprite)v.Widgets[link.Link(132)];
                cure.mortalityRateNum=(UILabel)v.Widgets[link.Link(144)];
                cure.infectedNumChange=(UILabel)v.Widgets[link.Link(156)];
                cure.deadNumChange=(UILabel)v.Widgets[link.Link(168)];
            }
            return text;
        }
        // The PC parent expects Steam key glyphs and the full scene camera.
        // Leave those two operations to our input and portrait layers.
        sealed class CurePanel:CHUDCureContextSubScreen {
            public override void SetContextWorld(){
                typeof(CHUDContextSubScreen).GetProperty("Country").SetValue(this,null,null);
                mpLocalDisease=null;
                contextTitleText.text=CLocalisationManager.GetText("World");
                CountryIcon.HideIcons(mpIcons);
                foreach(var border in borderIcons)border.Country=null;
                State=ContextState.World;Refresh();
            }
        }
        sealed class ApePanel:CHUDSimianContextSubScreen {
            public override void Setup(){
                currentHumanBar=humanBar;currentHumanText=humanText;
                firstParent.SetActive(true);secondParent.SetActive(false);togglesParent.SetActive(false);
            }
            public override void Refresh(){
                if(mpDisease.apeEscapeFlag>0){
                    firstParent.SetActive(false);secondParent.SetActive(true);
                    currentHumanBar=secondBar;currentHumanText=secondText;
                    if(State==ContextState.Country){
                        apeText.SetInfectedNumber(mpLocalDisease.apeInfectedPopulation.ToString());
                        apeText.SetDeadNumber(mpLocalDisease.apeDeadPopulation.ToString());
                    }else{
                        apeText.SetInfectedNumber(mpDisease.GetCurrentTotalInfectedApes().ToString());
                        apeText.SetDeadNumber(mpDisease.GetCurrentTotalDeadApes().ToString());
                    }
                    apeBar.Population=CreatePopulation(Population.Type.Simian);
                }
                if(State==ContextState.Country){
                    currentHumanText.SetInfectedNumber(mpLocalDisease.infectedPopulation.ToString());
                    currentHumanText.SetDeadNumber(mpLocalDisease.killedPopulation.ToString());
                    foreach(var border in borderIcons)border.Refresh();
                }else{
                    currentHumanText.SetInfectedNumber(mpDisease.GetCurrentTotalInfected().ToString());
                    currentHumanText.SetDeadNumber(World.instance.GetTotalDead().ToString());
                }
                currentHumanBar.Population=CreatePopulation(Population.Type.Standard);
            }
        }
        static Color ProfileColor(byte[] data,int pos){
            return new Color(Float(data,pos),Float(data,pos+4),Float(data,pos+8),Float(data,pos+12));
        }
        CHUDContextSubScreen BindContext(Instance v,int id){
            var link=mapLinks[id];CHUDContextSubScreen ctx;
            UITexture image=null;
            foreach(var info in mapLinks.Values){
                if(info.Kind!="UITexture"||!v.Objects.ContainsKey(info.Owner))continue;
                if(portraitMaterial==null)portraitMaterial=scene.UiMaterial(80,80,portrait);
                image=new UITexture();
                scene.AddBehaviour(v.Objects[info.Owner],image);
                image.material=portraitMaterial;
                Layout(image,info.Data);
                break;
            }
            switch(link.Kind){
            case "CHUDXenolithContextSubScreen":
                ctx=new CHUDXenolithContextSubScreen{inert=v.Objects[link.Link(272)],crystalBar=PopulationBar(v,link.Link(284))};break;
            case "CHUDNecroaSubScreen":
                ctx=new CHUDNecroaSubScreen{barZombie=(UISprite)v.Widgets[link.Link(284)]};break;
            case "CHUDSimianContextSubScreen":
                ctx=new ApePanel{secondBar=PopulationBar(v,link.Link(272)),apeBar=PopulationBar(v,link.Link(284)),
                    secondText=PopulationText(v,link.Link(296)),apeText=PopulationText(v,link.Link(308)),
                    firstParent=v.Objects[link.Link(320)],secondParent=v.Objects[link.Link(332)],togglesParent=v.Objects[link.Link(344)]};break;
            case "CHUDCureContextSubScreen":
                var special=new CurePanel{TransportStatus=v.Objects[link.Link(272)],barRecovered=(UISprite)v.Widgets[link.Link(356)],
                    changeRatePositiveColor=ProfileColor(link.Data,280),changeRateNegativeColor=ProfileColor(link.Data,296),
                    changeRateNeutralColor=ProfileColor(link.Data,312)};
                typeof(CHUDCureContextSubScreen).GetField("countryRenderTexture",Fields).SetValue(special,image);
                typeof(CHUDCureContextSubScreen).GetField("noIntelCountryBlocker",Fields).SetValue(special,v.Objects[link.Link(344)]);
                ctx=special;break;
            default:ctx=new CHUDContextSubScreen();break;
            }
            AttachOnly(ctx,v.Root);
            ctx.humanBar=PopulationBar(v,link.Link(60));
            ctx.humanText=PopulationText(v,link.Link(72));
            ctx.contextTitleText=(UILabel)v.Widgets[link.Link(84)];
            ctx.mpIcons=new List<CountryIcon>();ctx.borderIcons=new List<CountryBorder>();
            for(int i=0;i<4;i++){
                var a=mapLinks[link.Link(160+12*i)];
                ctx.mpIcons.Add(AttachOnly(new CountryIcon{icon=(UISprite)v.Widgets[a.Link(36)]},v.Objects[a.Owner]));
            }
            for(int i=0;i<3;i++){
                var a=mapLinks[link.Link(212+12*i)];
                ctx.borderIcons.Add(AttachOnly(new CountryBorder{type=(CountryBorder.Type)a.Link(32),
                    boarderIcon=(UISprite)v.Widgets[a.Link(40)],boarderClosed=(UISprite)v.Widgets[a.Link(52)]},v.Objects[a.Owner]));
            }
            return ctx;
        }
        sealed class HudView {
            public Instance Clock,News,Zoom,Dna,World;
            public CHUDScreen Screen;
            public readonly List<Instance> Panels=new List<Instance>();
            public bool Cure;
            public UISprite ZoomTrack,ZoomKnob;
            public UILabel Ticker;
            public NewsFeed Feed;
            public NewsItemObject NewsItem;
            public bool LiveTicker;
            public Vector3 Clip;
            public Instance Context;
            public CHUDContextSubScreen Controller;
            public readonly List<HudHit> Targets=new List<HudHit>();
            public UIScrollBar Slider;
            public bool Started;
            public int LastDay=-1,LastPoints=-1,LastSpeed=-1;
            public Country Country;
            public Disease Disease;
        }
        HudView activeHud;
        readonly HudView[] themes=new HudView[2];
        UISlider Slider(Instance v,int id){
            var fill=(UISprite)v.Widgets[id];
            var slider=AttachOnly(new UISlider(),fill.transform.parent.gameObject);
            slider.foreground=fill.transform;
            Wire(slider,"rawValue",-1f);
            return slider;
        }
        void Points(CHUDScreen screen,Instance group,string kind,int positive,int negative){
            Wire(screen,kind+"IncreaseLabel",group.Widgets[positive]);
            Wire(screen,kind+"DecreaseLabel",group.Widgets[negative]);
            Wire(screen,kind+"IncreaseTweens",new UITweener[0]);
            Wire(screen,kind+"DecreaseTweens",new UITweener[0]);
            group.Widgets[positive].gameObject.SetActive(false);
            group.Widgets[negative].gameObject.SetActive(false);
        }
        HudView CreateHud(bool cure){
            var h=new HudView{Cure=cure};
            // 1920 by 1080 reference root. Letterbox vertically on 960 by 544.
            h.Clock=Group(cure?35332:15115,960,540);
            h.News=Group(cure?35305:15135,-960,540,25);
            h.Zoom=Group(cure?35309:15118,960,0);
            h.Dna=Group(cure?19057:12755,-960,-540);
            h.World=Group(cure?19058:12756,960,-540);
            h.Panels.AddRange(new[]{h.Clock,h.News,h.Zoom,h.Dna,h.World});
            var s=h.Screen=AttachOnly(Bare<CHUDScreen>(),mapRoot);
            s.abilitySubscreen=AttachOnly(new CHUDAbilitySubScreen(),mapRoot);
            Wire(s,"isCureGameMode",cure);
            Wire(s,"mpClockText",h.Clock.Widgets[cure?127195:97502]);
            Wire(s,"worldText",h.World.Widgets[cure?127192:97504]);
            Wire(s,"diseaseText",h.Dna.Widgets[cure?105278:97505]);
            Wire(s,"dnaText",h.Dna.Widgets[cure?115529:97507]);
            Wire(s,"diseaseBar",Slider(h.Dna,cure?106353:93966));
            Points(s,h.Dna,"dna",cure?102748:97508,cure?104067:97511);
            Wire(s,"cureText",h.World.Widgets[cure?132917:97503]);
            Wire(s,"cureBar",Slider(h.World,cure?124267:93963));
            Wire(s,"cureFillBottleGraphic",h.World.Widgets[cure?110474:92549]);
            if(cure){
                Wire(s,"authorityBar",Slider(h.Dna,102380));
                Wire(s,"authorityText",h.Dna.Widgets[115271]);
                Wire(s,"authorityRateOfChangeText",h.Dna.Widgets[129568]);
                Wire(s,"cureStageText",h.World.Widgets[111372]);
                Wire(s,"cureRateText",h.World.Widgets[129565]);
                Points(s,h.Dna,"authority",107151,105508);
                Points(s,h.World,"curePerc",123215,121216);
                SetLabel(h.World,129565,"");
            }else{
                Wire(s,"xenoCureBar",Slider(h.World,106320));
                Wire(s,"xenoCureTextStage",h.World.Widgets[127489]);
                Wire(s,"xenoCureTextValue",h.World.Widgets[115689]);
                Wire(s,"xenoBottleGraphic",h.World.Widgets[123866]);
                Wire(s,"xenoBottleGraphicBG",h.World.Widgets[123865]);
                Wire(s,"regularCureBarContainer",h.World.Objects[12800]);
            }
            int[] checks=cure?new[]{127150,105365,105370,105280}:new[]{93510,93511,93512,97498};
            for(int i=0;i<checks.Length;i++){
                var icon=h.Clock.Widgets[checks[i]];
                // The prefab stores the selected graphic at zero alpha and
                // depends on a tween. Our immediate toggle switches enabled
                // state instead, so the active graphic needs visible alpha.
                icon.alpha=1f;
                var toggle=AttachOnly(new UIToggle(),icon.transform.parent.gameObject);
                toggle.activeSprite=icon;toggle.instantTween=true;
                Wire(s,"speed"+i+"Toggle",toggle);
            }
            h.ZoomTrack=(UISprite)h.Zoom.Widgets[cure?105368:93524];
            h.ZoomKnob=(UISprite)h.Zoom.Widgets[cure?105277:97516];
            foreach(var item in mapLinks.Values){
                if(item.Kind!="UIScrollBar"||item.Link(40)!=(cure?105368:93524))continue;
                h.Slider=AttachOnly(new UIScrollBar(),h.Zoom.Objects[item.Owner]);
                h.Slider.direction=(UIScrollBar.Direction)item.Link(60);
                h.Slider.background=h.ZoomTrack;
                h.Slider.foreground=h.ZoomKnob;
                h.Slider.inverted=item.Data[64]!=0;
                h.Slider.foregroundFixedSize=item.Data[76]!=0;
                h.Slider.barSize=Float(item.Data,72);
                break;
            }
            h.Ticker=(UILabel)h.News.Widgets[cure?127247:100636];
            var newsTitle=(UILabel)h.News.Widgets[cure?127252:100631];
            newsTitle.text=newsTitle.text.ToUpperInvariant();h.News.Refresh(newsTitle);
            h.News.Objects[cure?35290:12782].SetActive(true);
            h.Feed=BindFeed(h);
            h.NewsItem=new NewsItemObject();
            scene.AddBehaviour(h.Ticker.gameObject,h.NewsItem);
            Wire(s,"newsObject",h.NewsItem);
            h.NewsItem.offset=h.News.Objects[cure?35281:12780].transform.localPosition.x-200f;
            h.NewsItem.onFinishMovement=s.BufferNews;
            foreach(var info in mapLinks.Values){
                if(info.Kind=="NewsItemObject" && info.Owner==(cure?35282:12779))
                    h.NewsItem.speed=Float(info.Data,36);
                if(info.Kind=="UIPanel" && info.Owner==(cure?35306:15134)){
                    var anchor=h.News.Objects[info.Owner].transform;
                    var center=anchor.TransformPoint(new Vector3(Float(info.Data,120),0,0));
                    h.Clip=new Vector3(root.transform.InverseTransformPoint(center).x,Float(info.Data,128)*.25f,Float(info.Data,136)*.5f);
                }
            }
            return h;
        }
        static int ContextId(Disease d){
            switch(d.diseaseType){
            case Disease.EDiseaseType.XENOLITH_TYPE:return 18627;
            case Disease.EDiseaseType.NECROA:return 12718;
            case Disease.EDiseaseType.SIMIAN_FLU:return 12738;
            case Disease.EDiseaseType.VAMPIRE:return 12730;
            case Disease.EDiseaseType.CURE:return 35359;
            default:return d.HasScenExtraPop()?12718:15912;
            }
        }
        void Connect(HudView h,ClassicSession game){
            if(activeHud!=null){
                foreach(var v in activeHud.Panels)v.Root.SetActive(false);
                activeHud.Context.Root.SetActive(false);
            }
            activeHud=h;
            foreach(var v in h.Panels)v.Root.SetActive(true);
            h.Disease=game.Disease;h.Country=null;
            int id=ContextId(h.Disease);
            h.Context=Group(id,0,-540);
            if(!contexts.TryGetValue(id,out h.Controller)){
                foreach(var pair in mapLinks){
                    if(pair.Value.Owner==id && pair.Value.Kind.StartsWith("CHUD")){
                        h.Controller=contexts[id]=BindContext(h.Context,pair.Key);
                        break;
                    }
                }
            }
            if(h.Controller==null)throw new InvalidDataException("No HUD context "+id);
            h.Targets.Clear();
            foreach(var panel in h.Panels)AddTargets(h,panel);
            AddTargets(h,h.Context);
            h.Targets.Sort((a,b)=>(a.Action==MapAction.NewsPanel?1:0).CompareTo(b.Action==MapAction.NewsPanel?1:0));
            Wire(h.Controller,"mpDisease",h.Disease);
            h.Controller.Setup();
            // The input bridge enumerates country actions separately.
            Wire(h.Controller,"allAbilities",new EAbilityType[0]);
            h.Controller.abilitySubScreen=h.Screen.abilitySubscreen;
            if(!h.Cure){
                bool outbreak=CGameManager.gameType==IGame.GameType.Outbreak;
                h.Dna.Objects[12769].SetActive(!outbreak);
                h.Dna.Objects[23585].SetActive(outbreak);
                string bar=h.Disease.isXenolithType?"Bar_Infected_Xenolith":"Bar_Infected";
                ((UISprite)h.Dna.Widgets[93966]).spriteName=bar;
                ((UISprite)h.Dna.Widgets[100561]).spriteName=bar;
                h.World.Objects[19767].SetActive(h.Disease.isXenolithType);
                h.World.Objects[12800].SetActive(!h.Disease.isXenolithType);
                Wire(h.Screen,"cureXenoMode",h.Disease.isXenolithType);
            }
            renderer.Ticker=h.Ticker;
            h.NewsItem.StopNewsItem();
            h.LiveTicker=false;
            Wire(h.Screen,"mlNews",new List<IGame.NewsItem>());
            h.LastDay=h.LastPoints=h.LastSpeed=-1;
            h.Screen.SetStartDate(new DateTime(game.World.startDate));
            Platform.Status("NGUI HUD connected prefab="+id+" class="+h.Controller.GetType().Name);
        }
        readonly List<Instance> pendingHudFonts=new List<Instance>();
        void RequestHud(Instance group){if(!pendingHudFonts.Contains(group))pendingHudFonts.Add(group);}
        void PrepareHudFonts(){
            // The first HUD pass starts while GameHud is hidden. Original
            // UILabel setters can also process text before new glyphs exist.
            // Prepare it only after activation and invalidate that pre-layout.
            foreach(var group in pendingHudFonts)
                foreach(var label in group.Fonts.Keys)
                    if(label.gameObject.activeInHierarchy)group.Refresh(label);
            pendingHudFonts.Clear();
        }
        static void HideFeedback(HudView h){
            HideIds(h.Dna,12771,12772,31357,32681,32783,34520);
            HideIds(h.World,17760,18042);
        }
        public void MapWidgets(ClassicSession game,Country country,int photo,int day,int speed,float zoom,string headline,int newsOffset){
            ReadMap();mapRoot.SetActive(true);showMap=true;mapLabels=true;
            var disease=game.Disease;
            int t=disease.isCure?1:0;
            var h=themes[t]??(themes[t]=CreateHud(t!=0));
            if(activeHud!=h || !ReferenceEquals(h.Disease,disease))Connect(h,game);
            bool dayChanged=day!=h.LastDay||h.Started!=game.Started;
            h.Started=game.Started;
            if(dayChanged || h.LastPoints!=disease.evoPoints){
                h.Screen.SetDay(day);
                h.Screen.SetDNAPoints(disease.evoPoints);
                // The Vita audio player handles the completion cue independently.
                Wire(h.Screen,"hasPlayedLoopingCureSound",true);
                h.Screen.SetCurePercent(disease);
                if(h.Cure)h.Screen.SetAuthorityValue(Mathf.RoundToInt(Mathf.Max(0,disease.authority*100f)),Mathf.RoundToInt(disease.authorityWeekly));
                HideFeedback(h);
                h.LastPoints=disease.evoPoints;
                RequestHud(h.Dna);RequestHud(h.World);RequestHud(h.Clock);
            }
            if(dayChanged || !ReferenceEquals(h.Country,country)){
                var ctx=h.Controller;
                if(country==null)ctx.SetContextWorld();else ctx.SetContextCountry(country);
                foreach(var icon in ctx.mpIcons)if(country!=null)icon.gameObject.SetActive(icon.trait!=Country.Trait.None);
                foreach(var pair in h.Context.Widgets){
                    var label=pair.Value as UILabel;
                    if(label!=null && uppercaseMap.Contains(pair.Key))label.text=label.text.ToUpperInvariant();
                }
                RequestHud(h.Context);
                h.Country=country;h.LastDay=day;
            }
            if(speed!=h.LastSpeed){h.Screen.SetButtonState(speed);h.LastSpeed=speed;}
            if(!h.Cure||country==null||country.GetLocalDisease(disease).hasIntel)
                UpdatePortrait(photo,country==null?0:CountryView.GetCountryState(country));
            h.Slider.value=1f-zoom;
            h.Slider.ForceUpdate();
            ShowFeed(h,game,newsOffset);
            h.LiveTicker=game.Started&&string.IsNullOrEmpty(headline);
            if(!h.LiveTicker){
                if(h.NewsItem.IsDisplaying)h.NewsItem.StopNewsItem();
                h.Ticker.gameObject.SetActive(true);
                h.Ticker.overflowMethod=UILabel.Overflow.ClampContent;
                h.Ticker.width=565;h.Ticker.height=34;
                h.Ticker.transform.localPosition=new Vector3(-580,0,0);
                h.Ticker.text=headline;h.News.Refresh(h.Ticker);
            }else{
                if(!h.NewsItem.IsDisplaying){
                    h.Ticker.gameObject.SetActive(false);
                    h.Ticker.overflowMethod=UILabel.Overflow.ResizeFreely;
                }
                BufferTickerNews(h,game);
            }
        }
        static void BufferTickerNews(HudView h,ClassicSession game) {
            if(game.PendingNews.Count>0){
                // The original BufferNews may replace this list to discard
                // expired entries; never retain it or alias PendingNews.
                var queue=(List<IGame.NewsItem>)typeof(CHUDScreen).GetField("mlNews",Fields).GetValue(h.Screen);
                queue.AddRange(game.PendingNews);
                game.PendingNews.Clear();
            }
            if(!h.NewsItem.IsDisplaying)h.Screen.BufferNews();
        }
        public void AdvanceTicker(ClassicSession game){
            var h=activeHud;
            if(h==null||!showMap||!h.LiveTicker||!mapRoot.activeInHierarchy||
               !ReferenceEquals(h.Disease,game.Disease))return;
            BufferTickerNews(h,game);
            if(h.NewsItem.IsDisplaying)scene.TickUiBehaviour(h.NewsItem);
        }
        // Render just the moving text over the retained map panels.
        public void PresentTicker(){
            var h=activeHud;
            if(h==null||!showMap||!mapRoot.activeInHierarchy)return;
            if(h.NewsItem.IsDisplaying)scene.TickUi();
            if(h.Ticker.gameObject.activeInHierarchy){
                h.News.Fonts[h.Ticker].Request(h.Ticker.text??"");
                renderer.DrawTicker(h.Clip);
            }
        }
    }
}
