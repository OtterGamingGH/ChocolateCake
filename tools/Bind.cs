using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;

class Bind {
    // Rewrite only named, signature-matched imports in staged copies of the vendor DLLs.
    static void Main(string[] a) {
        var resolver=new DefaultAssemblyResolver(); resolver.AddSearchDirectory(a[1]);
        var options=new ReaderParameters {AssemblyResolver=resolver};
        var bridge=ModuleDefinition.ReadModule(a[0],options);
        var modules=new Dictionary<string,ModuleDefinition>();
        foreach(var hook in bridge.Types.SelectMany(t=>t.Methods)) {
            var attr=hook.CustomAttributes.SingleOrDefault(x=>x.AttributeType.FullName=="ChocolateCake.BindAttribute");
            if(attr==null) continue;
            var type=(TypeReference)attr.ConstructorArguments[0].Value;
            string file=type.Scope.Name+".dll";
            if(!modules.ContainsKey(file)) modules[file]=ModuleDefinition.ReadModule(Path.Combine(a[1],file),options);
            var module=modules[file];
            string name=(string)attr.ConstructorArguments[1].Value;
            var target=module.GetType(attr.ConstructorArguments.Count==3 ? (string)attr.ConstructorArguments[2].Value : type.FullName).Methods.Single(m=>{
                var args=m.Parameters.Select(p=>p.ParameterType.FullName);
                if(!m.IsStatic) args=new[]{type.FullName}.Concat(args);
                return m.Name==name && m.GenericParameters.Count==hook.GenericParameters.Count && m.ReturnType.FullName==hook.ReturnType.FullName &&
                    args.SequenceEqual(hook.Parameters.Select(p=>p.ParameterType.FullName));
            });
            target.ImplAttributes=MethodImplAttributes.IL|MethodImplAttributes.Managed;
            target.Body=new MethodBody(target);
            var il=target.Body.GetILProcessor();
            if(!target.IsStatic)il.Emit(OpCodes.Ldarg_0);
            foreach(var p in target.Parameters)il.Emit(OpCodes.Ldarg,p);
            MethodReference call=module.ImportReference(hook);
            if(target.HasGenericParameters) {
                var generic=new GenericInstanceMethod(call);
                foreach(var parameter in target.GenericParameters) generic.GenericArguments.Add(parameter);
                call=generic;
            }
            il.Emit(OpCodes.Call,call);
            il.Emit(OpCodes.Ret);
            Console.WriteLine(target.FullName);
        }
        foreach(var entry in modules)entry.Value.Write(Path.Combine(a[2],entry.Key));
    }
}
