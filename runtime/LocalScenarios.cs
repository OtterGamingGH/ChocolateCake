using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace ChocolateCake {
    public static class LocalScenarios {
        public static string Folder;
        [Bind(typeof(CSLocalUGCHandler),"GetScenarioDataPath")]
        public static string Root(){return Folder;}
        // Text packages use the stock Scenario loader. The Unity PNG coroutine is unavailable.
        [Bind(typeof(CSLocalUGCHandler),"GetLocalFiles")]
        public static string[] Files(CSLocalUGCHandler self,string name,string ext){
            if(ext==".png")return new string[0];
            return Directory.GetFiles(Path.Combine(Folder,Path.GetFileName(name)),"*"+ext).Select(p=>Path.GetFileName(p)).ToArray();
        }
        public static string[][] Index(){
            var rows=new List<string[]>();
            if(!Directory.Exists(Folder))return rows.ToArray();
            foreach(var dir in Directory.GetDirectories(Folder).OrderBy(s=>s)){
                string id=Path.GetFileName(dir);
                if(id.StartsWith(".partial-"))continue;
                string source=Path.Combine(dir,"scenario.txt");
                if(!File.Exists(source))source=Path.Combine(dir,"scenario");
                if(!File.Exists(source))continue;
                var fields=new Dictionary<string,string>();
                foreach(string line in File.ReadAllLines(source)){
                    int split=line.IndexOf(':');
                    if(split>0)fields[line.Substring(0,split).Trim()]=line.Substring(split+1).Trim();
                }
                Func<string,string> field=k=>fields.ContainsKey("scen_"+k)?fields["scen_"+k]:"";
                if(field("title")!="")rows.Add(new[]{id,field("title"),field("plague_type"),field("icon"),field("description"),field("genes"),field("name"),field("difficulty")});
            }
            return rows.ToArray();
        }
        public static Scenario Load(string id){
            if(string.IsNullOrEmpty(id)||id=="."||id==".."||id.IndexOfAny(new[]{'/','\\',':'})>=0)throw new InvalidDataException("Invalid scenario folder");
            var item=Scenario.LoadScenario(id,false,false,Path.Combine(Folder,id));
            if(item==null)throw new FileNotFoundException("Missing local scenario "+id);
            return item;
        }
    }
}
