using System;
using System.IO;
using UnityEngine;
using ChocolateCake;

sealed class WorldView {
    const int Width=920, Height=365;
    readonly byte[] ids;
    readonly string[] names;
    readonly long[] population;
    static string OriginalText(string name) {
        var asset=EncodedResources.Load("Data/World/"+name,typeof(TextAsset));
        if(asset==null)throw new InvalidDataException(name);
        return asset.text;
    }
    float x=Width/2, y=Height/2;
    int lastX=-1, lastY=-1, lastSelected=-1, selected;
    public WorldView(string path) {
        ids=File.ReadAllBytes(Path.Combine(path,"countries.id"));
        names=File.ReadAllLines(Path.Combine(path,"countries.txt"));
        if(ids.Length!=Width*Height) throw new InvalidDataException("country surface size");
        var world=World.Initialise(new SPWorld(),null,OriginalText("countries"),OriginalText("routes"),
            OriginalText("countryorder"),OriginalText("petridish_symptoms"));
        population=new long[names.Length];
        Platform.Status("Single-player world: "+world.countries.Count+" countries, population "+world.totalPopulation);
        for(int i=0;i<names.Length;i++) {
            string name=names[i];
            if(GameObject.Find("/WorldMap/LowPolyCountries/"+name)==null)throw new InvalidDataException(name);
            var country=world.GetCountry(name);
            if(country==null || country.originalPopulation<=0)throw new InvalidDataException("Country model: "+name);
            population[i]=country.originalPopulation;
            string key=name.Replace('_',' ');
            string local=CLocalisationManager.GetTextFromLanguage("English",key);
            names[i]=local.StartsWith("Cannot find ",StringComparison.Ordinal) ? key : local;
        }
    }
    public string Update(CSteamControllerManager manager,float multiplier) {
        Vector2 movement;
        manager.GetAction(ESteamControllerAnalogAction.main_cursor_joystick,out movement);
        float speed=300*multiplier*Math.Min(Time.unscaledDeltaTime,0.1f);
        x=Mathf.Clamp(x+speed*movement.x,0,Width-1);
        y=Mathf.Clamp(y-speed*movement.y,0,Height-1);
        int ix=(int)x, iy=(int)y;
        int hovered=ids[iy*Width+ix];
        if(manager.GetActionDown(ESteamControllerDigitalAction.main_select))selected=hovered;
        if(manager.GetActionDown(ESteamControllerDigitalAction.main_back_deselect))selected=0;
        if(ix!=lastX || iy!=lastY || selected!=lastSelected) {
            Platform.DrawMap(ids,ix,iy,selected); lastX=ix; lastY=iy; lastSelected=selected;
        }
        return "World map   |   "+(hovered==0 ? "Ocean" : names[hovered-1])+
            (selected==0 ? "" : "   |   "+names[selected-1]+" population "+population[selected-1].ToString("N0"));
    }
    public void Hide() {
        if(lastX<0)return;
        Platform.DrawMap(null,0,0,0);lastX=-1;
    }
}
