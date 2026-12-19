using System;

static class MapInfectionOverlayTest {
    static void Check(float infected,float zombie,float dead,float expected) {
        var actual=MapInfectionOverlay.Alpha(infected,zombie,dead);
        if(Math.Abs(actual-expected)>0.00001f)
            throw new Exception("Land tint alpha "+actual+" != "+expected);
    }
    static int Main(){
        Check(0,0,0,0);
        Check(1f/30000000,0,0,0); // First case still uses markers/bubbles, not a land tint.
        Check(.20f,0,0,0);
        Check(.23f,0,0,0); // Below the original minimum visible material alpha.
        Check(.25f,0,0,.015625f);
        Check(.2f,.2f,.2f,.125f);
        Check(1,0,0,.25f);
        Check(1,.5f,.5f,.25f);
        if(MapInfectionOverlay.Pack(MapInfectionOverlay.Palette.Standard,1,0,0)!=0x400000ffu
            || MapInfectionOverlay.Pack(MapInfectionOverlay.Palette.Standard,0,0,1)!=0x4028285cu
            || MapInfectionOverlay.Pack(MapInfectionOverlay.Palette.Shadow,1,0,0)!=0x40a30365u
            || MapInfectionOverlay.Pack(MapInfectionOverlay.Palette.Necroa,.01f,0,0)!=0)
            throw new Exception("Classic overlay tint/palette");
        Console.WriteLine("Passed original single-player land opacity and palette");
        return 0;
    }
}
