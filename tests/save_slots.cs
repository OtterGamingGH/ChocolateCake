using System;
using System.IO;

static class SaveSlotsTest {
    static void Main(string[] args) {
        string root=args[0];
        var save=new CampaignSave{Type=Disease.EDiseaseType.FUNGUS,Difficulty=2,Selected=3,Speed=1,State="first"};
        save.Write(root);
        save.State="second";save.Write(root);
        if(CampaignSave.Latest(root).State!="second")throw new Exception("Latest complete save");
        File.WriteAllBytes(Path.Combine(root,"classic-1.sav"),new byte[40]);
        if(CampaignSave.Latest(root).State!="first")throw new Exception("Interrupted write recovery");
        save.State="third";save.Write(root);
        var path=Path.Combine(root,"classic-1.sav");
        byte[] bytes=File.ReadAllBytes(path);bytes[bytes.Length-1]^=1;File.WriteAllBytes(path,bytes);
        if(CampaignSave.Latest(root).State!="first")throw new Exception("Checksum fallback");
        Console.WriteLine("Two save generations, interrupted write and checksum fallback passed.");
    }
}
