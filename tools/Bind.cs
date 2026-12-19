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
        // Pure carousel transitions only. The original OpenLink and Awake
        // are deliberately not referenced: they perform desktop link/analytics setup.
        var calls=bridge.GetType("ChocolateCake.PromoTransitions");
        if(calls!=null){
            const string game="Assembly-CSharp.dll";
            ModuleDefinition module;
            if(!modules.TryGetValue(game,out module))modules[game]=module=ModuleDefinition.ReadModule(Path.Combine(a[1],game),options);
            var controller=module.GetType("UIPromoRotation");
            foreach(string name in new[]{"Select","Previous","Next"}){
                string[] arguments=name=="Select"?new[]{"System.Int32"}:new string[0];
                var target=controller.Methods.Single(m=>m.Name==name&&!m.IsStatic&&m.IsPrivate&&
                    m.ReturnType.FullName=="System.Void"&&arguments.SequenceEqual(m.Parameters.Select(p=>p.ParameterType.FullName)));
                target.IsPublic=true;
                var call=calls.Methods.Single(m=>m.Name==name&&m.IsStatic&&m.ReturnType.FullName=="System.Void"&&
                    new[]{"UIPromoRotation"}.Concat(arguments).SequenceEqual(m.Parameters.Select(p=>p.ParameterType.FullName)));
                call.Body=new MethodBody(call);
                var il=call.Body.GetILProcessor();
                foreach(var p in call.Parameters)il.Emit(OpCodes.Ldarg,p);
                il.Emit(OpCodes.Call,bridge.ImportReference(target));
                il.Emit(OpCodes.Ret);
                Console.WriteLine("Original promo transition: "+target.FullName);
            }
            string staged=a[0]+".bind";
            bridge.Write(staged);
            bridge.Dispose();
            File.Copy(staged,a[0],true);
            File.Delete(staged);
        }
        foreach(var entry in modules)entry.Value.Write(Path.Combine(a[2],entry.Key));
    }
}
