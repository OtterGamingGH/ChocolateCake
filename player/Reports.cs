using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using ChocolateCake;
using Action=ESteamControllerDigitalAction;

sealed partial class CampaignView {
    int reportTab,rankOffset,historyOffset;
    int[] rankings;
    static readonly string[] Reports={"World","Country","Country ranking","Graphs"};
    void OpenReport(int i){
        OpenOverlay(Screen.World,ESteamControllerActionSet.WorldScreen);
        Report(i);
    }
    void Report(int i){
        reportTab=(i+4)%4;rankOffset=0;dirty=true;
        if(reportTab==1 && selected==0)selected=hover>0?hover:1;
        if(reportTab==2)rankings=Enumerable.Range(1,countries.Length-1)
            .OrderByDescending(n=>session.Disease.GetLocalDisease(countries[n]).infectedPopulation).ToArray();
        Platform.Status("Report "+Reports[reportTab]);
    }
    void ReportInput(bool back,bool tap,int x,int y){
        if(back||Press(Action.world_close)){ReturnToMap();return;}
        if(Press(Action.world_open_disease)&&session.Started){OpenEvolution();return;}
        if(Press(Action.world_left)||Press(Action.world_disease_tab_left))Report(reportTab-1);
        if(Press(Action.world_right)||Press(Action.world_disease_tab_right))Report(reportTab+1);
        if(tap&&y>=61&&y<106&&x>=20&&x<940){Report((x-20)/230);return;}
        int d=Press(Action.world_up)?-1:Press(Action.world_down)?1:0;
        if(reportTab==1){
            if(tap&&y>=443&&y<485&&x>=20&&x<420)d=x<210?-1:1;
            if(d!=0){selected=1+(selected-1+d+countries.Length-1)%(countries.Length-1);dirty=true;}
        }
        if(reportTab==2){
            if(tap&&y>=466&&y<=514)d=x>480?8:-8;
            if(d!=0){rankOffset=Math.Max(0,Math.Min(rankings.Length-1,rankOffset+d));dirty=true;}
            if(tap && y>=150&&y<454 && x>=22 && x<=930){
                int pos=RankFirst()+(y-150)/38;
                if(pos<rankings.Length){selected=rankings[pos];Report(1);}
            }else if(Press(Action.world_select)){selected=rankings[rankOffset];Report(1);}
        }
    }
    int RankFirst(){return Math.Max(0,Math.Min(rankOffset-3,rankings.Length-8));}
    void ReportTabs(){
        hud.Panel(6,7,948,47,false,IsCure);
        hud.Text(reportTab==1?names[selected]:Reports[reportTab],22,16,679,24);
        hud.Button("Back",862,13,84,33,false,IsCure);
        for(int i=0;i<4;i++){
            hud.Skin(i==reportTab?"Tab_Middle_Tabbed":"Tab_Middle_Normal",20+230*i,61,225,42,IsCure);
            hud.Text(Reports[i],42+230*i,72,194,17);
        }
    }
    void DrawRankings(){
        hud.Text("Country",44,117,302,17);hud.Text("Infected",400,117,204,17);hud.Text("Dead",677,117,205,17);
        int start=RankFirst();
        for(int i=start;i<Math.Min(start+8,rankings.Length);i++){
            int n=rankings[i],top=150+(i-start)*38;
            var c=countries[n];
            hud.Panel(22,top,915,35,i==rankOffset,IsCure);
            hud.Text((i+1)+".   "+names[n],43,top+7,349,17);
            hud.Text(Num(session.Disease.GetLocalDisease(c).infectedPopulation),400,top+7,255,17);
            hud.Text(Num(c.deadPopulation),677,top+7,239,17);
        }
        hud.Button("Previous",27,466,168,41,false,IsCure);hud.Button("Next",765,466,161,41,false,IsCure);
    }
    void DrawTrend(){
        hud.Panel(20,114,920,343,false,IsCure);
        hud.Text("Population trend",42,124,402,21);
        var d=session.Disease;
        var history=CGameManager.game.GetHistory(d);
        hud.Text("Infected   "+Num(d.totalInfected),43,168,375,18);
        hud.Text("Dead   "+Num(d.totalDead),501,168,389,18);
        if(history.Count==0){hud.Text("No history recorded yet.",54,257,600,18);return;}
        int count=Math.Min(110,history.Count);
        double total=Math.Max(1,session.World.totalPopulation);
        for(int i=0;i<count;i++){
            var h=history[(int)((long)i*(history.Count-1)/Math.Max(1,count-1))];
            float width=857f/count;
            hud.Sample(50+width*i,415,width,204*(float)(h.totalInfected/total),204*(float)(h.totalDead/total));
        }
        hud.Text("Day "+history[0].turn,46,423,200,15);hud.Text("Day "+history[history.Count-1].turn,802,423,124,15);
    }
    static readonly FieldInfo TechOrder=typeof(Disease).GetField("techEvolved",BindingFlags.Instance|BindingFlags.NonPublic);
    static readonly FieldInfo DiseaseHistory=typeof(Disease).GetField("history",BindingFlags.Instance|BindingFlags.NonPublic);
    readonly List<TechHistory> entries=new List<TechHistory>();
    void RefreshChanges(Disease d){
        var first=new Dictionary<string,TechHistory>();
        foreach(var h in (List<History>)DiseaseHistory.GetValue(d)){
            var e=h as TechHistory;
            if(e!=null && !string.IsNullOrEmpty(e.id) && !first.ContainsKey(e.id))first.Add(e.id,e);
        }
        entries.Clear();
        foreach(var id in (HashSet<string>)TechOrder.GetValue(d)){
            TechHistory e;
            if(!first.TryGetValue(id,out e))continue;
            var tech=d.GetTechnology(id);
            if(tech!=null && !string.IsNullOrEmpty(tech.name))entries.Add(e);
        }
    }
    static readonly Vector2[] symptomLocations={
        new Vector2(191,142),new Vector2(129,229),new Vector2(174,279),new Vector2(535,146),
        new Vector2(576,228),new Vector2(555,287),new Vector2(525,359)
    };
    int symptomIndex=-1;
    void InspectSymptom(int x,int y){
        symptomIndex=-1;
        for(int i=0;i<Math.Min(symptomLocations.Length,session.World.petriDishSymptoms.Count);i++)
            if((symptomLocations[i]-new Vector2(x,y)).sqrMagnitude<29*29){symptomIndex=i;break;}
        dirty=true;
    }
    void DrawSymptomHexes(){
        var symptoms=session.World.petriDishSymptoms;
        for(int i=0;i<Math.Min(symptomLocations.Length,symptoms.Count);i++){
            var p=symptomLocations[i];var symptom=symptoms[i];
            hud.Icon(i==symptomIndex?"Hex_Evolved":"Hex_Unevolved",p.x-26,p.y-26,52);
            hud.Icon(symptom.GetGraphic(),p.x-15,p.y-15,30);
            hud.Icon(symptom.GetOverlay(),p.x-15,p.y-15,30);
            hud.Icon(symptom.GetNumber(),p.x-15,p.y-15,30);
        }
        if(symptomIndex>=0 && symptomIndex<symptoms.Count){
            var item=symptoms[symptomIndex];
            hud.Panel(212,141,285,191,false,true);
            hud.Text(Local(item.name),226,152,258,17);
            hud.Text(Local(item.description),226,187,258,14,7);
        }
    }
    int SpecimenIndex(){
        if(IsCure)switch(session.Disease.cureScenario){
        case Disease.ECureScenario.Cure_Virus:return 1;
        case Disease.ECureScenario.Cure_Fungus:return 2;
        case Disease.ECureScenario.Cure_Parasite:return 3;
        case Disease.ECureScenario.Cure_Prion:return 4;
        case Disease.ECureScenario.Cure_Nanovirus:return 5;
        case Disease.ECureScenario.Cure_Bioweapon:return 6;
        case Disease.ECureScenario.Cure_DiseaseX:case Disease.ECureScenario.Cure_Frozen_Virus:return 12;
        default:return 0;
        }
        switch(diseaseType){
        case Disease.EDiseaseType.NEURAX:return 7;
        case Disease.EDiseaseType.NECROA:return 8;
        case Disease.EDiseaseType.SIMIAN_FLU:return 9;
        case Disease.EDiseaseType.VAMPIRE:return 10;
        case Disease.EDiseaseType.XENOLITH_TYPE:return 11;
        case Disease.EDiseaseType.DISEASEX:return 12;
        default:return Math.Max(0,Math.Min(6,(int)diseaseType));
        }
    }
    void DrawDiseaseOverview(){
        var d=session.Disease;
        Platform.Overview(SpecimenIndex(),IsCure?1:0);
        if(IsCure)DrawSymptomHexes();
        hud.Panel(18,399,606,133,false,IsCure);
        hud.KeyStats(d);
        hud.Panel(632,64,311,185,false,IsCure);
        hud.DiseaseTrend(d);
        // CEvolutionHistorySubScreen uses evolution order, then finds the
        // first event for each tech. Empty entries stay blank.
        hud.Panel(632,256,311,276,false,IsCure);
        hud.Text(Local(IsCure?"IG_Cure_Organisation_History":"IG_Evolution_History").ToUpperInvariant(),643,266,290,15);
        historyOffset=Math.Min(historyOffset,Math.Max(0,entries.Count-5));
        for(int i=0;i<5;i++){
            int y=296+i*45;
            hud.Bar(644,y,284,1,new Color32(185,205,209,46));
            if(i+historyOffset>=entries.Count)continue;
            var e=entries[i+historyOffset];var tech=d.GetTechnology(e.id);
            hud.Icon(tech.baseGraphic,645,y+5,32);
            hud.Text(Local(tech.name),683,y+9,159,14,2);
            if(!tech.isPreEvolved)hud.Text(CUtils.FormatDateShort(new DateTime(session.World.startDate).AddDays(e.turn)),847,y+10,84,12);
        }
        if(entries.Count>5)hud.Bar(934,296+177f*historyOffset/(entries.Count-5),3,44,new Color32(200,218,221,210));
    }
}
