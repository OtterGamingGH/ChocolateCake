using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

// Alternate files so an interrupted write leaves the previous campaign readable.
sealed class CampaignSave {
    public long Generation;
    public DateTime SavedAt; // Local presentation only; not part of the save payload.
    public Disease.EDiseaseType Type;
    public uint Difficulty;
    public int Selected,Speed;
    public string State,Scenario,Name;
    public int Day;
    public long Population,Infected,Dead;
    public float Research;
    public IGame.GameType Mode;
    const int MaxBytes=32*1024*1024;

    static string Slot(string root,long generation) {
        return Path.Combine(root,"classic-"+(generation&1)+".sav");
    }

    public static CampaignSave Latest(string root) {
        CampaignSave best=null;
        for(int i=0;i<2;i++){
            string path=Slot(root,i);
            if(!File.Exists(path))continue;
            try{
                using(var f=File.OpenRead(path))
                using(var r=new BinaryReader(f)){
                    if(f.Length<64 || f.Length>MaxBytes || r.ReadUInt32()!=0x31534343)continue;
                    byte[] expected=r.ReadBytes(32),payload=r.ReadBytes((int)(f.Length-f.Position));
                    byte[] digest;
                    using(var sha=SHA256.Create())digest=sha.ComputeHash(payload);
                    if(!Convert.ToBase64String(digest).Equals(Convert.ToBase64String(expected)))continue;
                    using(var fields=new BinaryReader(new MemoryStream(payload))){
                        var saved=new CampaignSave {Generation=fields.ReadInt64(),Type=(Disease.EDiseaseType)fields.ReadInt32(),
                            Difficulty=fields.ReadUInt32(),Selected=fields.ReadInt32(),Speed=fields.ReadInt32(),State=fields.ReadString()};
                        if(fields.BaseStream.Position<fields.BaseStream.Length){saved.Mode=(IGame.GameType)fields.ReadInt32();saved.Scenario=fields.ReadString();}
                        if(fields.BaseStream.Position<fields.BaseStream.Length){
                            saved.Name=fields.ReadString();saved.Day=fields.ReadInt32();saved.Population=fields.ReadInt64();
                            saved.Infected=fields.ReadInt64();saved.Dead=fields.ReadInt64();saved.Research=fields.ReadSingle();
                        }
                        if(saved.Generation<0 || (saved.Generation&1)!=i || saved.Difficulty>3 ||
                           saved.Speed<0 || saved.Speed>3 || saved.State.Length==0)continue;
                        if(best==null || saved.Generation>best.Generation){
                            best=saved;
                            try{saved.SavedAt=File.GetLastWriteTime(path);}
                            catch(IOException){}
                            catch(UnauthorizedAccessException){}
                        }
                    }
                }
            }catch(IOException){continue;}
        }
        return best;
    }
    public void Write(string root) {
        var previous=Latest(root);
        Generation=previous==null?0:checked(previous.Generation+1);
        byte[] data;
        using(var mem=new MemoryStream())
        using(var w=new BinaryWriter(mem)){
            w.Write(Generation);w.Write((int)Type);w.Write(Difficulty);w.Write(Selected);w.Write(Speed);w.Write(State);w.Write((int)Mode);w.Write(Scenario??"");
            w.Write(Name??"");w.Write(Day);w.Write(Population);w.Write(Infected);w.Write(Dead);w.Write(Research);
            w.Flush();data=mem.ToArray();
        }
        if(data.Length>MaxBytes-36)throw new IOException("Campaign save exceeds maximum size");
        byte[] hash;
        using(var sha=SHA256.Create())hash=sha.ComputeHash(data);
        using(var w=new BinaryWriter(File.Create(Slot(root,Generation)))){
            w.Write(0x31534343u);w.Write(hash);w.Write(data);
        }
    }
}
