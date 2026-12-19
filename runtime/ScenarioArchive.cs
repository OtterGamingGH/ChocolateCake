using System;
using System.IO;
using System.Collections.Generic;
using ICSharpCode.SharpZipLib.Zip;

namespace ChocolateCake {
    public static class ScenarioArchive {
        public static string Key(long id){return "ndemic-"+id;}
        public static void Install(long id,byte[] bytes){
            string root=LocalScenarios.Folder;
            Directory.CreateDirectory(root);
            string dest=Path.Combine(root,Key(id));
            if(id<=0 || Directory.Exists(dest))throw new IOException("Scenario already installed");
            string temp=Path.Combine(root,".partial-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try{
                // The Vita profile omits the optional DOS codepage assembly.
                ZipConstants.DefaultCodePage=65001;
                var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                byte[] block=new byte[16384];
                int entries=0,total=0;
                using(var zip=new ZipInputStream(new MemoryStream(bytes))){
                    ZipEntry f;
                    while((f=zip.GetNextEntry())!=null){
                        if(++entries>512 || f.IsCrypted || f.Size>4*1024*1024)throw new InvalidDataException("Invalid package size or encryption");
                        string path=f.Name.Replace('\\','/');
                        if(path.StartsWith("/") || path.Contains(":") || Array.IndexOf(path.Split('/'),"..")>=0)
                            throw new InvalidDataException("Invalid archive path");
                        string name=Path.GetFileName(path);
                        bool keep=f.IsFile && (name.EndsWith(".txt",StringComparison.OrdinalIgnoreCase) || name=="scenario");
                        if(keep && (name.Length>120 || !names.Add(name) || name.IndexOfAny(Path.GetInvalidFileNameChars())!=-1))
                            throw new InvalidDataException("Invalid or duplicate scenario file");
                        using(var output=keep?new FileStream(Path.Combine(temp,name),FileMode.CreateNew):null){
                            int n,size=0;
                            while((n=zip.Read(block,0,block.Length))>0){
                                total+=n;size+=n;
                                if(total>16*1024*1024 || size>4*1024*1024)throw new InvalidDataException("Package too large");
                                if(keep)output.Write(block,0,n);
                            }
                        }
                    }
                }
                string metadata=Path.Combine(temp,names.Contains("scenario.txt")?"scenario.txt":"scenario");
                if(!File.Exists(metadata) || !File.ReadAllText(metadata).Contains("scen_title:"))
                    throw new InvalidDataException("Missing scenario information");
                Directory.Move(temp,dest);
                Platform.Status("Installed custom scenario "+id+" entries="+entries+" bytes="+total);
            }finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
        }
    }
}
