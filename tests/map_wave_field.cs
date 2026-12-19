using System;

static class MapWaveFieldTest {
    static void Check(bool yes,string what){if(!yes)throw new Exception(what);}

    static MapWaveField Field(){
        var pixels=new byte[MapWaveField.Width*MapWaveField.Height];
        for(int y=120;y<260;y++)for(int x=80;x<350;x++)pixels[y*MapWaveField.Width+x]=(byte)(x<240?1:2);
        return new MapWaveField(pixels,new[]{0f,6000f,8000f},10,3);
    }

    static int Main(){
        var waves=Field();
        var repeat=Field();
        var port=new MapWaveField.Point(122,151);
        foreach(var f in new[]{waves,repeat}){
            f.AddSeed(1,port);
            f.Observe(1,500000,12000,0,.024f,true,true,false);
            var view=f.Countries[1];
            f.Tick(.1f,0);
            Check(view.Living==0,"paused frame generated live deposits");
            for(int i=0;i<5 && view.Living==0;i++)f.Tick(.1f,1);
            Check(view.Living>0,"active wave never deposited");
            Check(view.Live[0].Point.DistanceSquared(port)<=9.61f*9.61f,"first deposit jumped from its port");
            for(int i=0;i<15;i++)f.Tick(.1f,3);
            Check(view.Living>10,"wave never branched");
            for(int i=0;i<view.Living;i++)
                Check(f.CountryAt(view.Live[i].Point)==1,"deposit escaped its country mask");
            int old=view.Living;
            f.Observe(1,500000,600,30000,.0012f,true,true,false);
            for(int i=0;i<20;i++)f.Tick(.1f,3);
            Check(view.Living==old && view.Deaths>0,"old living texture lost its history or dead dots are missing");
            var clipped=new MapWaveField.Point(240,150);
            f.AddSeed(1,clipped);
            Check(f.CountryAt(view.Anchor)==1,"invalid coastal anchor");
        }
        var a=waves.Countries[1];var b=repeat.Countries[1];
        Check(a.Living==b.Living && a.Deaths==b.Deaths,"independent seeds produced different counts");
        for(int i=0;i<a.Living;i++)
            Check(a.Live[i].Style==b.Live[i].Style && a.Live[i].Point.DistanceSquared(b.Live[i].Point)==0,
                  "visual RNG is unstable");
        var tint=MapInfectionOverlay.Palette.Standard;
        Check((MapInfectionOverlay.DotTint(tint,0)>>24)==179 && (MapInfectionOverlay.DotTint(tint,1)>>24)==0,
              "country opacity differs from the original living-share attenuation");
        Check(MapInfectionOverlay.Pack(tint,.20f,0,0)==0,"separate country fill threshold changed");
        Console.WriteLine("Passed clustered, stable visual waves: "+a.Living+" live, "+a.Deaths+" dead deposits.");
        return 0;
    }
}
