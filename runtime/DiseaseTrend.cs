using System;
using UnityEngine;

namespace ChocolateCake {
    public sealed partial class GameHud {
        // CDiseaseGraphSubScreen plots the three trait series against turn.
        // Batch segments into one mesh instead of issuing a draw per sample.
        readonly Color32[] trendColours=new Color32[4];
        readonly float[] trendVerts=new float[4*180*16];
        readonly byte[] trendTint=new byte[4*180*16];
        static readonly string[] classicKeys={"Infectivity","Severity","Lethality","Xeno-forming"};
        static readonly string[] cureKeys={"Infection Rate","Mortality Rate","Non-compliance"};
        static float Trait(GameStats sample,int line){
            switch(line){
            case 0:return sample.infectiousness;
            case 1:return sample.severity;
            case 2:return sample.lethality;
            default:return sample.crystalTerrainWeightedAvg;
            }
        }
        public void DiseaseTrend(Disease disease){
            var history=CGameManager.game.GetHistory(disease);
            int lines=disease.isXenolithType?4:3;
            var legends=disease.isCure?cureKeys:classicKeys;
            Text(CLocalisationManager.GetText("IG_Trend").ToUpperInvariant(),643,73,239,16);
            Text(CLocalisationManager.GetText("IG_Days"),718,227,75,11);
            Text(CLocalisationManager.GetText("IG_Effect"),855,212,80,11);
            for(int i=0;i<lines;i++){
                Bar(839,113+19*i,6,12,trendColours[i]);
                Text(CLocalisationManager.GetText(legends[i]),850,112+19*i,88,10);
            }
            Color32 grid=new Color32(209,223,236,64);
            for(int i=0;i<5;i++)Bar(648,112+27*i,180,1,grid);
            for(int i=0;i<7;i++)Bar(648+30*i,112,1,109,grid);
            if(history.Count==0)return;
            int samples=Math.Min(181,history.Count);
            float max=1;
            if(lines==4)max=100;
            else foreach(var h in history)max=Math.Max(max,Math.Max(h.infectiousness,Math.Max(h.severity,h.lethality)));
            float start=history[0].turn,scale=179f/Math.Max(1f,history[history.Count-1].turn-start);
            int at=0;
            for(int i=0;i<lines;i++){
                Color32 color=trendColours[i];
                float lastX=648,lastY=220-107*Mathf.Clamp01(Trait(history[0],i)/max);
                if(samples==1)Bar(lastX,lastY,3,2,color);
                for(int j=1;j<samples;j++){
                    var entry=history[(int)((long)j*(history.Count-1)/(samples-1))];
                    float x=648+(entry.turn-start)*scale,y=220-107*Mathf.Clamp01(Trait(entry,i)/max);
                    float dx=x-lastX,dy=y-lastY,len=Mathf.Max(.001f,Mathf.Sqrt(dx*dx+dy*dy));
                    for(int v=0;v<4;v++){
                        float side=(v<2?-.8f:.8f)/len;
                        bool end=v==1||v==2;
                        trendVerts[at]=(end?x:lastX)-dy*side;
                        trendVerts[at+1]=(end?y:lastY)+dx*side;
                        trendTint[at]=color.r;trendTint[at+1]=color.g;trendTint[at+2]=color.b;trendTint[at+3]=255;
                        at+=4;
                    }
                    lastX=x;lastY=y;
                }
            }
            if(at>0)Platform.DrawNgui(solidTexture,0,white,1,1,trendVerts,trendTint,at/4);
        }
    }
}
