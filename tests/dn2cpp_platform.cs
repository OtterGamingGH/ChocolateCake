using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
static class PlatformStageFixture {
    static MethodDefinition Method(ModuleDefinition module,string owner,string name) {
        return module.GetType(owner).Methods.Single(m => m.Name == name && m.HasBody);
    }
    static string[] Instructions(MethodDefinition method) {
        return method.Body.Instructions.Select(i => i.ToString()).ToArray();
    }
    static string[] Calls(MethodDefinition method) {
        return method.Body.Instructions.Where(i => i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt)
            .Select(i => ((MethodReference)i.Operand).FullName).ToArray();
    }
    static void Check(bool yes,string message) { if(!yes)throw new Exception(message); }
    static void Main(string[] args) {
        using(var a=ModuleDefinition.ReadModule(args[0]))
        using(var b=ModuleDefinition.ReadModule(args[1])) {
            foreach(var name in new[]{"Awake","OnDestroy","Update","get_Initialized"}) {
                Check(Instructions(Method(a,"SteamManager",name)).SequenceEqual(
                    Instructions(Method(b,"SteamManager",name))),"Steam lifecycle changed: "+name);
            }
            const string onEnable="OnEnable";
            Check(Calls(Method(a,"SteamManager",onEnable)).Where(c=>!c.Contains("::SetWarningMessageHook("))
                .SequenceEqual(Calls(Method(b,"SteamManager",onEnable))),"Non-warning call changed");
            foreach(var name in new[]{"Update","DetectActiveControlScheme"}) {
                Check(Instructions(Method(a,"CSteamControllerManager",name)).SequenceEqual(
                    Instructions(Method(b,"CSteamControllerManager",name))),"Input lifecycle changed: "+name);
            }
            foreach(var name in new[]{"ResetMousePosition","UpdateControllerCursor"}) {
                Check(Calls(Method(a,"CSteamControllerManager",name)).Where(c=>!c.Contains(" ProMouse::"))
                    .SequenceEqual(Calls(Method(b,"CSteamControllerManager",name))),"Non-ProMouse call changed: "+name);
            }
            Console.WriteLine("PASS: optional native warnings and OS warps omitted; Steam startup and portable input preserved");
        }
    }
}
