using System;
using System.Runtime.InteropServices;
sealed class Owned : SafeHandle {
    readonly int id;
    public static int A, B, C;
    public Owned(int value) : base(IntPtr.Zero, true) {
        id=value; SetHandle(new IntPtr(value));
    }
    public override bool IsInvalid { get { return handle==IntPtr.Zero; } }
    protected override bool ReleaseHandle() {
        if(id==10) {
            ++A;
#if !MONO_REFERENCE
            Marshal.SetLastPInvokeError(923);
#endif
        }
        if(id==20) ++B;
        if(id==30) ++C;
        return true;
    }
}
class Entry {
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate int CloseWhileBorrowed();
    [DllImport("safeprobe", EntryPoint="borrow_pair", SetLastError=true)]
    static extern int BorrowPair(SafeHandle a, Owned b, CloseWhileBorrowed callback);
    [DllImport("safeprobe", EntryPoint="assert_pair")]
    static extern int AssertPair(Owned a, Owned b);
    [DllImport("safeprobe_missing_cc_test_404", EntryPoint="missing")]
    static extern int Missing(Owned value);
    static Owned current;
    static int CloseBoth(){ current.Dispose(); return Owned.A; }
    static int Main(){
        current=new Owned(10);
        if(BorrowPair(current,current,CloseBoth)!=99 || Owned.A!=1) return 1;
#if !MONO_REFERENCE
        if(Marshal.GetLastPInvokeError()!=177) return 8;
#endif
        var a=new Owned(20);
        try { AssertPair(a,null); return 2; }
        catch(ArgumentNullException) {}
        if(Owned.B!=0) return 3;
        var closed=new Owned(30); closed.Dispose();
        try { AssertPair(a,closed); return 4; }
        catch(ObjectDisposedException) {}
        if(Owned.C!=1 || Owned.B!=0) return 5;
        try { Missing(a); return 6; }
        catch(DllNotFoundException) {}
        a.Dispose();
        if(Owned.B!=1) return 7;
        return 0;
    }
}
