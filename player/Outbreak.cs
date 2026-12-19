using System;
using System.Linq;
using ChocolateCake;
using Mode=IGame.GameType;
sealed partial class Menu {
    Mission[] missions;
    int missionIndex;
    Mission SelectedMission {get{return missions[missionIndex];}}
    void OutbreakEntry(){
        try{
            missions=DailyOutbreak.List();
            if(missions.Length==0)throw new InvalidOperationException("No daily missions available");
            Open(Page.Outbreak);
        }catch(Exception e){Platform.Status("Outbreak unavailable "+e);Info("Outbreak",e.Message);}
    }
    void MissionSelect(){
        var m=missions[row];
        if(!m.IsPlayable()){Platform.Status("Outbreak preview "+m.seed);return;}
        missionIndex=row;
        if(!m.hasGeneratedLoadouts)m.GenerateLoadouts();
        type=m.GetDiseaseType();
        Open(Page.Loadout);
    }
    void LoadoutSelect(){
        var m=SelectedMission;
        scenarioId="outbreak_"+m.seed+"_"+row;
        origin=page;originRow=row;skipGenes=true;lockedLevel=false;
        chosenName=m.name;levelIndex=GameHud.LastDifficulty(root);slots=null;
        Open(Page.Difficulty,levelIndex);
    }
    string MissionDetails(int i){
        var m=missions[i];
        return Local(CGameManager.GetDiseaseName(m.GetDiseaseType()))+"\n"+m.GenerateDescription()+"\n\n"+
            string.Join("\n",m.mapmods.Where(x=>!x.display_hide).Select(x=>Local(x.title)).ToArray());
    }
    string LoadoutDetails(int i){
        var l=SelectedMission.loadoutOptions[i];
        return Local(l.country.name)+"\n"+string.Join("\n",LoadoutType.VisuallyStack(l.loadoutTypes).Where((v,k)=>k%2==0).ToArray());
    }
}
