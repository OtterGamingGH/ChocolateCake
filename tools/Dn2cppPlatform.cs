using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Prepare a private dn2cpp-only staged game assembly. Leave the Mono release,
// Windows input implementation, save loaders and all System.* methods intact.
static class Dn2cppPlatform {
    static MethodDefinition Find(ModuleDefinition module, string owner, string name, bool isStatic, params string[] parameters) {
        var type = module.GetType(owner);
        if (type == null)
            throw new InvalidDataException("Missing expected port boundary type " + owner);
        return type.Methods.Single(m => m.Name == name && m.IsStatic == isStatic &&
            m.ReturnType.FullName == "System.Void" && m.HasBody &&
            m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(parameters));
    }

    static bool References(MethodDefinition method, string type, string name) {
        return method.Body.Instructions.Any(i => i.Operand is MethodReference &&
            ((MethodReference)i.Operand).DeclaringType.FullName == type &&
            ((MethodReference)i.Operand).Name == name);
    }

    static void Disable(MethodDefinition method) {
        method.Body = new MethodBody(method);
        method.Body.GetILProcessor().Emit(OpCodes.Ret);
    }

    static void Main(string[] args) {
        if (args.Length != 2 || File.Exists(args[1]))
            throw new ArgumentException("Pass an existing staged Assembly-CSharp.dll and a new output file");
        using (var resolver = new DefaultAssemblyResolver()) {
            resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(args[0])));
            string pcData = Environment.GetEnvironmentVariable("PC_DATA");
            if (!String.IsNullOrEmpty(pcData)) resolver.AddSearchDirectory(Path.Combine(pcData, "Managed"));
            using (var module = ModuleDefinition.ReadModule(args[0], new ReaderParameters { AssemblyResolver = resolver }))
                Adapt(module, args[1]);
        }
    }

    static void DisableDesktopEditor(ModuleDefinition module, string owner, string name) {
        var editor = Find(module, owner, name, false);
        var callbacks = editor.Body.Instructions.Select(i => i.Operand as MethodReference)
            .Where(m => m != null && m.DeclaringType.DeclaringType != null &&
                m.DeclaringType.DeclaringType.FullName == editor.DeclaringType.FullName)
            .Select(m => m.Resolve()).Where(m => m != null && m.HasBody).ToArray();
        if (!References(editor, "CConfirmOverlay", "ShowLocalised") ||
            !callbacks.Any(m => References(m, "System.Diagnostics.Process", "Start")))
            throw new InvalidDataException("Scenario Creator callback no longer matches the hidden desktop-only launcher");
        Disable(editor);
    }

    static void Adapt(ModuleDefinition module, string output) {
        if (module.Assembly.Name.Name != "Assembly-CSharp")
            throw new InvalidDataException("Not the game's staged main assembly");
        var set = Find(module, "CrashMetadata", "Set", true, "System.String", "System.String");
        const string sentry = "Sentry.Unity.SentrySdk";
        if (!References(set, "UnityEngine.CrashReportHandler.CrashReportHandler", "SetUserMetadata"))
            throw new InvalidDataException("Crash metadata no longer uses the expected local handler");
        var remove = set.Body.Instructions.Where(i => i.Operand is MethodReference &&
            ((MethodReference)i.Operand).DeclaringType.FullName == sentry).ToArray();
        if (remove.Length != 2 || !References(set, sentry, "SetTag") || !References(set, sentry, "UnsetTag"))
            throw new InvalidDataException("Unexpected Sentry call count");
        foreach (var instruction in remove) {
            var old = (MethodReference)instruction.Operand;
            int count = old.Parameters.Count;
            if (instruction.OpCode != OpCodes.Call || old.HasThis || old.ReturnType.FullName != "System.Void" ||
                !old.Parameters.All(p => p.ParameterType.FullName == "System.String") ||
                !((old.Name == "SetTag" && count == 2) || (old.Name == "UnsetTag" && count == 1)))
                throw new InvalidDataException("Unexpected Sentry callback shape");
            // Mutate the existing instruction so branch targets and the
            // exception region remain valid; preserve argument evaluation.
            instruction.OpCode = OpCodes.Pop;
            instruction.Operand = null;
            if (count == 2) set.Body.GetILProcessor().InsertAfter(instruction, Instruction.Create(OpCodes.Pop));
        }

        DisableDesktopEditor(module, "CMainCustomSubScreen", "OnUseEditorTabButtonClick");
        DisableDesktopEditor(module, "CMainStartSubScreen", "ScenarioCreator");

        var start = Find(module, "Example", "Start", false);
        var gui = Find(module, "Example", "OnGUI", false);
        if (!References(start, "ProMouse", "GetGlobalMousePosition") ||
            !References(gui, "ProMouse", "SetGlobalCursorPosition"))
            throw new InvalidDataException("Mouse example callbacks do not match the desktop demo");
        // Only the sample component; production ProMouse callers and
        // ChocolateCake's own controller/touch/mouse input are unchanged.
        Disable(start);
        Disable(gui);
        module.Write(output);
        Console.WriteLine("dn2cpp stage: skipped unshipped Sentry tag calls, hidden desktop editor launcher, and ProMouse demo callbacks; local crash metadata preserved.");
    }
}
