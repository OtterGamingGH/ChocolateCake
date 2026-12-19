using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
static class WwwFixture {
    static void Main(string[] args) {
        string source=Path.GetFullPath(args[0]);
        // Keep the two versions in separate processes to avoid assembly identity
        // sharing. Resolve any Unity dependencies beside the original DLL.
        AssemblyLoadContext.Default.Resolving+=(context,name)=>{
            string file=Path.Combine(args[1],name.Name+".dll");
            return File.Exists(file)?context.LoadFromAssemblyPath(Path.GetFullPath(file)):null;
        };
        Type type=AssemblyLoadContext.Default.LoadFromAssemblyPath(source).GetType("UnityEngine.WWWTranscoder",true);
        MethodInfo test=type.GetMethod("SevenBitClean",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static,
                                       null,new[]{typeof(string),typeof(Encoding)},null);
        if(test==null)throw new Exception("missing string+Encoding method");
        foreach(Encoding enc in new Encoding[]{Encoding.UTF8,Encoding.Unicode,Encoding.ASCII,null})
            foreach(string text in new[]{null,""," ~","\u001f ","\r\n","\u007f","é","界","🙂","xx界","A\0B"}) {
                try {Console.WriteLine(test.Invoke(null,new object[]{text,enc}));}
                catch(TargetInvocationException ex){Console.WriteLine(ex.InnerException.GetType().FullName);}
            }
    }
}
