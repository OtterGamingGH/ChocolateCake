using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using UnityEngine;

namespace ChocolateCake {
    public static class TextStore {
        class Entry { internal string Name; internal long Offset; internal int Size; }
        static readonly Dictionary<int,Entry> index=new Dictionary<int,Entry>();
        static string packedPath;
        public static string Name(TextAsset asset) {return index[asset.GetInstanceID()].Name;}
        [Bind(typeof(TextAsset),"get_bytes")] public static byte[] Bytes(TextAsset self) {
            var entry=index[self.GetInstanceID()];
            using(var r=new BinaryReader(File.OpenRead(packedPath))) {
                r.BaseStream.Position=entry.Offset;
                var bytes=r.ReadBytes(entry.Size);
                if(bytes.Length!=entry.Size) throw new EndOfStreamException();
                return bytes;
            }
        }
        [Bind(typeof(TextAsset),"get_text")] public static string Text(TextAsset self) {
            using(var r=new StreamReader(new MemoryStream(Bytes(self)),Encoding.UTF8,true))return r.ReadToEnd();
        }
        public static void Load(Scene scene,string directory) {
            index.Clear();
            packedPath=Path.Combine(directory,"texts.bin");
            string[] lines=File.ReadAllLines(Path.Combine(directory,"texts.tsv"));
            var root=lines[0].Split('\t');
            var loader=new EncodedResources();
            scene.AttachComponent(loader,int.Parse(root[1]),int.Parse(root[0]));
            loader.resources=new EncodedResources.Resource[lines.Length-1];
            for(int i=1;i<lines.Length;i++){
                string[] p=lines[i].Split('\t');
                var asset=(TextAsset)FormatterServices.GetUninitializedObject(typeof(TextAsset));
                scene.Attach(asset,-i);
                index.Add(-i,new Entry{Name=p[2],Offset=long.Parse(p[3]),Size=int.Parse(p[4])});
                loader.resources[i-1]=new EncodedResources.Resource{name=p[0],path=p[1],asset=asset};
            }
            typeof(EncodedResources).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).Invoke(loader,null);
        }
    }
}
