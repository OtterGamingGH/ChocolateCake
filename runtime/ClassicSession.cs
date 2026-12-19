using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Linq;
using UnityEngine;

namespace ChocolateCake {
    public sealed class ClassicSession : IDisposable {
        sealed class LocalGame : StandardGame {
            public bool Finished {get;private set;}
            public override void ResumeGame(){
                // Restore IGame timing without constructing the Unity HUD and particle systems.
                isGameSessionInterrupted=true;
                gameState=GameState.InProgress;
                timeGameSessionStarted=Time.realtimeSinceStartup-previousRecordedGameTime;
                SetSpeed(1);
            }
            public override void EndGame(EndGameReason reason) {
                if(Finished)return;
                UpdateAchievements();
                try {
                    var disease=GetMyDisease();
                    if(disease.Mission!=null){
                        if(disease.numCheats==0){
                            MissionController.Instance.OnGameEnd(disease,disease.Mission,WorldInstance.gameWon);
                            MissionController.Instance.OutbreakSettings.Save();
                        }
                    }else VictoryAwards.Record(WorldInstance,disease,CurrentLoadedScenario);
                }
                catch(Exception ex){Platform.Status("Completion awards unavailable: "+ex.Message);}
                endGameReason=reason;
                gameState=GameState.EndGame;
                Finished=true;
                SetSpeed(0);
            }
            public override void UpdateAchievements() {
                if(GetMyDisease().numCheats==0 && !CGameManager.usingDiseaseX)
                    foreach(var award in WorldInstance.achievements)Trophies.Award(award);
                WorldInstance.ClearAchievements();
            }
        }

        readonly LocalGame game;
        public TravelRoutes Routes {get;private set;}
        readonly Scene scene;
        GameObject owner;
        readonly Dictionary<string,CountryView> views=new Dictionary<string,CountryView>();
        readonly List<Vehicle> travel=new List<Vehicle>();
        readonly List<BonusIcon> expiring=new List<BonusIcon>();
        internal static ClassicSession Current {get;private set;}
        public World World {get{return game.WorldInstance;}}
        public Disease Disease {get{return game.GetMyDisease();}}
        public float SeaTint;
        public bool Started {get{return Disease!=null && Disease.nexus!=null;}}
        public bool Finished {get{return game.Finished;}}
        public int Speed {get{return game.ActualSpeed;}}
        public IList<BonusIcon> Bonuses {get{return game.ActiveBonusIcons;}}
        public IList<Vehicle> Vehicles {get{return travel;}}
        public int Arrivals {get;private set;}
        public event Action<long,string> NecroaDisplay;
        public event Action<Country,Vehicle.EVehicleType,bool,Vector3?> SpreadArrival;
        internal void ShowSpreadArrival(Vehicle vehicle,Vector3? position){
            var display=SpreadArrival;
            if(display==null || vehicle==null || vehicle.destination==null)return;
            int local=World.diseases.IndexOf(Disease);
            if(local<0)return;
            bool infected=vehicle.infected!=null && local<vehicle.infected.Length && vehicle.infected[local]>0;
            bool zombies=vehicle.zombies!=null && local<vehicle.zombies.Length && vehicle.zombies[local]>0;
            if(infected || zombies)display(vehicle.destination,vehicle.type,infected,position);
        }
        internal void ShowNecroaDisplay(long amount,Vector3 position){
            var display=NecroaDisplay;
            if(display==null||amount<=0)return;
            string closest=null;float nearest=float.PositiveInfinity;
            foreach(var pair in views){
                float distance=(pair.Value.transform.position-position).sqrMagnitude;
                if(distance<nearest){nearest=distance;closest=pair.Key;}
            }
            if(closest!=null)display(amount,closest);
        }

        public string LatestNews {get;internal set;}
        public readonly Queue<string[]> Alerts=new Queue<string[]>();
        internal sealed class NewsEntry {
            internal IGame.NewsItem Item;
            internal string Date,Title;
        }
        internal readonly List<NewsEntry> Bulletin=new List<NewsEntry>();
        internal int NewsDates;
        internal readonly List<IGame.NewsItem> PendingNews=new List<IGame.NewsItem>();
        internal void Report(string title,IGame.NewsItem item){
            if(string.IsNullOrEmpty(title))return;
            LatestNews=title;PendingNews.Add(item);
            if(Bulletin.Count==200){
                if(Bulletin[0].Date!=Bulletin[1].Date)NewsDates--;
                Bulletin.RemoveAt(0);
            }
            var d=new DateTime(World.startDate).AddDays(item.turn);
            string date=d.Day+"-"+d.Month+"-"+d.Year;
            if(Bulletin.Count==0||Bulletin[Bulletin.Count-1].Date!=date)NewsDates++;
            Bulletin.Add(new NewsEntry{Title=title,Item=item,Date=date});
        }

        public ClassicSession(Scene scene,string[] countries,Disease.EDiseaseType type,uint difficulty,string name,IGame.GameType mode=IGame.GameType.Classic,string scenarioId=null,string[] geneIds=null,Disease.ECheatType strain=Disease.ECheatType.NONE,bool restoring=false) {
            if(Current!=null)throw new InvalidOperationException("A campaign is already active");
            this.scene=scene;
            Current=this;
            try {
                var root=scene.CreateUiObject("Offline campaign",null,Vector3.zero);
                owner=root;
                var network=new CNetworkSteam();
                scene.AttachComponent(network,scene.NewId(),root.GetInstanceID());
                network.LocalPlayerInfo=new CPlayerInfoSteam {name="Vita"};
                CNetworkManager.network=network;
                CGameManager.localPlayerInfo=network.LocalPlayerInfo;
                if(type==Disease.EDiseaseType.FAKE_NEWS && scenarioId==null){mode=IGame.GameType.Official;scenarioId="fake_news";}
                CGameManager.gameType=mode;
                CSoundManager.instance=new CSoundManager();
                scene.AttachComponent(CSoundManager.instance,scene.NewId(),root.GetInstanceID());
                CGameManager.usingDiseaseX=false;
                CGameManager.lastSpeed=1;
                CGameManager.pauseHud=CGameManager.pauseInterface=CGameManager.pausePopup=false;
                COptionsManager.instance=new COptionsManager();
                scene.AttachComponent(COptionsManager.instance,scene.NewId(),root.GetInstanceID());
                var tasks=new TaskHandler();
                scene.AddBehaviour(root,tasks);
                DiseaseTrailParticles.instance=new DiseaseTrailParticles();
                scene.AttachComponent(DiseaseTrailParticles.instance,scene.NewId(),root.GetInstanceID());
                CInterfaceManager.instance=new CInterfaceManager();
                scene.AttachComponent(CInterfaceManager.instance,scene.NewId(),root.GetInstanceID());
                typeof(CInterfaceManager).GetField("countryMap",BindingFlags.Instance|BindingFlags.NonPublic)
                    .SetValue(CInterfaceManager.instance,views);
                foreach(var id in countries) {
                    var country=GameObject.Find("/WorldMap/LowPolyCountries/"+id);
                    if(country==null)throw new InvalidDataException("No map node: "+id);
                    var view=country.GetComponent<CountryView>();
                    if(view==null) {
                        view=new CountryView();
                        scene.AttachComponent(view,scene.NewId(),country.GetInstanceID());
                    }
                    views.Add(id,view);
                }
                game=new LocalGame();
                scene.AttachComponent(game,scene.NewId(),root.GetInstanceID());
                CGameManager.game=game;
                foreach(var field in typeof(IGame).GetFields(BindingFlags.Instance|BindingFlags.NonPublic))
                    if(field.FieldType==typeof(DiseaseColourSet[]))
                        field.SetValue(game,new[]{new DiseaseColourSet(),new DiseaseColourSet()});
                game.Initialise();
                Scenario scenario=null;
                if(mode!=IGame.GameType.Outbreak && !string.IsNullOrEmpty(scenarioId)){
                    scenario=mode==IGame.GameType.Custom?LocalScenarios.Load(scenarioId):Scenario.LoadScenario(scenarioId+".scenario",true,false,"");
                    if(mode!=IGame.GameType.Custom)scenario.scenarioInformation=DataImporter.ImportScenarioInformation(scenario.gamestartData);
                    scenario.scenarioInformation.filePath=scenario.filename;
                    scenario.scenarioInformation.fileName=scenarioId;
                    scenario.scenarioInformation.id=scenarioId;
                    scenario.isOfficial=mode!=IGame.GameType.Custom;
                }
                if(mode==IGame.GameType.Outbreak)DailyOutbreak.Configure(game,scenarioId);
                else {
                    if(MissionController.Instance!=null)MissionController.Instance.DeselectMission();
                    game.CreateGame(scenario,type);
                }
                game.Difficulty=difficulty;
                if(string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(game.SetupParameters.defaultName))
                    name=CLocalisationManager.GetTextFromLanguage("English",game.SetupParameters.defaultName);
                if(mode==IGame.GameType.Classic && (strain==Disease.ECheatType.SHUFFLE || strain==Disease.ECheatType.LUCKY_DIP))
                    game.ChooseCheats(new[]{strain});
                game.ChooseDisease(name,type);
                if(type==Disease.EDiseaseType.FAKE_NEWS)Disease.isFakeNews=true;
                if(mode==IGame.GameType.Outbreak && !restoring){
                    foreach(var d in game.WorldInstance.diseases)MissionController.Instance.SelectedMission.ApplyEarly(d);
                    MissionController.Instance.OutbreakSettings.Save();
                }
                var genes=game.SetupParameters.defaultGenes;
                if(genes==null || genes.Count==0)
                    genes=geneIds==null?new List<Gene>():game.AvailableGenes.Where(g=>geneIds.Contains(g.id)).ToList();
                game.ChooseGenes(genes.ToArray());
                if(geneIds!=null)Platform.Status("Setup: "+name+" / genes "+string.Join(",",genes.Select(g=>g.id).ToArray()));
                AttachCountries();
                string start=game.SetupParameters.startCountryID;
                if(!string.IsNullOrEmpty(start) && World.GetCountry(start)!=null && !Started)ChooseCountry(start);
                typeof(CInterfaceManager).GetField("localPlayerDisease",BindingFlags.Instance|BindingFlags.NonPublic)
                    .SetValue(CInterfaceManager.instance,Disease);
                CGameManager.SetPaused(false,true);
            } catch {
                Dispose();
                throw;
            }
        }

        static readonly EAbilityType[] supported={EAbilityType.investigation_team,EAbilityType.raise_priority,EAbilityType.economic_support,
            EAbilityType.reanimate,EAbilityType.zombie_horde,EAbilityType.move,EAbilityType.create_colony,EAbilityType.rampage,EAbilityType.bloodrage,EAbilityType.vampiretravel,EAbilityType.castle,EAbilityType.meteorite_aa,EAbilityType.alignment_aa,EAbilityType.shatter_aa};
        public EAbilityType[] Actions(){return supported.Where(a=>game.Abilities.ContainsKey(a) && Disease.IsAbilityActive(a.ToString())).ToArray();}
        public bool NeedsDestination(EAbilityType a){return a==EAbilityType.zombie_horde || a==EAbilityType.move;}
        public void Trojan(Country from,Country to){game.CreateNeuraxVehicle(from,to,Disease,views[from.id].transform.position,views[to.id].transform.position,-1);}
        public string UseAction(EAbilityType a,Country target,Country origin=null){
            if(!Actions().Contains(a))return "Ability unavailable";
            if(CGameManager.GetActiveAbilityCost(a,Disease)>Disease.evoPoints)return "Insufficient points";
            var view=views[target.id];var point=view.transform.position;
            var local=Disease.GetLocalDisease(target);
            var actor=Disease.vampires==null?null:Disease.vampires.FirstOrDefault(v=>v.currentCountry!=null);
            switch(a){
            case EAbilityType.alignment_aa:
                if(!local.CanBeAligned())return "Requires active crystals or infection";
                if(!game.UseAlignment(view,Disease,point))return "Alignment unavailable";
                break;
            case EAbilityType.shatter_aa:
                if(!local.CanBeShattered())return "Requires infection in an active country";
                if(!game.UseShatter(view,Disease,point))return "Shatter unavailable";
                break;
            case EAbilityType.meteorite_aa:
                if(Disease.IsContinentMeteoriteBlocked(target.continentType))return "Meteor defense active";
                if(!game.UseMeteor(view,Disease,point))return "Meteor unavailable";
                break;
            case EAbilityType.investigation_team:
            case EAbilityType.vampiretravel:
                if(actor==null || actor.currentCountry==target)return "Choose another destination";
                if(!actor.currentPosition.HasValue)actor.currentPosition=views[actor.currentCountry.id].transform.position;
                if(a==EAbilityType.investigation_team)game.CreateInvestigationTeamFlight(target,Disease,point);
                else game.CreateVampireVehicle(actor.currentCountry,target,Disease,actor.currentPosition.Value,point);
                break;
            case EAbilityType.zombie_horde:case EAbilityType.move:
                if(origin==null || origin==target)return "Choose another country";
                if(a==EAbilityType.move){
                    if(Disease.GetLocalDisease(origin).apeInfectedPopulation==0)return "No intelligent apes at the origin";
                    game.CreateApeVehicle(origin,target,Disease,views[origin.id].transform.position,point);
                }else{
                    if(Disease.GetLocalDisease(origin).zombiePopulation==0)return "No zombies at the origin";
                    game.CreateZombieVehicle(origin,target,Disease,views[origin.id].transform.position,point,-1);
                }
                break;
            case EAbilityType.raise_priority:if(!game.UseRaisePriority(view,Disease))return "Unavailable here";break;
            case EAbilityType.economic_support:if(!game.UseEconomicSupport(view,Disease))return "Unavailable here";break;
            case EAbilityType.reanimate:
                if(target.deadPopulation==0)return "No dead population here";
                var raised=game.Reanimate(target,Disease);
                if(raised>0)NecroaDisplay?.Invoke(raised,target.id);
                break;
            case EAbilityType.create_colony:
                if(target.hasApeColony || local.apeInfectedPopulation==0)return "Requires intelligent apes and space for a colony";
                game.CreateApeColony(target,Disease,point);break;
            case EAbilityType.rampage:if(local.apeInfectedPopulation==0)return "No intelligent apes here";game.UseApeRampage(view,Disease);break;
            case EAbilityType.bloodrage:case EAbilityType.castle:
                if(!Disease.vampires.Any(v=>v.currentCountry==target))return "Requires a vampire in this country";
                if(a==EAbilityType.bloodrage)game.UseBloodRage(view,Disease);else game.CreateCastle(target,Disease,point);break;
            }
            return "Action issued";
        }
        public Technology[] ManifestOptions(int group){
            return Disease.technologies.Where(t=>group==0?t.themeQtyChange>0:group==1?t.mechanicsQtyChange>0:
                group==2?t.componentQtyChange>0:t.playerQtyChange>0).ToArray();
        }
        public bool PublishManifest(Technology[] choices){
            if(!Disease.isFakeNews || Disease.fakeNewsStarted || choices.Length!=4)return false;
            for(int i=0;i<4;i++)if(!ManifestOptions(i).Contains(choices[i]))return false;
            foreach(var t in choices)if(!Disease.IsTechEvolved(t))Disease.EvolveTech(t,true);
            Disease.fakeNewsStarted=true;
            Disease.FakeNewsCreationConfirmation();
            return true;
        }
        public void SetRoutes(TravelRoutes routes){Routes=routes;}
        public string SaveState(){return game.GetSerializedGameState();}
        static readonly FieldInfo countryField=typeof(CountryView).GetField("country",BindingFlags.Instance|BindingFlags.NonPublic);
        void AttachCountries(){
            foreach(var pair in views){
                var country=World.GetCountry(pair.Key);
                countryField.SetValue(pair.Value,country);
                // Old offline saves may predate the fort-position binding.
                if(country!=null && country.hasAliveFort && !country.fortPosition.HasValue)
                    country.fortPosition=pair.Value.transform.position;
            }
        }
        public void Restore(string state){
            game.LoadGameState(state,null);AttachCountries();game.ResumeGame();
            travel.Clear();
            foreach(var vehicle in game.ActiveVehicles)
                if(vehicle.source!=null && vehicle.destination!=null)travel.Add(vehicle);
        }
        public bool ChooseCountry(string id) {
            if(Started || !game.ChooseCountry(id,false))return false;
            if(Disease.isXenolithType){
                // The opening meteor precedes the game clock. StandardGame starts on arrival.
                var first=game.ActiveVehicles.First(v=>v.subType==Vehicle.EVehicleSubType.Xeno_Start_Meteor);
                travel.Remove(first);
                game.VehicleArrived(first,first.destinationPosition);
                Arrivals++;
            }
            return true;
        }
        public bool Evolve(Technology tech) {return Started && !Finished && game.EvolveTech(tech);}
        public bool Devolve(Technology tech) {return Started && !Finished && game.DeEvolveTech(tech);}
        public bool Click(BonusIcon bonus) {return Started && !Finished && game.ClickBonusIcon(bonus);}
        public void SetSpeed(int speed) {if(!Finished)game.SetSpeed(Math.Max(0,Math.Min(3,speed)));}
        public void Update() {
            if(Finished)return;
            game.GameUpdate();
            if(Finished)return;
            foreach(var bonus in expiring) {
                if(game.ActiveBonusIcons.Contains(bonus))game.HideBonusIcon(bonus);
            }
            expiring.Clear();
            float tick=game.DeltaGameTime;
            if(tick<=0)return;
            foreach(var bonus in game.ActiveBonusIcons) {
                if(bonus.delay>0)bonus.delay=Math.Max(0,bonus.delay-tick);
            }
            for(int i=travel.Count-1;i>=0;i--) {
                var vehicle=travel[i];
                if(!game.ActiveVehicles.Contains(vehicle)) {
                    travel.RemoveAt(i);
                    continue;
                }
                if(vehicle.delay>0) {
                    vehicle.delay-=tick;
                    continue;
                }
                if(vehicle.type==Vehicle.EVehicleType.Meteor){
                    vehicle.travelProgress+=tick*(vehicle.payload==1?.5f:1f);
                    if(vehicle.travelProgress<1)continue;
                    travel.RemoveAt(i);
                    game.VehicleArrived(vehicle,vehicle.destinationPosition);
                    Arrivals++;
                    continue;
                }
                var source=views[vehicle.source.id].transform.position;
                var destination=views[vehicle.destination.id].transform.position;
                float distance;
                Vector2 position,heading;
                if(Routes==null || !Routes.Sample(vehicle,out distance,out position,out heading))
                    distance=Vector3.Distance(source,destination)+5;
                float speed=vehicle.subType==Vehicle.EVehicleSubType.Cure?60f:
                    vehicle.type==Vehicle.EVehicleType.Boat?45f:142f;
                vehicle.travelProgress+=tick*speed*Vehicle.BASE_SPEED_MULTIPLIER*World.gameSpeedModifier/Math.Max(0.001f,distance);
                if(vehicle.travelProgress<1)continue;
                travel.RemoveAt(i);
                // The original world recycles the vehicle during arrival.
                game.VehicleArrived(vehicle,destination);
                Arrivals++;
            }
        }

        internal void AppendVehicles(List<Vehicle> vehicles) {
            foreach(var vehicle in vehicles) {
                if(vehicle==null || vehicle.source==null || vehicle.destination==null || travel.Contains(vehicle))continue;
                if(vehicle.subType==Vehicle.EVehicleSubType.Cure)vehicle.delay=0;
                vehicle.travelProgress=0;
                travel.Add(vehicle);
            }
        }

        internal void ExpireBonus(BonusIcon icon) { expiring.Add(icon); }

        public void Dispose() {
            if(Current!=this)return;
            if(game!=null && game.WorldInstance!=null)game.WorldInstance.Clear();
            if(game!=null)scene.StopRoutines(game,null);
            if(owner!=null)owner.SetActive(false);
            Current=null;
            CGameManager.game=null;
            CGameManager.localPlayerInfo=null;
        }
    }

    // Presentation callbacks from IGame are routed to the Vita view.
    public static class ClassicBindings {
        [Bind(typeof(CSoundManager),"PlaySFX")] public static bool Play(CSoundManager self,string cue,bool loop,float volume){
            if(cue.Contains("vampire") || cue.Contains("ape"))Platform.PlaySound(GameSound.Start);
            return true;
        }
        [Bind(typeof(CInterfaceManager),"UpdateVampires")] public static void UpdateAgents(CInterfaceManager self){}
        [Bind(typeof(CInterfaceManager),"CreateAlignmentEffect")]
        public static void Align(CInterfaceManager self,Vector3 position,CountryView view){Platform.PlaySound(GameSound.Evolve);}
        [Bind(typeof(CInterfaceManager),"CreateShatterEffect")]
        public static void Shatter(CInterfaceManager self,Vector3 position,CountryView view){Platform.PlaySound(GameSound.Devolve);}
        [Bind(typeof(CInterfaceManager),"SetSeaFlowTint")]
        public static void SeaFlow(CInterfaceManager self,float tint){if(ClassicSession.Current!=null)ClassicSession.Current.SeaTint=tint;}
        [Bind(typeof(CountryView),"MeteorStrikeEffect")]
        public static void MeteorImpact(CountryView view,Vector3 position,bool mine,float scale){
            Platform.PlaySound(GameSound.Infect);
        }
        [Bind(typeof(CInterfaceManager),"ForceSpawnVehicles")]
        public static void ForceVehicles(CInterfaceManager self,List<Vehicle> vehicles){
            ClassicSession.Current?.AppendVehicles(vehicles);
        }
        [Bind(typeof(CountryView),"GetRandomPositionInsideCountry")]
        public static Vector3 CountryAnchor(CountryView view){return view.transform.position;}
        [Bind(typeof(CInterfaceManager),"UpdateCastle")] public static void Castle(CInterfaceManager self,CountryView view,ECastleState state){}
        [Bind(typeof(CInterfaceManager),"UpdateApeColony")] public static void Colony(CInterfaceManager self,CountryView view,EApeColonyState state){}
        [Bind(typeof(CInterfaceManager),"DestroyFort")] public static void DestroyFort(CInterfaceManager self,Country country){}
        [Bind(typeof(CountryView),"BloodRageEffect")] public static void RageEffect(CountryView view){}
        [Bind(typeof(CountryView),"BloodRageEffectEnd")] public static void EndRageEffect(CountryView view,bool instantly){}
        [Bind(typeof(CountryView),"ApeRampageEffect")] public static void RampageEffect(CountryView view,long count){}
        [Bind(typeof(CInterfaceManager),"SpawnFort")]
        public static void Fort(CInterfaceManager self,CountryView view){
            // The original AttachFort records a world-space anchor for drone
            // launch distance. Offline campaigns do not create its 3D prefab.
            var country=view?.GetCountry();
            if(country!=null && !country.fortPosition.HasValue)
                country.fortPosition=view.transform.position;
        }
        [Bind(typeof(CInterfaceManager),"UpdateApeLab")] public static void UpdateLab(CInterfaceManager self,CountryView view,EApeLabState state){}
        [Bind(typeof(Analytics),"Event")] public static void ScreenEvent(string name,bool report) {}
        [Bind(typeof(Analytics),"Event")] public static void TextEvent(string name,string value,bool report) {}
        [Bind(typeof(Analytics),"Event")] public static void NumberEvent(string name,int value,bool report) {}
        // Original arrivals report their result before recycling the vehicle.
        // Its Unity world-label pool/camera are not instantiated in the port.
        [Bind(typeof(CInterfaceManager),"SetNecroaDisplay")]
        public static void NecroaCount(CInterfaceManager self,long amount,Vector3 position) {
            ClassicSession.Current?.ShowNecroaDisplay(amount,position);
        }
        [Bind(typeof(CInterfaceManager),"SetupGameHUD")] public static void Setup(CInterfaceManager self,bool replay) {}
        [Bind(typeof(CInterfaceManager),"SetSpeedState")] public static void Speed(CInterfaceManager self,int speed,int theme,int value) {}
        [Bind(typeof(IGame),"CheckCureAnimation")] public static void CureAnimation(IGame self) {}
        [Bind(typeof(IGame),"AddVehicleSpreadWave")] public static void SpreadWave(IGame self,Vehicle vehicle,Vector3? position) {
            ClassicSession.Current?.ShowSpreadArrival(vehicle,position);
        }
        [Bind(typeof(DiseaseTrailParticles),"SetDiseaseTransferRoute")]
        public static void TravelTrail(DiseaseTrailParticles self,int index,Country source,Country destination,Vehicle.EVehicleType type) {}
        [Bind(typeof(CInterfaceManager),"SpawnVehicles")] public static void Vehicles(CInterfaceManager self,List<Vehicle> vehicles) {
            ClassicSession.Current?.AppendVehicles(vehicles);
        }
        [Bind(typeof(CInterfaceManager),"QueuePopups")] public static void Popups(CInterfaceManager self,List<PopupMessage> messages) {
            var session=ClassicSession.Current;
            if(session==null)return;
            foreach(var message in messages){
                if(message.title==null)continue;
                string heading=CLocalisationManager.GetParameterisedText(message.title,message.diseases,message.countries);
                string body=message.message==null?"":CLocalisationManager.GetParameterisedText(message.message,message.diseases,message.countries);
                if(message.country!=null){
                    string name=CLocalisationManager.GetText(message.country.name);
                    heading=heading.Replace("%C",name);body=body.Replace("%C",name);
                }
                if(message.disease!=null){
                    heading=heading.Replace("%D",message.disease.name);body=body.Replace("%D",message.disease.name);
                }
                // Popup messages and ticker news are separate queues in CHUDScreen.
                if(session.Alerts.Count<48)session.Alerts.Enqueue(new[]{heading,body,message.icon});
                Platform.Status("Popup "+message.icon+" "+heading+" "+body);
            }
        }
        [Bind(typeof(CInterfaceManager),"AddNews")] public static void News(CInterfaceManager self,List<IGame.NewsItem> messages) {
            var session=ClassicSession.Current;
            if(session==null)return;
            foreach(var message in messages)
                if(message.news!=null)session.Report(CLocalisationManager.GetParameterisedText(message.news,message.diseases,message.countries),message);
        }
        [Bind(typeof(CInterfaceManager),"SpawnBonuses")] public static void ShowBonuses(CInterfaceManager self,List<BonusIcon> bonuses) {
            foreach(var bonus in bonuses){
                switch(bonus.type){
                case BonusIcon.EBonusIconType.DNA: Platform.PlaySound(GameSound.DnaSpawn);break;
                case BonusIcon.EBonusIconType.INFECT: Platform.PlaySound(GameSound.InfectSpawn);break;
                case BonusIcon.EBonusIconType.CURE: Platform.PlaySound(GameSound.CureSpawn);break;
                }
            }
        }
        [Bind(typeof(CInterfaceManager),"ClickBonus")] public static void ClickBonus(CInterfaceManager self,BonusIcon bonus) {}
        [Bind(typeof(CInterfaceManager),"StartHideBonus")] public static void HideBonus(CInterfaceManager self,BonusIcon bonus) { ClassicSession.Current?.ExpireBonus(bonus); }
        [Bind(typeof(CInterfaceManager),"UpdateInterface")] public static void Update(CInterfaceManager self) {}
        [Bind(typeof(DiseaseTrailParticles),"UpdateVisibility")] public static void ParticleVisibility(DiseaseTrailParticles self) {}
    }
}
