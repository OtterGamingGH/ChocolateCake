using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;

class Audit {
    public static IEnumerable<TypeDefinition> Types(IEnumerable<TypeDefinition> roots) {
        foreach (var t in roots) {
            yield return t;
            foreach (var child in Types(t.NestedTypes)) yield return child;
        }
    }
    static void Main(string[] args) {
        using (var calls = File.CreateText(Path.Combine(args[1], "calls.tsv")))
        using (var controls = File.CreateText(Path.Combine(args[1], "controllers.tsv"))) {
            calls.WriteLine("caller_assembly\tcaller\til_offset\topcode\ttarget_assembly\ttarget");
            controls.WriteLine("type\tmethod\toperand");
            foreach (string file in Directory.GetFiles(args[0], "*.dll").OrderBy(p=>p)) {
                using (var module = ModuleDefinition.ReadModule(file)) {
                    foreach (var type in Types(module.Types))
                    foreach (var method in type.Methods.Where(m => m.HasBody))
                    foreach (var il in method.Body.Instructions) {
                        var member = il.Operand as MemberReference;
                        var owner = member == null ? null : member.DeclaringType;
                        if (owner != null && owner.Namespace.StartsWith("UnityEngine", StringComparison.Ordinal))
                            calls.WriteLine("{0}\t{1}\t{2:x4}\t{3}\t{4}\t{5}", module.Name, method.FullName, il.Offset, il.OpCode, owner.Scope.Name, member.FullName);
                        if (module.Name=="Assembly-CSharp.dll" && (type.Name.Contains("Switch") || type.Name=="CSteamControllerManager" || type.Name=="GamepadGlyph") && (il.Operand is string || member is MethodReference))
                            controls.WriteLine("{0}\t{1}\t{2}",type.FullName,method.Name,il.Operand.ToString().Replace("\n","\\n").Replace("\r","\\r"));
                    }
                }
            }
        }
    }
}
