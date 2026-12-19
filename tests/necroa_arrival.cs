using System;
using System.IO;
using System.Linq;
using ChocolateCake;

static class NecroaArrivalTest {
    // All purchases spend normal earned in-game DNA and use original unlocks.
    static readonly string[] Build = {
        "zoonotic_shift", "saliva_1", "saliva_2", "water_1", "cold_resistance_1",
        "water_2", "drug_resistance_1", "cold_resistance_2", "insomnia", "fever",
        "photophobia", "delirium", "cytopathic_reanimation", "horde_instinct",
        "structured_travel", "drifting_fermentation", "autolytic_delay",
        "putrefactive_resistance", "liquefactive_resistance"
    };

    static void Check(bool ok, string detail) {
        if (!ok) throw new Exception(detail);
    }

    static int Main(string[] args) {
        try {
            var data=args[0];
            var kind=Disease.EDiseaseType.NECROA;
            using (var scene=new Scene(Path.Combine(data,"level0.bin"))) {
                TextStore.Load(scene,data);
                CLocalisationManager.Initialise();
                CLocalisationManager.ActiveLanguage="English";
                new TitleRoutes(scene,_=>{});
                SPPluginManager.InitialisePluginCallbacks();
                var keys=File.ReadAllLines(Path.Combine(data,"countries.txt"));
#pragma warning disable 618
                UnityEngine.Random.seed=12345;
#pragma warning restore 618
                using (var game=new ClassicSession(scene,keys,kind,0,"PortTest")) {
                    game.SetRoutes(new TravelRoutes(Path.Combine(data,"media","routes.bin"),keys));
                    Check(game.ChooseCountry("china"),"could not select China");
                    var d=game.Disease;
                    int first=-1, feedback=0, step=0, last=-1, previousArrivals=0;
                    bool crossedCheckpoint=false;
                    Country destination=null;
                    Vehicle horde=null;
                    int issued=-1, linkedFeedback=0;
                    var areas=keys.Select(game.World.GetCountry).Where(c=>c!=null).ToArray();
                    game.NecroaDisplay+=(amount,country)=>{
                        Check(amount>0 && game.World.GetCountry(country)!=null,"invalid arrival feedback");
                        if (feedback++==0) first=game.World.DiseaseTurn;
                        if (destination!=null && country==destination.id) linkedFeedback++;
                    };
                    game.SetSpeed(3);
                    while (!game.Finished && game.World.DiseaseTurn<650 && Platform.Poll()!=0) {
                        scene.TickUi();
                        game.Update();
                        var bonus=game.Bonuses.FirstOrDefault(b=>b.delay<=0&&b.country!=null);
                        if (bonus!=null) game.Click(bonus);
                        int day=game.World.DiseaseTurn;
                        if (day==last) continue;
                        last=day;
                        if (!crossedCheckpoint && day>=337) {
                            Check(feedback==0,"arrival occurred before the expected checkpoint");
                            previousArrivals=game.Arrivals;
                            crossedCheckpoint=true;
                        }
                        if (day>340 && issued<0 && game.Actions().Contains(EAbilityType.zombie_horde)) {
                            var origins=areas.Where(c=>d.GetLocalDisease(c).zombiePopulation>100000)
                                .OrderByDescending(c=>d.GetLocalDisease(c).zombiePopulation).ToArray();
                            var targets=areas.Where(c=>c.deadPopulation<c.originalPopulation &&
                                d.GetLocalDisease(c).zombiePopulation<c.originalPopulation/50)
                                .OrderByDescending(c=>c.originalPopulation-c.deadPopulation);
                            foreach(var target in targets) {
                                var origin=origins.FirstOrDefault(c=>c!=target&&c.IsNeighbour(target));
                                if(origin==null) continue;
                                if(game.UseAction(EAbilityType.zombie_horde,target,origin)!="Action issued") break;
                                destination=target;
                                issued=day;
                                Console.WriteLine("Issued controller-equivalent horde "+origin.id+" -> "+target.id+" on day "+day);
                                break;
                            }
                        }
                        if (destination!=null && horde==null) horde=game.World.GetHordeToCountry(destination);
                        if (step>=Build.Length) continue;
                        var technology=d.technologies.Single(t=>t.id==Build[step]);
                        if (d.IsTechEvolved(technology) || d.CanEvolve(technology)
                            && d.evoPoints>=d.GetEvolveCost(technology) && game.Evolve(technology)) step++;
                    }
                    Check(step==Build.Length,"did not exercise the planned evolution route");
                    Check(horde!=null && crossedCheckpoint && issued>=337 && first>=issued && linkedFeedback>0,
                        "did not receive feedback at the actual dispatched horde destination");
                    Check(horde!=null,"dispatched horde was not tracked by the original world");
                    Check(game.Arrivals>previousArrivals && game.World.DiseaseTurn>=650,
                        "original vehicle progression failed after zombie arrival");
                    Console.WriteLine("Passed Necroa arrival day "+first+", "+feedback+
                        " positive feedback events; reached day "+game.World.DiseaseTurn);
                }
            }
            return 0;
        } catch (Exception e) {
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}
