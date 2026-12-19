using System.Runtime.InteropServices;

public static class UgcLayoutFixture {
    [StructLayout(LayoutKind.Sequential)]
    struct Stamp { public ulong Value; }
    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    struct Result {
        public Stamp stamp;
        [MarshalAs(UnmanagedType.I1)] public bool signedFlag;
        [MarshalAs(UnmanagedType.U1)] public bool unsignedFlag;
        public bool normalFlag;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 129)] public byte[] bytes;
        public uint tail;
    }
    [DllImport("ugc_fixture", EntryPoint = "cc_ugc_test_out")]
    static extern int Write(out Result output);
    [DllImport("ugc_fixture", EntryPoint = "cc_ugc_test_ref")]
    static extern int Transform(ref Result value);
    public static int Main() {
        Result value;
        if (Write(out value) != 0) return 1;
        if (!value.signedFlag || !value.unsignedFlag || !value.normalFlag) return 2;
        if (value.stamp.Value != 0x8877665544332211UL || value.tail != 0xBAAD5678U) return 3;
        if (value.bytes.Length != 129 || value.bytes[0] != 33 || value.bytes[128] != 241) return 4;
        if (Transform(ref value) != 0) return 5;
        if (value.signedFlag || value.unsignedFlag || value.normalFlag) return 6;
        if (value.bytes.Length != 129 || value.bytes[0] != 79 || value.bytes[128] != 241 || value.tail != 0xABCD9876U) return 7;
        return 0;
    }
}
