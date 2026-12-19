using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChocolateCake;

static class CampaignTest {
    static void Require(bool condition,string message) {
        if(!condition)throw new InvalidOperationException(message);
    }

    static int Main(string[] args) {
        try {
            var data=args[0];
            int seed=int.Parse(args[1]);
            using(var scene=new Scene(Path.Combine(data,"level0.bin"))) {
                TextStore.Load(scene,data);
                CLocalisationManager.Initialise();
                CLocalisationManager.ActiveLanguage="English";
                new TitleRoutes(scene,_=>{});
                SPPluginManager.InitialisePluginCallbacks();
                var countries=File.ReadAllLines(Path.Combine(data,"countries.txt"));
#pragma warning disable 618
                UnityEngine.Random.seed=seed;
#pragma warning restore 618
                using(var session=new ClassicSession(scene,countries,Disease.EDiseaseType.BACTERIA,0,"Vita")) {
                    session.SetRoutes(new TravelRoutes(Path.Combine(data,"routes.bin"),countries));
                    Require(session.ChooseCountry("china"),"Starting country");
                    Play(scene,session,seed);
                }
                CheckLethality(scene,countries,data);
                foreach(var kind in new[]{Disease.EDiseaseType.BACTERIA,Disease.EDiseaseType.VIRUS,Disease.EDiseaseType.FUNGUS,Disease.EDiseaseType.PARASITE,Disease.EDiseaseType.PRION,Disease.EDiseaseType.NANO_VIRUS,Disease.EDiseaseType.BIO_WEAPON,Disease.EDiseaseType.NEURAX,Disease.EDiseaseType.NECROA,Disease.EDiseaseType.SIMIAN_FLU,Disease.EDiseaseType.VAMPIRE}){
                    string snapshot;
                    using(var sample=new ClassicSession(scene,countries,kind,1,"Probe",geneIds:new[]{"arid_bonus"})){
                        sample.SetRoutes(new TravelRoutes(Path.Combine(data,"routes.bin"),countries));
                        Require(sample.Disease.name=="Probe" && sample.Disease.genes.Any(g=>g.id=="arid_bonus"),"Name and gene "+kind);
                        Require(sample.ChooseCountry("china"),"Country "+kind);
                        while(sample.World.DiseaseTurn<15 && !sample.Finished && Platform.Poll()!=0){
                            scene.TickUi();sample.Update();
                        }
                        Require(sample.World.DiseaseTurn>=15,"Day 15 "+kind);
                        snapshot=sample.SaveState();
                    }
                    using(var loaded=new ClassicSession(scene,countries,kind,1,"")){
                        loaded.SetRoutes(new TravelRoutes(Path.Combine(data,"routes.bin"),countries));
                        loaded.Restore(snapshot);
                        Require(loaded.World.DiseaseTurn>=15 && loaded.Disease.name=="Probe" && loaded.Disease.genes.Any(g=>g.id=="arid_bonus"),"Restored name and gene "+kind);
                        int savedDay=loaded.World.DiseaseTurn;
                        loaded.SetSpeed(2);
                        for(int f=0;f<80 && loaded.World.DiseaseTurn==savedDay && Platform.Poll()!=0;f++){
                            scene.TickUi();loaded.Update();
                        }
                        Require(loaded.World.DiseaseTurn>savedDay,"Resume clock "+kind);
                        Platform.Status("Verified "+kind+" day 15, restored name and gene and advanced to "+loaded.World.DiseaseTurn+".");
                    }
                }
                using(var special=new ClassicSession(scene,countries,Disease.EDiseaseType.FAKE_NEWS,1,"Vita")){
                    special.SetRoutes(new TravelRoutes(Path.Combine(data,"routes.bin"),countries));
                    Require(special.Disease.diseaseType==Disease.EDiseaseType.FAKE_NEWS && special.Disease.technologies.Count==127 && CGameManager.game.CurrentLoadedScenario.filename=="fake_news.scenario","Official Fake News data");
                    Require(special.ChooseCountry("china"),"Fake News starting country");
                    var manifest=Enumerable.Range(0,4).Select(i=>special.ManifestOptions(i).First()).ToArray();
                    Require(special.PublishManifest(manifest) && special.Disease.fakeNewsStarted,"Manifesto publication");
                    while(special.World.DiseaseTurn<150 && !special.Finished && Platform.Poll()!=0){
                        scene.TickUi();special.Update();
                    }
                    Require(special.World.DiseaseTurn>=150,"Fake News update pipeline");
                    Platform.Status("Official Fake News simulation advanced 150 turns with "+special.Disease.technologies.Count+" technologies.");
                }
            }
            return 0;
        } catch(Exception ex) {
            Platform.Status(ex.ToString());
            return 1;
        }
    }

    // Exercise the real event and plugin loop. The synthetic grant is confined
    // to this disposable session so purchases occur on a deterministic turn.
    static void CheckLethality(Scene scene,string[] countries,string data){
#pragma warning disable 618
        UnityEngine.Random.seed=23711;
#pragma warning restore 618
        using(var session=new ClassicSession(scene,countries,Disease.EDiseaseType.BACTERIA,0,"Regression")){
            session.SetRoutes(new TravelRoutes(Path.Combine(data,"routes.bin"),countries));
            Require(session.ChooseCountry("china"),"Regression campaign start");
            session.SetSpeed(3);
            var disease=session.Disease;
            bool purchased=false,delayed=false;
            while(!session.Finished&&session.World.DiseaseTurn<100&&Platform.Poll()!=0){
                scene.TickUi();session.Update();
                if(!purchased && session.World.DiseaseTurn>=10){
                    disease.evoPoints=999;
                    foreach(string id in new[]{"coughing","rash","pneumonia","pulmonary_oedema","pulmonary_fibrosis","total_organ_failure","coma"}){
                        var t=disease.technologies.First(x=>x.id==id);
                        Require(disease.IsTechEvolved(t)||session.Evolve(t),"Purchase "+id);
                    }
                    purchased=true;
                }
                if(disease.lethalityDelayTurns>0)delayed=true;
            }
            Require(purchased && delayed && disease.lethalityDelayTurns==0 && disease.globalLethality>0 &&
                disease.GetCurrentTotalKilled()>0,"Lethality did not leave its delay phase");
            Platform.Status($"Lethality day {session.World.DiseaseTurn} current {disease.globalLethality} max {disease.globalLethalityMax} dead {disease.GetCurrentTotalKilled()}");
        }
    }

    static void Play(Scene scene,ClassicSession session,int seed) {
        var active=new HashSet<Vehicle>();
        int previousDay=-1,bought=0,bonuses=0;
        long peakInfected=0;
        while(!session.Finished && session.World.DiseaseTurn<1500 && Platform.Poll()!=0) {
            scene.TickUi();
            session.Update();
            active.Clear();
            foreach(var vehicle in CGameManager.game.ActiveVehicles)
                Require(active.Add(vehicle),"A vehicle is active twice at day "+session.World.DiseaseTurn);
            if(session.Finished)break;
            for(int i=session.Bonuses.Count-1;i>=0;i--) {
                var bonus=session.Bonuses[i];
                if(bonus.delay<=0 && session.Click(bonus))bonuses++;
            }
            int day=session.World.DiseaseTurn;
            if(day==previousDay)continue;
            previousDay=day;
            var disease=session.Disease;
            peakInfected=Math.Max(peakInfected,disease.totalInfected);
            if(day%7!=0)continue;
            var tech=disease.technologies.FirstOrDefault(t=>!disease.IsTechEvolved(t) && disease.CanEvolve(t) &&
                disease.evoPoints>=disease.GetEvolveCost(t));
            if(tech!=null && session.Evolve(tech))bought++;
        }
        Require(peakInfected>1 && bought>0 && bonuses>0 && session.Arrivals>50,"Campaign actions and spread");
        Require(session.Finished,"The original simulation did not finish the campaign");
        Platform.Status($"Campaign seed {seed}: day {session.World.DiseaseTurn}, {session.Arrivals} vehicle arrivals, "+
            $"{bonuses} bonuses, {bought} purchases, peak infected {peakInfected}, victory {session.World.gameWon}.");
    }
}
