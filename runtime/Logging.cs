using UnityEngine;
namespace ChocolateCake {
    public static class Logging {
        [Bind(typeof(Debug),"Internal_Log","UnityEngine.DebugLogHandler")]
        public static void Write(LogType level,LogOption options,string message,UnityEngine.Object context) {
            Platform.Status(level+"   "+message);
        }
    }
}
