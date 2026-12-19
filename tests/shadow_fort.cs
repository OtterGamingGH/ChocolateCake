using System;
using System.IO;
using System.Linq;
using ChocolateCake;
using UnityEngine;

static class ShadowFortTest {
    static void Check(bool ok,string detail){if(!ok)throw new Exception(detail);}
    static void Tick(Scene scene,ClassicSession game){
        Check(Platform.Poll()!=0,"playtest ended early");
        scene.TickUi();
        game.Update();
    }
    static int Main(string[] args){
        try {
            string data=args[0];
            using(var scene=new Scene(Path.Combine(data,"level0.bin"))){
                TextStore.Load(scene,data);
                CLocalisationManager.Initialise();
                CLocalisationManager.ActiveLanguage="English";
                new TitleRoutes(scene,_=>{});
                SPPluginManager.InitialisePluginCallbacks();
                var keys=File.ReadAllLines(Path.Combine(data,"countries.txt"));
                string path=Path.Combine(data,"media","routes.bin");
                if(!File.Exists(path))path=Path.Combine(data,"routes.bin");
                var routes=new TravelRoutes(path,keys);
#pragma warning disable 618
                UnityEngine.Random.seed=23711;
#pragma warning restore 618
                string legacy=null;
                int launchedAt=0;
                using(var game=new ClassicSession(scene,keys,Disease.EDiseaseType.VAMPIRE,0,"Release test")){
                    game.SetRoutes(routes);
                    Check(game.ChooseCountry("india"),"start");
                    game.SetSpeed(3);
                    int prev=-1,lastAction=-100,vampFlight=0;
                    bool castle=false,destroyed=false;
                    while(!game.Finished && game.World.DiseaseTurn<500 && !destroyed){
                        Tick(scene,game);
                        var d=game.Disease;
                        for(int i=game.Bonuses.Count-1;i>=0;i--)
                            if(i<game.Bonuses.Count && game.Bonuses[i].delay<=0)game.Click(game.Bonuses[i]);
                        int day=game.World.DiseaseTurn;
                        if(day==prev)continue;
                        prev=day;
                        bool hasCastle=d.GetLocalDisease(d.nexus).HasCastle;
                        if(castle && !hasCastle && game.World.countries.Any(c=>c.hasAliveFort)){
                            launchedAt=day;
                            destroyed=true;
                            continue;
                        }
                        castle|=hasCastle;
                        if(day>=360 && legacy==null){
                            var forts=game.World.countries.Where(c=>c.hasAliveFort).ToArray();
                            Check(forts.Length>0,"no active Templar forts before drone");
                            // Recreate an older offline save which knew the forts
                            // existed but had never assigned them map positions.
                            var anchors=forts.Select(c=>c.fortPosition).ToArray();
                            for(int i=0;i<forts.Length;i++)forts[i].fortPosition=null;
                            legacy=game.SaveState();
                            for(int i=0;i<forts.Length;i++)forts[i].fortPosition=anchors[i];
                        }
                        if(day%2==0){
                            var tech=d.technologies.Where(t=>!d.IsTechEvolved(t) && d.CanEvolve(t) &&
                                d.GetEvolveCost(t)>=0 && d.evoPoints>=d.GetEvolveCost(t) &&
                                (day>=150||t.id.Contains("vampire")||t.id.Contains("rage")||t.id.Contains("shadow")||
                                    t.id.Contains("flight")||t.id.Contains("lair")))
                                .OrderBy(t=>d.GetEvolveCost(t)).FirstOrDefault();
                            if(tech!=null)game.Evolve(tech);
                        }
                        if(day-lastAction<8 || d.vampires==null || d.vampires.Count==0)continue;
                        foreach(var action in game.Actions()){
                            var target=d.vampires[0].currentCountry;
                            if(action==EAbilityType.vampiretravel && vampFlight<2){
                                target=game.World.countries.Where(c=>c!=target&&c!=d.nexus)
                                    .OrderByDescending(c=>c.originalPopulation).Skip(vampFlight).FirstOrDefault();
                            }else if(action!=EAbilityType.bloodrage && action!=EAbilityType.castle)continue;
                            if(target==null || game.UseAction(action,target)!="Action issued")continue;
                            if(action==EAbilityType.vampiretravel)vampFlight++;
                            lastAction=day;
                            break;
                        }
                    }
                    Check(destroyed && legacy!=null,"Templar drone never reached the actual starting lair");
                    Console.WriteLine("Passed live Templar drone attack on day "+launchedAt);
                }
                using(var game=new ClassicSession(scene,keys,Disease.EDiseaseType.VAMPIRE,0,"Release test")){
                    game.SetRoutes(routes);
                    game.Restore(legacy);
                    var forts=game.World.countries.Where(c=>c.hasAliveFort).ToArray();
                    Check(forts.Length>0 && forts.All(c=>c.fortPosition.HasValue),"legacy save left a live fort without position");
                    game.SetSpeed(3);
                    while(!game.Finished && game.World.DiseaseTurn<=launchedAt+25)Tick(scene,game);
                    Console.WriteLine("Passed legacy fort anchor recovery and advance to day "+game.World.DiseaseTurn);
                }
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
