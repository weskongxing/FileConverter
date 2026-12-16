Add-Type 'using System;
using System.Runtime.InteropServices;
public class TrayProbe {
    [StructLayout(LayoutKind.Sequential)]
    struct Identifier { public int size; public IntPtr hwnd; public uint id; public Guid guid; }
    [StructLayout(LayoutKind.Sequential)]
    struct Rect { public int left,top,right,bottom; }
    [DllImport("shell32.dll")] static extern int Shell_NotifyIconGetRect(ref Identifier key,out Rect area);
    public static bool Present(IntPtr hwnd) {
        var key=new Identifier { size=Marshal.SizeOf(typeof(Identifier)),hwnd=hwnd,id=1 };
        Rect rect;
        return Shell_NotifyIconGetRect(ref key,out rect)>=0;
    }
}'
