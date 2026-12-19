using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public struct Metadata {
    public uint Id;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst=3)] public byte[] Tag;
    public string Name;
}
public static class Fixture {
    public static int Main() {
        var ab=new byte[]{1,2,3};
        var a=new Metadata{Id=8,Tag=ab,Name=new string('a',1)};
        var b=new Metadata{Id=8,Tag=ab,Name=new string('a',1)};
        var c=new Metadata{Id=8,Tag=new byte[]{1,2,3},Name="a"};
        var d=new Metadata{Id=9,Tag=ab,Name="a"};
        var zero=new Metadata{Id=8,Name="a"};
        var list=new List<Metadata>{a};
        var array=new[]{a};
        IList<Metadata> iface=array;
        if(list.IndexOf(b)!=0 || list.IndexOf(c)!=-1 || list.IndexOf(d)!=-1) return 1;
        if(Array.IndexOf(array,b)!=0 || Array.IndexOf(array,c)!=-1 || Array.IndexOf(array,d)!=-1) return 2;
        if(iface.IndexOf(b)!=0 || iface.IndexOf(c)!=-1 || iface.IndexOf(d)!=-1) return 3;
        if(Array.IndexOf(new[]{zero},zero)!=0 || Array.IndexOf(array,zero)!=-1) return 4;
        if(!a.Equals(b) || a.Equals(c) || a.GetHashCode()!=b.GetHashCode()) return 5;
        Console.WriteLine("managed ByValArray structural equality: shared/null array reference, distinct equal bytes, string fields");
        return 0;
    }
}
