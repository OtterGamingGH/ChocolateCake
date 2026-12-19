using System;

// Bounded offline representation of the original country texture's deposit history.
// The renderer's random stream is deliberately independent of the simulation.
sealed class MapWaveField {
    internal const int Width=920,Height=365;
    internal struct Point {
        internal float X,Y;
        internal Point(float x,float y){X=x;Y=y;}
        internal float DistanceSquared(Point p){float x=X-p.X,y=Y-p.Y;return x*x+y*y;}
    }
    internal struct Deposit {
        internal Point Point;
        internal uint Style;
    }
    struct Wave {
        internal Point End;
        internal int Dots;
    }
    internal sealed class Country {
        internal readonly Deposit[] Live=new Deposit[128],Dead=new Deposit[64];
        internal int Living,Deaths;
        internal long Infected,Killed,People=1;
        internal bool CanDraw;
        internal long LiveBudget,DeadBudget;
        internal float Pending;
        internal int LiveCap,DeadCap,Next,NextDead;
        internal Point Anchor;
        internal bool HasAnchor;
        internal uint State;
        internal readonly int Id;
        internal int LiveCount,DeadCount;
        readonly Wave[] liveWaves=new Wave[24],deadWaves=new Wave[8];

        internal Country(int id){
            Id=id;State=Hash((uint)id+17);
        }
        internal uint Random(){
            State=Hash(State);
            return State;
        }
        internal void Push(Point point,bool dead) {
            var waves=dead?deadWaves:liveWaves;
            int n=dead?DeadCount:LiveCount;
            if(n==waves.Length)return;
            // Keep nearby repeated arrivals from filling the entire local bank.
            if(!dead && n>0 && waves[n-1].End.DistanceSquared(point)<1)return;
            waves[n]=new Wave{End=point};
            if(dead)DeadCount++;else LiveCount++;
        }
        internal bool Put(MapWaveField map,bool dead){
            var waves=dead?deadWaves:liveWaves;
            int available=dead?DeadCount:LiveCount;
            if(available==0){
                if(!HasAnchor)return false;
                Push(dead?map.RandomLand(this):Anchor,dead);
                available=1;
            }
            int cursor=dead?NextDead++:Next++;
            int at=cursor%available;
            var wave=waves[at];
            Point moved;
            if(!map.Move(this,wave.End,dead,false,out moved))return false;
            wave.End=moved;
            wave.Dots++;
            if(!dead && wave.Dots==10 && map.Move(this,wave.End,false,true,out moved))
                Push(moved,false);
            if(!dead && wave.Dots>=15)wave.Dots=0; // recycle a live slot; existing dots stay put
            waves[at]=wave;
            var value=new Deposit{Point=wave.End,Style=Random()};
            if(dead)Dead[Deaths++]=value;else Live[Living++]=value;
            return true;
        }
    }

    readonly byte[] surface;
    readonly float[] areas;
    readonly float projection;
    readonly Point[] fallback;
    internal readonly Country[] Countries;
    internal MapWaveField(byte[] surface,float[] areas,float projection,int count) {
        this.surface=surface;this.areas=areas;this.projection=projection;
        Countries=new Country[count];fallback=new Point[count];
        for(int i=1;i<count;i++)Countries[i]=new Country(i);
        var hit=new int[count];
        for(int i=0;i<surface.Length;i++){
            int id=surface[i];
            if(id==0 || id>=count)continue;
            var country=Countries[id];
            if(country.Random()%(uint)++hit[id]==0)
                fallback[id]=new Point(i%Width,i/Width);
        }
    }
    internal static uint Hash(uint x){
        unchecked{x^=x>>16; x*=0x7feb352du; x^=x>>15; x*=0x846ca68bu; return x^(x>>16);}
    }
    internal int CountryAt(Point p){
        if(!(p.X>=0 && p.X<Width && p.Y>=0 && p.Y<Height))return 0;
        return surface[(int)p.Y*Width+(int)p.X];
    }
    Point RandomLand(Country country){
        // Secondary births use the land mask and an independent RNG.
        for(int j=0;j<20;j++){
            var p=Offset(country,country.Anchor,projection*3);
            if(CountryAt(p)==country.Id)return p;
        }
        return fallback[country.Id];
    }
    Point Offset(Country country,Point p,float radius){
        // Uniform sample in a disk, rather than a square/angle bias.
        for(int n=0;n<8;n++){
            uint r=country.Random();
            float x=(r&0xffff)/32767.5f-1, y=(r>>16)/32767.5f-1;
            if(x*x+y*y<=1)return new Point(p.X+x*radius,p.Y+y*radius);
        }
        return p;
    }
    bool Move(Country country,Point from,bool dead,bool fork,out Point result){
        float radius=.8f*projection*Math.Min(2f,Math.Max(1f,areas[country.Id]/5000f));
        for(int i=0;i<(fork?4:2);i++){
            var p=Offset(country,from,radius);
            int next=CountryAt(p);
            if(!dead && next>0 && next<Countries.Length && next!=country.Id && country.Random()%20>=9)
                AddSeed(next,p);
            if(next==country.Id){result=p;return true;}
        }
        result=from;
        return false;
    }

    internal void AddSeed(int id,Point? point=null){
        if(id<=0 || id>=Countries.Length)return;
        var state=Countries[id];
        Point p=point??fallback[id];
        if(CountryAt(p)!=id){
            // A runway or seaport icon can lie just outside the fitted
            // land raster. Snap to the closest actual land around that port.
            var best=fallback[id];float distance=float.PositiveInfinity;
            if(p.X>=0 && p.X<Width && p.Y>=0 && p.Y<Height)
                for(int y=Math.Max(0,(int)p.Y-24);y<Math.Min(Height,(int)p.Y+25);y++)
                    for(int x=Math.Max(0,(int)p.X-24);x<Math.Min(Width,(int)p.X+25);x++){
                        if(surface[y*Width+x]!=id)continue;
                        var candidate=new Point(x,y);float dx=candidate.DistanceSquared(p);
                        if(dx<distance){best=candidate;distance=dx;}
                    }
            p=best;
        }
        if(!state.HasAnchor){state.Anchor=p;state.HasAnchor=true;}
        state.Push(p,false);
    }

    internal void Observe(int id,long population,long infected,long killed,float prevalence,
                          bool canDraw,bool canDrawDeaths,bool reconstruct) {
        var c=Countries[id];
        c.CanDraw=canDraw;
        if(!canDraw)return;
        c.People=Math.Max(1L,(long)Math.Round(population/(areas[id]/3f)));
        c.LiveCap=Math.Min(c.Live.Length,Math.Max(1,(int)Math.Ceiling(areas[id]/2.7f)));
        c.DeadCap=canDrawDeaths?c.Dead.Length:0;
        if(!c.HasAnchor && ((infected>0 && prevalence>.25f) || ((infected>0 || killed>0) && reconstruct)))AddSeed(id);
        c.LiveBudget+=infected-c.Infected;
        c.DeadBudget+=killed-c.Killed;
        c.Infected=infected;c.Killed=killed;
        // The original bootstraps the first 10 live points; it doesn't wait
        // for an entire people-per-dot increment on the first few turns.
        if(infected>0 && c.Living<10 && c.LiveBudget<c.People)
            c.LiveBudget+=Math.Min(infected,10)*c.People/10;
        if(killed>100 && c.Deaths<2)
            c.DeadBudget+=4*c.People;
        if(reconstruct)Emit(c,c.Live.Length+c.Dead.Length,true);
    }

    int Emit(Country c,int available,bool reconstruct) {
        if(!c.HasAnchor || !c.CanDraw)return 0;
        int n=0,misses=0;
        while(available>0 && c.Living<c.LiveCap && c.LiveBudget>c.People){
            if(!c.Put(this,false)){if(reconstruct && ++misses<16)continue;break;}
            misses=0;
            c.LiveBudget-=c.People;available--;n++;
        }
        long deadCost=4*c.People;misses=0;
        while(available>0 && c.Deaths<c.DeadCap && c.DeadBudget>deadCost){
            if(!c.Put(this,true)){if(reconstruct && ++misses<16)continue;break;}
            misses=0;
            c.DeadBudget-=deadCost;available--;n++;
        }
        return n;
    }

    internal void Tick(float elapsed,int speed) {
        if(!(elapsed>0) || speed<=0)return;
        int remaining=128;
        for(int i=1;i<Countries.Length && remaining>0;i++){
            var c=Countries[i];
            if(!c.CanDraw || !c.HasAnchor)continue;
            long live=Math.Min(c.LiveCap-c.Living,Math.Max(0,c.LiveBudget/c.People));
            long dead=Math.Min(c.DeadCap-c.Deaths,Math.Max(0,c.DeadBudget/(4*c.People)));
            if(live+dead<=0)continue;
            // Unity queues grow with scaled delta time, queued count and game speed.
            c.Pending=Math.Min(24,c.Pending+Math.Min(.16f,elapsed)*(live+dead)*speed);
            int spend=Math.Min(remaining,(int)c.Pending);
            if(spend==0)continue;
            remaining-=Emit(c,spend,false);
            c.Pending-=spend;
        }
    }
}
