using System;
public class Export {
 public static void Main(){
 foreach(EAchievement a in Enum.GetValues(typeof(EAchievement))) {
 if(a==EAchievement.None || !CGameManager.IsAchievementActive(a)) continue;
 Console.WriteLine((int)a+"\t"+a+"\t"+CGameManager.GetAchievementTitle(a)+"\t"+CGameManager.GetAchievementDescription(a));
 }
 }
}
