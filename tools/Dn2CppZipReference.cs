using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Only prepare a disposable dn2cpp reference. The shipped Mono DLL and the
// user's PC install must remain unchanged.
static class Dn2CppZipReference {
    const string Name = "ICSharpCode.SharpZipLib";
    const string InputSha = "c3e0222dc47aecf228fd1b61ca69e494f2a1e0e24d6e2a437ea9430fab6a79e8";

    static int Main(string[] args) {
        if(args.Length!=2) {
            Console.Error.WriteLine("usage: Dn2CppZipReference ORIGINAL_DLL NEW_REFERENCE_DLL");
            return 2;
        }
        try {
            byte[] data=File.ReadAllBytes(args[0]);
            using(var sha=SHA256.Create()) {
                string hash=BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();
                if(hash!=InputSha) throw new InvalidDataException("Unrecognized SharpZipLib input; review the initializer for this game revision");
            }
            using(var module=ModuleDefinition.ReadModule(new MemoryStream(data))) {
                if(module.Assembly.Name.Name!=Name || module.Assembly.Name.HasPublicKey ||
                   (module.Attributes&ModuleAttributes.StrongNameSigned)!=0)
                    throw new InvalidDataException("Expected the pinned unsigned SharpZipLib reference");
                var type=module.GetType(Name+".Zip.ZipConstants");
                var field=type.Fields.Single(f=>f.Name=="defaultCodePage" && f.IsStatic &&
                                             f.FieldType.MetadataType==MetadataType.Int32);
                var initializer=type.Methods.Single(m=>m.IsConstructor && m.IsStatic);
                // The pinned body only initializes defaultCodePage. The scenario path
                // already sets UTF-8 before parsing, so use that initial value rather
                // than querying an ambient Windows DOS codepage we never use here.
                initializer.Body=new MethodBody(initializer);
                var il=initializer.Body.GetILProcessor();
                il.Emit(OpCodes.Ldc_I4,65001);
                il.Emit(OpCodes.Stsfld,field);
                il.Emit(OpCodes.Ret);
                using(var output=new FileStream(args[1],FileMode.CreateNew,FileAccess.Write))
                    module.Write(output);
            }
            Console.WriteLine("dn2cpp SharpZipLib reference: initial scenario name encoding UTF-8 (65001)");
            return 0;
        }catch(Exception e) {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }
}
