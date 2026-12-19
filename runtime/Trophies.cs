using System;
using System.IO;
using System.Collections.Generic;

namespace ChocolateCake {
    public static class Trophies {
        static readonly HashSet<EAchievement> earned=new HashSet<EAchievement>();
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)]
        static extern void QueueNative(int award);
        internal static string directory {get;private set;}
        static string[] official=new string[0];
        static readonly EAchievement platinum=EAchievement.A_Fully_Evolved;
        public static bool Included(EAchievement a){
            return a!=EAchievement.None && a!=EAchievement.A_coopmode && ((int)a<133 || (int)a>143) &&
                   (int)a!=147 && CGameManager.IsAchievementActive(a);
        }
        static readonly EAchievement[] required=Array.FindAll((EAchievement[])Enum.GetValues(typeof(EAchievement)),
            a=>a!=EAchievement.A_Fully_Evolved && Included(a));
        public static void SetScenarios(string[] ids){official=ids;}
        internal static bool ThreeStars(string key,Disease.EDiseaseType kind,int level,ScenarioInformation info){
            if(directory==null || string.IsNullOrEmpty(key) || key.IndexOfAny(new[]{'/','\\',':'})>=0)return false;
            string marker=Path.Combine(directory,"stars-"+key);
            if(level>=1 && level<=3)using(File.Create(marker+"-"+(int)kind)){}
            using(File.Create(marker)){}
            if(official.Length>0 && Array.TrueForAll(official,k=>File.Exists(Path.Combine(directory,"stars-"+k))))
                Award(EAchievement.A_Scenario_Master);
            var allowed=info.GetDiseaseTypes();
            var types=allowed==null?CGameManager.ActiveDiseases:new List<Disease.EDiseaseType>(allowed).ToArray();
            return types.Length>0 && Array.TrueForAll(types,t=>(int)t==15 || File.Exists(marker+"-"+(int)t));
        }
        static void Complete(){
            // The local catalog mirrors the playable PC list. The system platinum
            // separately requires successful native unlocks in both sets.
            if(earned.Contains(platinum) || required.Length!=233 || earned.Count<required.Length ||
               !Array.TrueForAll(required,earned.Contains))return;
            Store(platinum);
        }
        public static string Notice {get;private set;}
        public static float Until {get;private set;}
        public static bool Earned(EAchievement id){return earned.Contains(id);}
        public static void Open(string root){
            directory=Path.Combine(root,"trophies");
            Directory.CreateDirectory(directory);
            earned.Clear();official=new string[0];
            foreach(string path in Directory.GetFiles(directory,"*.award")){
                int value;
                if(int.TryParse(Path.GetFileNameWithoutExtension(path),out value) && value!=(int)platinum &&
                   Enum.IsDefined(typeof(EAchievement),(EAchievement)value) && (EAchievement)value!=EAchievement.None &&
                   Included((EAchievement)value) && earned.Add((EAchievement)value))
                    QueueNative(value);
            }
            Complete();
        }
        [Bind(typeof(CGameManager),"AwardAchievement")]
        public static bool Award(EAchievement? value){
            if(CGameManager.gameType==IGame.GameType.Custom || CGameManager.usingDiseaseX)return false;
            if(directory==null || !value.HasValue || !Included(value.Value) || earned.Contains(value.Value))return false;
            if(value.Value==platinum || value.Value==EAchievement.None || !Store(value.Value))return false;
            Complete();
            return true;
        }
        static bool Store(EAchievement id){
            try {
                string path=Path.Combine(directory,((int)id)+".award");
                if(!File.Exists(path))using(File.Create(path)){}
            }catch(IOException ex){Platform.Status("Trophy write failed: "+ex.Message);return false;}
            earned.Add(id);
            if(id!=platinum)QueueNative((int)id);
            Notice=CGameManager.GetAchievementTitle(id);
            Until=UnityEngine.Time.unscaledTime+4;
            Platform.Status("Trophy unlocked: "+id);
            return true;
        }
    }
}
