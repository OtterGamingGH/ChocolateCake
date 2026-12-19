using System;
using System.Runtime.InteropServices;
public static class Fixture {
    [DllImport("boolsample", EntryPoint="overwrite_bool32")]
    static extern void Default(out bool value);
    [DllImport("boolsample", EntryPoint="invert_bool8")]
    static extern void Explicit([MarshalAs(UnmanagedType.U1)] ref bool value);
    [DllImport("boolsample", EntryPoint="set_signed_bool8")]
    static extern void Signed([MarshalAs(UnmanagedType.I1)] out bool value);
    public static int Main(){
        bool result;
        Default(out result);
        if (!result) return 1;
        Explicit(ref result);
        if (result) return 2;
        Signed(out result);
        return result?0:3;
    }
}
