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
                foreach(var kind in new[]{Disease.EDiseaseType.XENOLITH_TYPE}){
                    string snapshot;
                    using(var sample=new ClassicSession(scene,countries,kind,1,"Probe",geneIds:new[]{"air_burst","arid_bonus"})){
                        sample.SetRoutes(new TravelRoutes(Path.Combine(data,"routes.bin"),countries));
                        Require(sample.Disease.name=="Probe" && sample.Disease.genes.Any(g=>g.id=="arid_bonus"),"Name and gene "+kind);
                        Require(sample.Disease.technologies.Count==95,"Xenolith technology count");
                        Require(sample.ChooseCountry("china"),"Country "+kind);
                        foreach(string id in new[]{"lithic_seed","gravimetric_tether","organic_bridge"}){
                            var t=sample.Disease.GetTechnology(id);
                            Require(sample.Evolve(t),"Evolve "+id);
                        }
                        Platform.Status("Actions "+string.Join(",",sample.Actions().Select(a=>a.ToString()).ToArray()));
                        Require(sample.UseAction(EAbilityType.meteorite_aa,sample.World.GetCountry("india"))=="Action issued","Tether strike");
                        bool aligned=false,shattered=false;
                        while(sample.World.DiseaseTurn<200 && !sample.Finished && Platform.Poll()!=0){
                            scene.TickUi();sample.Update();
                            if(sample.World.DiseaseTurn>=35 && !aligned){
                                var tech=sample.Disease.GetTechnology("crystal_alignment");
                                if(sample.Disease.CanEvolve(tech) && sample.Disease.evoPoints>=sample.Disease.GetEvolveCost(tech))sample.Evolve(tech);
                                if(sample.Actions().Contains(EAbilityType.alignment_aa)){
                                    var outcome=sample.UseAction(EAbilityType.alignment_aa,sample.Disease.nexus);
                                    if(outcome=="Action issued"){aligned=true;Platform.Status("Aligned "+sample.World.DiseaseTurn);}
                                }
                            }
                            if(sample.World.DiseaseTurn>=100 && !shattered){
                                var tech=sample.Disease.GetTechnology("enable_shatter_aa");
                                if(sample.Disease.CanEvolve(tech) && sample.Disease.evoPoints>=sample.Disease.GetEvolveCost(tech))sample.Evolve(tech);
                                if(sample.Actions().Contains(EAbilityType.shatter_aa)){
                                    var outcome=sample.UseAction(EAbilityType.shatter_aa,sample.Disease.nexus);
                                    if(outcome=="Action issued"){shattered=true;Platform.Status("Shattered "+sample.World.DiseaseTurn);}
                                }
                            }
                            for(int i=sample.Bonuses.Count-1;i>=0;i--)if(sample.Bonuses[i].delay<=0)sample.Click(sample.Bonuses[i]);
                        }
                        Platform.Status("India "+sample.World.GetCountry("india").numMeteorites+" DNA "+sample.Disease.evoPoints+" infected "+sample.Disease.totalInfected+" Terrain "+sample.Disease.crystalTerrainWeightedAvg+" impacts "+sample.Disease.nexus.numMeteorites+" available "+string.Join(",",sample.Actions().Select(a=>a.ToString()).ToArray())+" techs "+string.Join(",",sample.Disease.technologies.Where(t=>sample.Disease.CanEvolve(t)).Take(12).Select(t=>t.id).ToArray()));
                        Require(sample.World.DiseaseTurn>=200 && aligned && shattered && sample.World.GetCountry("india").numMeteorites>0 && sample.Disease.crystalTerrainWeightedAvg>0,"Xenolith actions and terrain");
                        snapshot=sample.SaveState();
                    }
                    using(var loaded=new ClassicSession(scene,countries,kind,1,"")){
                        loaded.SetRoutes(new TravelRoutes(Path.Combine(data,"routes.bin"),countries));
                        loaded.Restore(snapshot);loaded.SetSpeed(3);
                        Require(loaded.World.DiseaseTurn>=200 && loaded.Disease.name=="Probe" && loaded.Disease.genes.Any(g=>g.id=="arid_bonus"),"Restored name and gene "+kind);
                        Require(loaded.Disease.genes.Any(g=>g.id=="air_burst") && loaded.Disease.IsTechEvolved("gravimetric_tether") && loaded.Disease.crystalTerrainWeightedAvg>0,"Xenolith restored state");
                        Platform.Status("Verified "+kind+" day 200, restored name, genes, terrain and tether.");
                        int prev=0;
                        while(!loaded.Finished && loaded.World.DiseaseTurn<2500 && Platform.Poll()!=0){
                            scene.TickUi();loaded.Update();
                            for(int i=loaded.Bonuses.Count-1;i>=0;i--)if(loaded.Bonuses[i].delay<=0)loaded.Click(loaded.Bonuses[i]);
                            int day=loaded.World.DiseaseTurn;
                            if(day-prev<7 || loaded.Finished)continue;
                            prev=day;
                            var tech=loaded.Disease.technologies.FirstOrDefault(t=>!loaded.Disease.IsTechEvolved(t) && loaded.Disease.CanEvolve(t) && loaded.Disease.GetEvolveCost(t)>=0 && loaded.Disease.evoPoints>=loaded.Disease.GetEvolveCost(t));
                            if(tech!=null)loaded.Evolve(tech);
                            if(day%35==0){
                                var target=loaded.World.countries.FirstOrDefault(c=>c.crystalTerrain==0 && c.incomingMeteorCount==0);
                                if(target!=null)loaded.UseAction(EAbilityType.meteorite_aa,target);
                            }
                        }
                        Platform.Status("End test, day "+loaded.World.DiseaseTurn+" terrain "+loaded.Disease.crystalTerrainWeightedAvg+" finished "+loaded.Finished+" victory "+loaded.World.gameWon);
                        Require(loaded.Finished && loaded.World.DiseaseTurn>200,"Xenolith end state");
                    }
                }
            }
            return 0;
        } catch(Exception ex) {
            Platform.Status(ex.ToString());
            return 1;
        }
    }

}
