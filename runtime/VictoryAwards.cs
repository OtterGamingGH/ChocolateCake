using System;
using System.Linq;
using System.IO;

namespace ChocolateCake {
    // LocalGame replaces StandardGame.EndGame because its Unity screens,
    // online score upload and Steam callbacks are unavailable here.
    // Keep completion tables and thresholds in the original Assembly-CSharp.
    internal static class VictoryAwards {
        static void Give(EAchievement id){Trophies.Award(id);}
        static void Official(Disease d,string key,bool won,ScenarioInformation info){
            if(key=="fake_news"){
                if(!won)Give(EAchievement.A_weLoveFactCheckers);
                else {
                    if(d.difficulty>=2)Give(EAchievement.A_postTruthSociety);
                    if(d.difficulty>=1)Give(EAchievement.A_filterBubble);
                }
            }
            if(!won)return;
            if(key=="frozen_virus" && d.daysToGameWin<=0)Give(EAchievement.A_WhoNeedsBrains);
            if(d.difficulty>=1){
                switch(key){
                    case "mini_necroa":Give(EAchievement.A_winterhascome);break;
                    case "hell_on_earth":Give(EAchievement.A_highwaytohell);break;
                    case "recovery":Give(EAchievement.A_thinningtheherd);break;
                    case "measles":Give(EAchievement.A_connectthedots);break;
                    case "fast_cure":Give(EAchievement.A_outoftheblue);break;
                    case "leprosy":Give(EAchievement.A_gottahandittoyou);break;
                }
            }
            int[] levels=key=="board_game"?CGameManager.BoardGameRatingBands:
                key=="fake_news"?CGameManager.FakeNewsRatingBands:
                key=="mad_cow_disease"?CGameManager.MadCowDiseaseRatingBands:CGameManager.ScenarioRatingBands;
            if(levels!=null && levels.Length>=3 && d.GetScore(true,true)>levels[2])
                CGameManager.AwardScenarioCompletionAchievement(key,Trophies.ThreeStars(key,d.diseaseType,d.difficulty,info));
        }

        // A single eligible strain is required. Other cheat runs cannot
        // earn ordinary achievements or contribute to a streak.
        static void Streak(Disease d,bool won){
            if(Trophies.directory==null || d.numCheats!=1 || CGameManager.gameType!=IGame.GameType.Classic ||
                d.isSpeedRun || d.isCure)return;
            var options=d.GetCheats();
            if(options==null || options.Length!=1)return;
            bool shuffle=options[0]==Disease.ECheatType.SHUFFLE;
            if(!shuffle && options[0]!=Disease.ECheatType.LUCKY_DIP)return;
            string prefix=Path.Combine(Trophies.directory,shuffle?"shuffle":"lucky");
            for(int tier=1;tier<=3;tier+=2){
                string file=prefix+tier+".streak";
                int n;
                if(!File.Exists(file) || !int.TryParse(File.ReadAllText(file),out n) || n<0 || n>5)n=0;
                n=won && d.difficulty>=tier?Math.Min(n+1,5):0;
                File.WriteAllText(file,n.ToString());
                if(n==5)Give(shuffle?(tier==1?EAchievement.A_NormalShuffle:EAchievement.A_MegabrutalShuffle)
                                    :(tier==1?EAchievement.A_Bingo:EAchievement.A_LotteryWinner));
            }
        }

        public static void Record(World world,Disease d,Scenario scenario){
            if(world==null || d==null || CGameManager.usingDiseaseX ||
               CGameManager.gameType==IGame.GameType.Custom || d.Mission!=null)return;
            if(d.numCheats!=0){if(scenario==null)Streak(d,world.gameWon);return;}
            if(scenario!=null){
                if(!scenario.isOfficial)return;
                if(!d.isCure){
                    string key=scenario.scenarioInformation.id;
                    Official(d,key,world.gameWon,scenario.scenarioInformation);
                    return;
                }
            }
            if(!world.gameWon)return;
            Give(EAchievement.A_TheEndPlague);
            bool mega=d.difficulty>=3;
            if(d.isCure){
                if((int)d.vaccineStage!=5)Give(EAchievement.A_antivaxxer);
                if(d.totalHealthy+d.totalHealthyRecovered<world.totalPopulation*.05f)Give(EAchievement.A_doomsdaysave);
                if((int)d.cureScenario!=2 || (int)d.vaccineStage>=5)
                    CGameManager.AwardCureCompletionAchievement(d.cureScenario,mega);
                return;
            }
            switch(d.diseaseType){
                case Disease.EDiseaseType.BACTERIA:
                    if(world.DiseaseTurn<366 && string.IsNullOrEmpty(d.scenario))Give(EAchievement.A_InsaneBolt);
                    break;
                case Disease.EDiseaseType.NEURAX:
                    Give(d.daysToGameWin<=0 && d.scenario!="christmas_spirit" && d.scenario!="cuddlebug"?
                        EAchievement.A_AssumingDirectControlPC:EAchievement.A_WormFood);
                    break;
                case Disease.EDiseaseType.NECROA:
                    Give(!d.zday && !d.zdayDone?EAchievement.A_NotAnotherZombieGame:EAchievement.A_TheGloriousDead);
                    break;
                case Disease.EDiseaseType.VAMPIRE:
                    if(!d.IsTechEvolved("shadow_slaves"))Give(EAchievement.A_sadomasicist);
                    break;
                case Disease.EDiseaseType.XENOLITH_TYPE:
                    if(world.countries.Sum(country=>country.numMeteorites)<=1)Give(EAchievement.A_therecanbeonlyone);
                    if(d.difficulty==3)Give(EAchievement.A_onevisiononepurpose);
                    break;
                case Disease.EDiseaseType.SIMIAN_FLU:
                    if(d.apeTotalInfected>10)Give(EAchievement.A_apeswillrise);
                    if(d.nexus!=null && d.nexus.id=="greenland")Give(EAchievement.A_anapeisforlife);
                    if(d.noIdeaFlag==1)Give(EAchievement.A_noidea);
                    if(d.difficulty==3)Give(EAchievement.A_simianmaster);
                    break;
            }
            if(!d.isSpeedRun && d.difficulty>=1)
                CGameManager.AwardDiseaseCompletionAchievement(d.diseaseType,mega);
        }
    }
}
