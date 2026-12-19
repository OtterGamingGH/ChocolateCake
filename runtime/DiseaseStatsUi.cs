using System;
using UnityEngine;
using C=Gene.EGeneCategory;

namespace ChocolateCake {
    public sealed partial class GameHud {
        sealed class StatPanel {
            internal Instance View;
            internal CDiseaseStatsSubScreen Controller;
            internal CDiseaseScreen Screen;
        }
        readonly StatPanel[] stats=new StatPanel[2];
        GameObject statsRoot;
        Instance overviewGenes;
        bool wantStats;
        StatPanel LoadStats(int key){
            var v=Instantiate(key,statsRoot,Vector3.zero);
            var stat=Attach<CDiseaseStatsSubScreen>(v.Root);
            var screen=Attach<CDiseaseScreen>(v.Root);
            SetPrivate<IGameSubScreen>(stat,"gameScreen",screen);
            int[] ids=templates[key].Links;
            stat.startDate=(UILabel)v.Widgets[ids[0]];
            stat.startLocation=(UILabel)v.Widgets[ids[1]];
            stat.plagueType=(UILabel)v.Widgets[ids[2]];
            stat.difficulty=(UILabel)v.Widgets[ids[3]];
            stat.geneticComplexity=(UILabel)v.Widgets[ids[4]];
            stat.dnaUsed=(UILabel)v.Widgets[ids[5]];
            stat.dailyInfections=(UILabel)v.Widgets[ids[6]];
            stat.dailyDeaths=(UILabel)v.Widgets[ids[7]];
            stat.averageInfection=(UILabel)v.Widgets[ids[8]];
            stat.averageDeaths=(UILabel)v.Widgets[ids[9]];
            return new StatPanel{Controller=stat,View=v,Screen=screen};
        }
        static readonly int[] frames={90139,90118,90109,90084,90074};
        static readonly int[] graphics={90134,90126,90101,90092,87455};
        static string GeneFrame(C c,bool cure){
            const string rootName="GeneModification_DiseaseScreen";
            if(cure)return rootName+"_Cure";
            switch(c){
            case C.simian1:return rootName+"_Human";
            case C.simian2:return rootName+"_Ape";
            case C.zombie:return rootName+"_Necroa";
            case C.blood:case C.flight:case C.shadow:return rootName+"_Vampire";
            default:return rootName;
            }
        }
        public void KeyStats(Disease d){
            if(statsRoot==null){
                OpenUi();
                statsRoot=Canvas("DiseaseStatistics",new Vector3(18,-403,0));
                statsRoot.transform.localScale=Vector3.one*.46f;
                overviewGenes=Instantiate(23,statsRoot,new Vector3(952,231,0));
            }
            wantStats=true;
            int k=d.isCure?1:0;
            if(stats[k]==null)stats[k]=LoadStats(21+k);
            var panel=stats[k];
            if(stats[1-k]!=null)stats[1-k].View.Root.SetActive(false);
            panel.View.Root.SetActive(true);
            SetPrivate(panel.Screen,"disease",d);
            panel.Controller.Refresh();
            foreach(int id in templates[21+k].Links)panel.View.Refresh((UILabel)panel.View.Widgets[id]);
            for(int i=0;i<frames.Length;i++){
                var frame=(UISprite)overviewGenes.Widgets[frames[i]];
                frame.gameObject.SetActive(i<d.genes.Count);
                if(i>=d.genes.Count)continue;
                var g=d.genes[i];
                frame.spriteName=GeneFrame(g.geneCategory,d.isCure);
                var icon=(UISprite)overviewGenes.Widgets[graphics[i]];
                icon.atlas=extras;icon.spriteName=g.geneGraphic.Replace("'","");
            }
        }
    }
}
