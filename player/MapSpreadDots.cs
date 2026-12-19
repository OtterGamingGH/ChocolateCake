using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using ChocolateCake;

// The original Unity effect accumulates deposits in per-country render
// textures. Keep a bounded, deterministic visible sample of those deposits
// instead of allocating up to 57 extra textures on Vita.
sealed class MapSpreadDots {
    internal const int Limit=1536, PaletteStart=240, CountryTints=128;
    const int Width=920,Height=365,RouteLimit=96,Tag=0x4000;
    readonly float[] areas=new float[256];
    readonly Palette[] palettes=new Palette[6];
    struct Palette {
        internal uint[] Live;
        internal int[] Ratios;
        internal uint Dead,Route;
        internal int Total;
    }
    readonly MapWaveField field;
    readonly float routeSpacing;
    internal float Projection {get;private set;}
    readonly Dictionary<Vehicle,Route> routes=new Dictionary<Vehicle,Route>();
    readonly List<Vehicle> stale=new List<Vehicle>();
    readonly Dot[] routeDots=new Dot[RouteLimit];
    int routeCount,routeHead,routeFrame,day=-1;
    float previousDraw;
    struct Route { internal int Id,Frame; internal float Progress,Distance; internal Vector2 Point; }
    struct Dot { internal Vector2 Point; internal int Code; }

    internal static MapSpreadDots Load(string content, byte[] map, int countries) {
        if(countries>PaletteStart-CountryTints)return null;
        // AOT's Unix CoreLib needs a slash before Vita device mounts.
        // Desktop reuses those mount names as physical relative directories.
        var app=(content.StartsWith("/ux0:",StringComparison.Ordinal)?"/":"")+"app0:/";
        var path=app+"media/spread-dots.bin";
        if(!File.Exists(path))path=Path.Combine(content,"media","spread-dots.bin");
        if(!File.Exists(path))path=app+"sce_sys/media/spread-dots.bin";
        try {
            using(var file=File.OpenRead(path))
            using(var data=new BinaryReader(file)){
                if(file.Length!=34000 || data.ReadUInt32()!=0x32444343u)return null;
                var effect=new MapSpreadDots(data,map,countries);
                Platform.Status("Map spread effects ready");
                return effect;
            }
        }catch(IOException){return null;}
        catch(InvalidDataException){return null;}
        catch(UnauthorizedAccessException){return null;}
    }
    MapSpreadDots(BinaryReader file,byte[] map,int countries) {
        float scale=file.ReadSingle(),min=file.ReadSingle(),max=file.ReadSingle();
        if(!(scale>=1 && scale<=200 && min>0 && max>=min && max<=1))throw new InvalidDataException("Spread stamp dimensions");
        routeSpacing=scale*3;Projection=scale;
        for(int i=0;i<areas.Length;i++){
            areas[i]=file.ReadSingle();
            if(i>0 && i<countries && !(areas[i]>0 && areas[i]<100000000))throw new InvalidDataException("Spread collider area");
        }
        file.BaseStream.Seek(33808,SeekOrigin.Begin);
        for(int p=0;p<palettes.Length;p++){
            var row=new Palette{Live=new uint[3],Ratios=new int[3]};
            for(int i=0;i<3;i++)row.Live[i]=file.ReadUInt32();
            for(int i=0;i<3;i++){
                row.Ratios[i]=file.ReadInt32();
                if(row.Ratios[i]<0 || row.Ratios[i]>1000)throw new InvalidDataException("Spread palette");
                row.Total+=row.Ratios[i];
            }
            if(row.Total<=0)throw new InvalidDataException("Spread palette is empty");
            row.Dead=file.ReadUInt32();row.Route=file.ReadUInt32();
            palettes[p]=row;
        }
        field=new MapWaveField(map,areas,scale,countries);
        previousDraw=Time.unscaledTime;
    }
    internal void Seed(int country,Vector2? point=null){
        field.AddSeed(country,point.HasValue?(MapWaveField.Point?)new MapWaveField.Point(point.Value.x,point.Value.y):null);
    }

    internal void BeginRoutes(){routeFrame++;}
    internal void Track(Vehicle vehicle,Vector2 point){
        Route s;
        if(!routes.TryGetValue(vehicle,out s) || s.Id!=vehicle.id || vehicle.travelProgress<s.Progress){
            s=new Route{Id=vehicle.id};
        }else{
            float distance=Vector2.Distance(s.Point,point);
            if(distance>0 && distance<Width/2){
                float spacing=Math.Max(routeSpacing,(s.Distance+distance)/30);
                for(float step=spacing-s.Distance;step<distance;step+=spacing){
                    if(step<0)continue;
                    routeDots[routeHead]=new Dot{Point=Vector2.Lerp(s.Point,point,step/distance),Code=Tag|0x100|0xf};
                    routeHead=(routeHead+1)%RouteLimit;routeCount=Math.Min(RouteLimit,routeCount+1);
                }
                s.Distance=(s.Distance+distance)%spacing;
            }else if(distance>=Width/2)s.Distance=0;
        }
        s.Frame=routeFrame;s.Point=point;s.Progress=vehicle.travelProgress;
        routes[vehicle]=s;
    }
    void ForgetRemoved(){
        foreach(var pair in routes)if(pair.Value.Frame!=routeFrame)stale.Add(pair.Key);
        foreach(var item in stale)routes.Remove(item);
        stale.Clear();
    }

    internal int Append(short[] output,int count, uint[] colors,ClassicSession session,Country[] countries){
        ForgetRemoved();
        var disease=session.Disease;
        if(!session.Started || disease.isCure || disease.isXenolithType)return count;
        var game=CGameManager.game;
        int group=0;
        var tint=MapInfectionOverlay.Palette.Standard;
        switch(disease.diseaseType){
        case Disease.EDiseaseType.NECROA: group=1;tint=MapInfectionOverlay.Palette.Necroa;break;
        case Disease.EDiseaseType.NEURAX: group=disease.scenario=="cuddlebug"?5:2;
            tint=group==5?MapInfectionOverlay.Palette.Cuddlebug:MapInfectionOverlay.Palette.Neurax;break;
        case Disease.EDiseaseType.SIMIAN_FLU: group=3;tint=MapInfectionOverlay.Palette.Simian;break;
        case Disease.EDiseaseType.VAMPIRE: group=4;tint=MapInfectionOverlay.Palette.Shadow;break;
        }
        var palette=palettes[group];
        for(int c=0;c<3;c++)colors[PaletteStart+c]=palette.Live[c];
        colors[PaletteStart+14]=palette.Dead;
        colors[PaletteStart+15]=palette.Route;
        if(day!=session.World.DiseaseTurn){
            bool reconstruct=day<0 && session.World.DiseaseTurn>0;
            day=session.World.DiseaseTurn;
            for(int i=1;i<countries.Length;i++){
                var country=countries[i];var data=disease.GetLocalDisease(country);
                long affected=Math.Max(0,data.infectedPopulation) +
                    (disease.HasScenExtraPop()?0:Math.Max(0,data.zombiePopulation));
                field.Observe(i,country.originalPopulation,affected,Math.Max(0,data.killedPopulation),
                    data.infectedPercent,game.CanSeeDots(disease,country),(palette.Dead>>24)!=0,reconstruct);
                // Original Classic infection material alpha is .7 * living share,
                // not the multiplayer square-root alpha rule.
                colors[CountryTints+i]=MapInfectionOverlay.DotTint(tint,country.deadPercent);
            }
        }
        float now=Time.unscaledTime;
        field.Tick(now-previousDraw,session.Speed);previousDraw=now;
        for(int i=0;i<routeCount;i++){
            Dot dot=routeDots[(routeHead+RouteLimit-routeCount+i)%RouteLimit];
            Write(output,ref count,dot.Point.x,dot.Point.y,dot.Code,0);
        }

        int sum=0;
        foreach(var c in field.Countries)if(c!=null && c.CanDraw)sum+=c.Living+c.Deaths;
        const int room=Limit-RouteLimit;
        // Draw living and killed passes separately; these aren't interchangeable dots.
        for(int pass=0;pass<2;pass++)for(int i=1;i<countries.Length;i++){
            var c=field.Countries[i];
            if(!c.CanDraw)continue;
            int total=pass==0?c.Living:c.Deaths;
            var points=pass==0?c.Live:c.Dead;
            int budget=sum>room?Math.Max(1,(int)((long)total*room/sum)):total;
            for(int k=0;k<budget && k<total && count<output.Length/3;k++){
                var deposit=points[k*total/budget];uint style=deposit.Style;
                int tone=14;
                if(pass==0){
                    int chance=(int)((style>>9)%(uint)palette.Total);
                    for(tone=0;tone<palette.Ratios.Length-1;tone++){
                        chance-=palette.Ratios[tone];
                        if(chance<0)break;
                    }
                }
                int code=Tag|(pass!=0?0x100:0)|((int)((style>>20)&15)<<4)|tone;
                Write(output,ref count,deposit.Point.X,deposit.Point.Y,code,pass==0?i:0);
            }
        }
        return count;
    }

    static void Write(short[] output,ref int count,float x,float y,int code,int country){
        if(count>=output.Length/3 || !(x>=0 && y>=0 && x<Width && y<Height))return;
        output[3*count]=unchecked((short)(((int)(x*8))|((country&7)<<13)));
        output[3*count+1]=unchecked((short)(((int)(y*8))|((country>>3)<<12)));output[3*count+2]=(short)code;count++;
    }
}
