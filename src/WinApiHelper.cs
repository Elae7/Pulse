using System;
using System.Runtime.InteropServices;
namespace Pulse {
internal static partial class WinApiHelper {
 [DllImport("psapi.dll")] internal static extern bool EmptyWorkingSet(IntPtr process);
 [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
 [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd,int id);
}
}
