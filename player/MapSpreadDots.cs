using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using ChocolateCake;

// The original Unity effect accumulates deposits in per-country render
// textures. Keep a bounded, deterministic visible sample of those deposits
// instead of allocating up to 57 extra textures on Vita.
sealed class MapSpreadDots {
    internal const int Limit=1536, PaletteStart=240;
    const int Width=920,Height=365,PerCountry=128,RouteLimit=96,Tag=0x4000;
    readonly float[] areas=new float[256];
    readonly Palette[] palettes=new Palette[6];
    struct Palette {
        internal uint[] Live;
        internal int[] Ratios;
        internal uint Dead,Route;
        internal int Total;
    }
    readonly int[][] locations;
    readonly int[] live, dead, visible;
    readonly float routeSpacing;
    readonly Dictionary<Vehicle,Route> routes=new Dictionary<Vehicle,Route>();
    readonly List<Vehicle> stale=new List<Vehicle>();
    readonly Dot[] routeDots=new Dot[RouteLimit];
    int routeCount,routeHead,routeFrame,day=-1,liveTotal;
    struct Route { internal int Id,Frame; internal float Progress,Distance; internal Vector2 Point; }
    struct Dot { internal Vector2 Point; internal int Code; }

    internal static MapSpreadDots Load(string content, byte[] map, int countries) {
        if(countries>=PaletteStart)return null;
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
        routeSpacing=scale*3;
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
        // An independent reservoir per country samples only its original
        // land triangles. This never consumes Unity's gameplay RNG.
        locations=new int[countries][];
        live=new int[countries];dead=new int[countries];visible=new int[countries];
        var seen=new int[countries];var seed=new uint[countries];
        for(int i=1;i<countries;i++){locations[i]=new int[PerCountry]; seed[i]=Hash((uint)i);}
        for(int i=0;i<map.Length;i++){
            int id=map[i];
            if(id==0 || id>=countries)continue;
            int n=seen[id]++;
            if(n>=PerCountry){
                seed[id]=Hash(seed[id]);
                n=(int)(seed[id]%(uint)(n+1));
            }
            if(n<PerCountry)locations[id][n]=i;
        }
        for(int i=1;i<countries;i++){
            int n=Math.Min(PerCountry,seen[i]);
            if(n!=PerCountry)Array.Resize(ref locations[i],n);
            // Shuffle even tiny countries: the first deposit isn't tied to
            // the top edge of the source map's raster scan.
            for(int j=n-1;j>0;j--){
                seed[i]=Hash(seed[i]);int k=(int)(seed[i]%(uint)(j+1));
                int tmp=locations[i][j]; locations[i][j]=locations[i][k]; locations[i][k]=tmp;
            }
        }
    }

    static uint Hash(uint x){
        unchecked{x^=x>>16; x*=0x7feb352du; x^=x>>15; x*=0x846ca68bu; return x^(x>>16);}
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
        switch(disease.diseaseType){
        case Disease.EDiseaseType.NECROA: group=1;break;
        case Disease.EDiseaseType.NEURAX: group=disease.scenario=="cuddlebug"?5:2;break;
        case Disease.EDiseaseType.SIMIAN_FLU: group=3;break;
        case Disease.EDiseaseType.VAMPIRE: group=4;break;
        }
        var palette=palettes[group];
        for(int c=0;c<3;c++)colors[PaletteStart+c]=palette.Live[c];
        colors[PaletteStart+14]=palette.Dead;
        colors[PaletteStart+15]=palette.Route;
        if(day!=session.World.DiseaseTurn){
            day=session.World.DiseaseTurn;liveTotal=0;
            for(int i=1;i<countries.Length;i++){
                var country=countries[i];var data=disease.GetLocalDisease(country);
                int max=locations[i].Length;
                if(max==0 || !game.CanSeeDots(disease,country)){
                    live[i]=dead[i]=visible[i]=0;continue;
                }
                // Classic uses originalPopulation / (colliderArea / 3).
                long peoplePerDot=Math.Max(1L,(long)Math.Round(country.originalPopulation/(areas[i]/3f)));
                long affected=Math.Max(0,data.infectedPopulation) + Math.Max(0,data.zombiePopulation);
                live[i]=(int)Math.Min(max,affected/peoplePerDot);
                dead[i]=(palette.Dead>>24)==0?0:(int)Math.Min(max,Math.Max(0,country.deadPopulation)/peoplePerDot);
                liveTotal+=Math.Min(max,live[i]+dead[i]);
            }
        }

        for(int i=0;i<routeCount;i++){
            Dot dot=routeDots[(routeHead+RouteLimit-routeCount+i)%RouteLimit];
            Write(output,ref count,(int)dot.Point.x,(int)dot.Point.y,dot.Code);
        }

        const int room=Limit-RouteLimit;
        for(int i=1;i<locations.Length && count<output.Length/3;i++){
            int available=Math.Min(locations[i].Length,live[i]+dead[i]);
            if(liveTotal>room)available=Math.Min(available,
                Math.Max(1,(available*room)/liveTotal));
            // The original emitter permits ten new living/dead stamps per
            // update. Spread in the UI only, never altering simulation fields.
            visible[i]=Math.Min(available,visible[i]+10);
            for(int p=0;p<visible[i] && count<output.Length/3;p++){
                int pos=locations[i][p];
                uint hash=Hash((uint)pos+1u);
                bool faded=(hash%((uint)(live[i]+dead[i])))<(uint)dead[i];
                int tone=14;
                if(!faded){
                    int chance=(int)((hash>>9)%(uint)palette.Total);
                    for(tone=0;tone<palette.Ratios.Length-1;tone++){
                        chance-=palette.Ratios[tone];
                        if(chance<0)break;
                    }
                }
                // Width interpolates between the original prefab extrema.
                int code=Tag|(faded?0x100:0)|((int)((hash>>20)&15)<<4)|tone;
                Write(output,ref count,pos%Width,pos/Width,code);
            }
        }
        return count;
    }

    static void Write(short[] output,ref int count,int x,int y,int code){
        if(count>=output.Length/3 || (uint)x>=Width || (uint)y>=Height)return;
        output[3*count]=(short)x;output[3*count+1]=(short)y;output[3*count+2]=(short)code;count++;
    }
}
