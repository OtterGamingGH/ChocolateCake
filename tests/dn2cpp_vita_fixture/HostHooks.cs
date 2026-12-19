using System.Runtime.CompilerServices;
namespace ChocolateCake {
    static class Platform {
        [MethodImpl(MethodImplOptions.InternalCall)] internal static extern int Buttons();
        [MethodImpl(MethodImplOptions.InternalCall)] internal static extern float Stick(int axis);
        public static int Main() {
            if(Buttons()!=0x25)return 1;
            return Stick(0)==0.5f && Stick(2)==-0.25f?0:2;
        }
    }
}
