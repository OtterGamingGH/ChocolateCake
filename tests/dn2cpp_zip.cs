using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using ICSharpCode.SharpZipLib.Zip;

// Isolate the actual installer and local catalog from the game engine. The
// native logging and stock Scenario loader are unrelated to archive parsing.
public class CSLocalUGCHandler {}
public class Scenario {
    public static Scenario LoadScenario(string id,bool a,bool b,string path) {
        throw new NotSupportedException("stock scenario loading is outside this fixture");
    }
}
namespace ChocolateCake {
    [AttributeUsage(AttributeTargets.Method)]
    class BindAttribute : Attribute { public BindAttribute(Type type,string method) {} }
    static class Platform { public static void Status(string text){Console.WriteLine(text);} }
}

static class ZipFixture {
    static byte[] Package(params string[] fields) {
        using(var result=new MemoryStream()) {
            using(var zip=new ZipArchive(result,ZipArchiveMode.Create,true)) {
                for(int i=0;i<fields.Length;i+=2)
                    using(var output=zip.CreateEntry(fields[i],CompressionLevel.Optimal).Open()) {
                        var bytes=Encoding.UTF8.GetBytes(fields[i+1]);
                        output.Write(bytes,0,bytes.Length);
                    }
            }
            return result.ToArray();
        }
    }

    static void Check(bool yes,string message) {
        if(!yes)throw new Exception(message);
    }

    static void Reject(long id,byte[] zip) {
        try {
            ChocolateCake.ScenarioArchive.Install(id,zip);
            throw new Exception("package unexpectedly installed");
        }catch(InvalidDataException){}
        Check(!Directory.Exists(Path.Combine(ChocolateCake.LocalScenarios.Folder,
              ChocolateCake.ScenarioArchive.Key(id))),"invalid package became visible");
        Check(!Directory.GetDirectories(ChocolateCake.LocalScenarios.Folder,".partial-*").Any(),"partial scenario left behind");
    }

    static void Main(string[] args) {
        // This assertion specifically observes the replacement initializer, before
        // ScenarioArchive.Install gets a chance to set the codepage.
        Check(ZipConstants.DefaultCodePage==65001,"AOT reference did not initialize UTF-8");
        ChocolateCake.LocalScenarios.Folder=args[0];
        ChocolateCake.ScenarioArchive.Install(73,Package("folder/scenario.txt","scen_title: Échantillon\n",
                  "folder/changé.txt","é", "folder/unneeded.dat","do not keep"));
        string dest=Path.Combine(args[0],"ndemic-73");
        Check(File.ReadAllText(Path.Combine(dest,"changé.txt"))=="é","Unicode filename/content failed round-trip");
        Check(!File.Exists(Path.Combine(dest,"unneeded.dat")),"non-scenario file was retained");
        var rows=ChocolateCake.LocalScenarios.Index();
        Check(rows.Length==1 && rows[0][0]=="ndemic-73" && rows[0][1]=="Échantillon","local scenario route did not enumerate the installed title");
        Reject(74,Package("a/scenario.txt","scen_title: duplicate\n","b/SCENARIO.TXT","same basename"));
        Reject(75,Package("scenario.txt","not scenario metadata"));
        Console.WriteLine("PASS UTF-8 initializer, deflate/text install, local catalog, duplicate and metadata rejection, partial cleanup");
    }
}
