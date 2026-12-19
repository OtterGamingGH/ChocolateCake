using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using ChocolateCake;
using UnityEngine;

sealed partial class CampaignView {
    // The slot order is the serialized CInterfaceManager reference order.
    static readonly string[] templates={
        "CountrySelect","Infect","DNA","Cure","Neurax","Death","Necroa","ApeColony","VampireLair",
        "InfectOther","DNAOther","CureOther","NeuraxOther","DeathOther","NexusFound","NexusDNA",
        "DoubleInfectedDNA","Nuke","CountrySelectP2Intention","CountrySelectP2Selected","Xenolith",
        "XenolithDna","XenolithInfect","XenolithCountrySelect","CureDeath","CureInfected",
        "CureProgress","CureSelect","CureNexusInfected"
    };
    readonly BonusObject[] prefabs=new BonusObject[templates.Length];
    readonly float[] height=new float[31],scale=new float[31];
    Func<BonusIcon.EBonusIconType,bool,BonusObject> lookup;
    readonly Dictionary<BonusIcon,int> kinds=new Dictionary<BonusIcon,int>();
    void LoadBubbles(string content){
        var owner=CInterfaceManager.instance;
        var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        var type=typeof(CInterfaceManager);
        for(int i=0;i<templates.Length;i++){
            prefabs[i]=new BonusObject();
            type.GetField("template"+templates[i],flags).SetValue(owner,prefabs[i]);
        }
        lookup=(Func<BonusIcon.EBonusIconType,bool,BonusObject>)Delegate.CreateDelegate(
            typeof(Func<BonusIcon.EBonusIconType,bool,BonusObject>),owner,type.GetMethod("GetBonusTemplate",flags));
        string path=Path.Combine(content,"media","marks.rgba");
        if(!File.Exists(path))path=Path.Combine("app0:","sce_sys","media","marks.rgba");
        using(var reader=new BinaryReader(File.OpenRead(path))){
            if(reader.ReadUInt32()!=0x32424343 || reader.BaseStream.Length!=528332)throw new InvalidDataException("Bubble atlas version");
            for(int i=0;i<31;i++){
                height[i]=reader.ReadSingle();scale[i]=reader.ReadSingle();
                reader.BaseStream.Position+=12;
            }
        }
        Platform.Status("Bubbles loaded templates="+prefabs.Length+" tracks=Spawn,Clicked,Die,Hover");
    }
    int BubbleType(BonusIcon icon){
        int kind;
        if(kinds.TryGetValue(icon,out kind))return kind;
        var selected=lookup(icon.type,true);
        kind=Array.FindIndex(prefabs,b=>ReferenceEquals(b,selected));
        if(kind<0)throw new InvalidDataException("Unbound bonus "+icon.type);
        kinds[icon]=kind;
        Platform.Status("Original bubble type="+icon.type+" template="+templates[kind]+" country="+icon.country.id);
        return kind;
    }
    int BubbleFrame(BonusIcon icon){
        float since;
        if(!born.TryGetValue(icon,out since))return 0;
        return Math.Min(30,Math.Max(0,(int)((Time.unscaledTime-since)*60)));
    }
    BonusIcon hovered;
    float hoverStart;
    BonusIcon NearestBonus(bool allowPin=true) {
        float distance=float.MaxValue;
        BonusIcon nearest=null;
        foreach(var icon in session.Bonuses){
            int id;
            if(icon.country==null || icon.delay>0 || !indices.TryGetValue(icon.country,out id))continue;
            var center=centers[id];
            int i=BubbleFrame(icon);
            float dx=((int)center.x-x)*zoom,dy=((int)center.y-y)*zoom;
            float offset=height[i]*22f;
            float d=dx*dx+(dy-offset)*(dy-offset),r=Math.Max(10f,22f*scale[i]);
            if(d>r*r){
                if(!allowPin || dx*dx+dy*dy>16*16)continue;
                d=1000+dx*dx+dy*dy;
            }
            if(d>=distance)continue;
            distance=d;nearest=icon;
        }
        return nearest;
    }
    void DrawBubbles(ref int count){
        var target=NearestBonus(false);
        if(hovered!=target){hovered=target;hoverStart=Time.unscaledTime;}
        foreach(var icon in session.Bonuses){
            int id;
            if(icon.country==null || icon.delay>0 || !indices.TryGetValue(icon.country,out id))continue;
            if(!born.ContainsKey(icon))born[icon]=Time.unscaledTime;
            int phase=BubbleFrame(icon);
            if(phase==30 && hovered==icon)phase=171+Math.Min(30,(int)((Time.unscaledTime-hoverStart)*60));
            Mark(ref count,centers[id],1024+32*phase+BubbleType(icon));
        }
        stale.Clear();
        foreach(var key in born.Keys)if(!session.Bonuses.Contains(key))stale.Add(key);
        foreach(var key in stale){
            int id;
            if(key.country!=null && indices.TryGetValue(key.country,out id))
                bursts.Add(new Burst{point=centers[id],type=kinds[key],time=Time.unscaledTime,expired=true});
            born.Remove(key);kinds.Remove(key);
        }
        for(int i=bursts.Count-1;i>=0;i--){
            var b=bursts[i];int phase=Math.Max(0,(int)((Time.unscaledTime-b.time)*60));
            if(phase>=(b.expired?121:119)){bursts.RemoveAt(i);continue;}
            if(!b.expired && phase>=6 && phase<118)
                Mark(ref count,b.point,1024+32*(202+(phase-6)/2)+b.type);
            if(!b.expired && phase>=19)continue;
            Mark(ref count,b.point,1024+32*((b.expired?50:31)+phase)+b.type);
        }
    }
}
