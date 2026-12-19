using System.Runtime.InteropServices;
static class Negative {
    [StructLayout(LayoutKind.Sequential)]
    struct Unsupported { [MarshalAs(UnmanagedType.I2)] public bool flag; }
    [StructLayout(LayoutKind.Explicit)]
    struct Explicit { [FieldOffset(8), MarshalAs(UnmanagedType.I1)] public bool flag; }
    [DllImport("not_required", EntryPoint = "unsupported")]
    static extern void BadWidth(out Unsupported val);
    [DllImport("not_required", EntryPoint = "explicit_layout")]
    static extern void ExplicitLayout(out Explicit val);
    public static void CheckWidth() { Unsupported a; BadWidth(out a); }
    public static void CheckLayout() { Explicit b; ExplicitLayout(out b); }
    public static void Main() { CheckWidth(); CheckLayout(); }
}
