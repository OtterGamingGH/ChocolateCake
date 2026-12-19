using System;
using System.IO;
using System.Linq;
namespace ChocolateCake {
    public static class DailyOutbreak {
        sealed class SettingsStore:ISaves {
            internal string file;
            public override byte[] LoadOutbreakSettings(){
                return File.Exists(file)?File.ReadAllBytes(file):null;
            }
            public override void SaveOutbreakSettings(byte[] data){
                string temp=file+".tmp";
                File.WriteAllBytes(temp,data);
                if(File.Exists(file))File.Delete(file);
                File.Move(temp,file);
            }
        }
        // Keep local XP and results. The PC online leaderboard needs an account.
        [Bind(typeof(MissionController),"PostData")]
        public static void LocalScore(MissionController controller,string url,int seed,int score,string uid){
            Platform.Status("Outbreak local result seed="+seed+" score="+score);
        }
        static bool ready;
        public static void Ensure(){
            if(ready)return;
            CGameManager.saves=new SettingsStore { file=Path.Combine(Path.GetDirectoryName(LocalScenarios.Folder),"OutbreakSettings.data") };
            MissionController.Initialise();
            MissionController.Instance.IsInstalledCallback+=s=>false;
            ready=true;
        }
        public static Mission[] List(){
            Ensure();
            var generator=MissionController.Instance;
            var seeds=generator.GetDailySeeds();
            generator.RemoveOldMissions(seeds);
            var result=seeds.Select(generator.GetMission).Where(m=>m.ShouldMissionShow()).ToArray();
            Platform.Status("Outbreak daily missions "+string.Join(",",result.Select(m=>m.seed+"="+m.GetDiseaseType()).ToArray()));
            return result;
        }
        public static void Configure(IGame game,string token){
            Ensure();
            var parts=token.Split('_');
            int seed=int.Parse(parts[1]),loadout=int.Parse(parts[2]);
            var manager=MissionController.Instance;
            var mission=manager.GetMission(seed);
            if(!mission.hasGeneratedLoadouts)mission.GenerateLoadouts();
            if(loadout<0 || loadout>=mission.loadoutOptions.Length)throw new InvalidDataException("Invalid loadout");
            game.SetupParameters.missionSeed=seed;
            game.SetupParameters.missionChosenLoadout=loadout;
            game.CreateGame();
            manager.SelectMission(seed);
            game.WorldInstance.InitialiseMission(seed,loadout);
            game.SetupParameters.fixedStartCountry=true;
            game.SetupParameters.missionSeed=seed;
            game.SetupParameters.missionChosenLoadout=loadout;
            game.SetupParameters.startCountryID=mission.GetChosenLoadout().country.id;
            Platform.Status("Outbreak seed="+seed+" modifiers="+mission.mapmods.Count+" loadout="+loadout+" country="+game.SetupParameters.startCountryID);
        }
    }
}
