using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Normalize a single implementation detail in the diagnostic AOT input copy.
// The dn2cpp string stores its UTF-16 data out of line, so the CLR string
// object-header offset used by the vendor implementation does not apply.
static class Dn2cppWwwReference {
    const string Name="UnityEngine.UnityWebRequestModule";
    const string Pinned="d4fb3b2f13dcc6fd201510be2223937b0739c48139c993240c156f1dad463ab8";

    static int Main(string[] args) {
        try {
            if(args.Length!=2)throw new ArgumentException("expected source DLL and new reference path");
            byte[] data=File.ReadAllBytes(args[0]);
            using(var sha=SHA256.Create()) {
                string hash=BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();
                if(hash!=Pinned)throw new InvalidDataException("Unrecognized UnityWebRequestModule input");
            }
            using(var m=ModuleDefinition.ReadModule(new MemoryStream(data))) {
                if(m.Assembly.Name.Name!=Name || m.Assembly.Name.HasPublicKey ||
                   (m.Attributes&ModuleAttributes.StrongNameSigned)!=0)
                    throw new InvalidDataException("Expected pinned unsigned UnityWebRequestModule");
                var target=m.GetType("UnityEngine.WWWTranscoder").Methods.Single(f=>f.Name=="SevenBitClean" &&
                    f.IsStatic && f.ReturnType.MetadataType==MetadataType.Boolean && f.Parameters.Count==2 &&
                    f.Parameters[0].ParameterType.MetadataType==MetadataType.String &&
                    f.Parameters[1].ParameterType.FullName=="System.Text.Encoding");
                var calls=target.Body.Instructions.Select(i=>i.Operand as MethodReference).Where(i=>i!=null).ToArray();
                var isEmpty=calls.Single(i=>i.DeclaringType.FullName=="System.String" && i.Name=="IsNullOrEmpty");
                var length=calls.First(i=>i.DeclaringType.FullName=="System.String" && i.Name=="get_Length");
                var pointerEncode=calls.Single(i=>i.DeclaringType.FullName=="System.Text.Encoding" && i.Name=="GetBytes");
                var encode=new MethodReference("GetBytes",m.TypeSystem.Int32,pointerEncode.DeclaringType){HasThis=true};
                foreach(var t in new TypeReference[]{m.TypeSystem.String,m.TypeSystem.Int32,m.TypeSystem.Int32,
                                                    new ArrayType(m.TypeSystem.Byte),m.TypeSystem.Int32})
                    encode.Parameters.Add(new ParameterDefinition(t));

                // Same length*2 destination and the same encoding and byte-range
                // checks. Use its standard string/array overload rather than a
                // pointer into a CLR-specific object and a stack allocation.
                target.Body=new MethodBody(target){InitLocals=true};
                var buffer=new VariableDefinition(new ArrayType(m.TypeSystem.Byte));
                var count=new VariableDefinition(m.TypeSystem.Int32);
                var index=new VariableDefinition(m.TypeSystem.Int32);
                foreach(var local in new[]{buffer,count,index})target.Body.Variables.Add(local);
                var il=target.Body.GetILProcessor();
                var alloc=il.Create(OpCodes.Ldarg_0);
                var check=il.Create(OpCodes.Ldloc,index);
                var loop=il.Create(OpCodes.Ldloc,buffer);
                var fail=il.Create(OpCodes.Ldc_I4_0);
                il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Call,isEmpty);
                il.Emit(OpCodes.Brfalse,alloc);
                il.Emit(OpCodes.Ldc_I4_1); il.Emit(OpCodes.Ret);
                il.Append(alloc); il.Emit(OpCodes.Callvirt,length); il.Emit(OpCodes.Ldc_I4_2);
                il.Emit(OpCodes.Mul); il.Emit(OpCodes.Newarr,m.TypeSystem.Byte); il.Emit(OpCodes.Stloc,buffer);
                il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldc_I4_0);
                il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Callvirt,length);
                il.Emit(OpCodes.Ldloc,buffer); il.Emit(OpCodes.Ldc_I4_0); il.Emit(OpCodes.Callvirt,encode);
                il.Emit(OpCodes.Stloc,count);
                il.Emit(OpCodes.Ldc_I4_0); il.Emit(OpCodes.Stloc,index); il.Emit(OpCodes.Br,check);
                il.Append(loop); il.Emit(OpCodes.Ldloc,index); il.Emit(OpCodes.Ldelem_U1); il.Emit(OpCodes.Ldc_I4,32);
                il.Emit(OpCodes.Blt,fail);
                il.Emit(OpCodes.Ldloc,buffer); il.Emit(OpCodes.Ldloc,index); il.Emit(OpCodes.Ldelem_U1); il.Emit(OpCodes.Ldc_I4,126);
                il.Emit(OpCodes.Bgt,fail);
                il.Emit(OpCodes.Ldloc,index); il.Emit(OpCodes.Ldc_I4_1); il.Emit(OpCodes.Add); il.Emit(OpCodes.Stloc,index);
                il.Append(check); il.Emit(OpCodes.Ldloc,count); il.Emit(OpCodes.Blt,loop);
                il.Emit(OpCodes.Ldc_I4_1); il.Emit(OpCodes.Ret); il.Append(fail); il.Emit(OpCodes.Ret);
                using(var output=new FileStream(args[1],FileMode.CreateNew,FileAccess.Write))
                    m.Write(output);
            }
            Console.WriteLine("dn2cpp Unity form reference: portable SevenBitClean string scan");
            return 0;
        }catch(Exception e) {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }
}
