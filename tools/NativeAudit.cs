using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
class NativeAudit {
    static void Main(string[] args) {
        var game=ModuleDefinition.ReadModule(args[0]);
        using(var output=File.CreateText(args[1])) {
            output.WriteLine("module\tentry_point\tmanaged_signature");
            foreach(var t in Audit.Types(game.Types))
                foreach(var m in t.Methods.Where(m=>m.IsPInvokeImpl))
                    output.WriteLine("{0}\t{1}\t{2}",m.PInvokeInfo.Module.Name,m.PInvokeInfo.EntryPoint,m.FullName);
        }
        using(var output=File.CreateText(args[2])) {
            foreach(var t in Audit.Types(game.Types)) {
                foreach(var m in t.Methods.Where(m=>m.HasBody))foreach(var i in m.Body.Instructions) {
                    var s=i.Operand as string; var member=i.Operand as MemberReference;
                    if(member!=null)s=member.FullName;
                    if(s!=null && new[]{"Nintendo","JoyCon","Joy-Con","Npad","PS4_Button","Switch_Button","nn.hid"}.Any(k=>s.IndexOf(k,StringComparison.OrdinalIgnoreCase)>=0))
                        output.WriteLine("{0}\t{1}\t{2}",m.FullName,i.Offset,s);
                }
            }
        }
    }
}
