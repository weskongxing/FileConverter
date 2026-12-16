using System;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using WinRT.Interop;
namespace Fluent;
sealed class Tray: IDisposable
{
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Icon
    {
        public uint size;public nint hwnd;public uint id,flags,message;public nint image;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string tip;
        public uint state,mask;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string info;
        public uint timeout;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)]public string title;
        public uint infoFlags;public Guid guid;public nint balloon;
    }
    delegate nint Hook(nint h,uint msg,nint w,nint l,nuint id,nuint data);
    [DllImport("shell32.dll")]static extern bool Shell_NotifyIconW(uint op,ref Icon i);
    [DllImport("comctl32.dll")]static extern bool SetWindowSubclass(nint h,Hook cb,nuint id,nuint data);
    [DllImport("comctl32.dll")]static extern bool RemoveWindowSubclass(nint h,Hook cb,nuint id);
    [DllImport("comctl32.dll")]static extern nint DefSubclassProc(nint h,uint m,nint w,nint l);
    [DllImport("user32.dll")]static extern uint RegisterWindowMessageW([MarshalAs(UnmanagedType.LPWStr)]string name);
    [DllImport("user32.dll")]static extern bool DestroyIcon(nint icon);
    [DllImport("user32.dll")]static extern nint LoadIconW(nint h,int id);
    [DllImport("user32.dll")]static extern nint CreatePopupMenu();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool AppendMenuW(nint menu,uint flags,nuint id,string text);
    [DllImport("user32.dll")]static extern bool GetCursorPos(out System.Drawing.Point pt);
    [DllImport("user32.dll")]static extern int TrackPopupMenu(nint menu,uint flags,int x,int y,int reserved,nint h,nint rect);
    [DllImport("user32.dll")]static extern bool DestroyMenu(nint menu);
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")]static extern uint GetDpiForSystem();
    [DllImport("user32.dll")]static extern int GetSystemMetricsForDpi(int index,uint dpi);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern nint LoadImageW(nint module,string path,uint type,int width,int height,uint flags);
    readonly nint owned;
    Icon icon; readonly Hook hook;
    public bool Ready {get;}
    public Tray(Window window,Action open,Action tasks,Action cancel,Func<bool> running)
    {
        var h=WindowNative.GetWindowHandle(window);
        var dpi=GetDpiForSystem();
        owned=LoadImageW(0,System.IO.Path.Combine(AppContext.BaseDirectory,"App.ico"),1,
            GetSystemMetricsForDpi(49,dpi),GetSystemMetricsForDpi(50,dpi),0x10);
        var restart=RegisterWindowMessageW("TaskbarCreated");
        icon=new(){size=(uint)Marshal.SizeOf<Icon>(),hwnd=h,id=1,flags=7,message=0x8041,image=owned!=0?owned:LoadIconW(0,32512),tip="File Converter"};
        hook=(hw,m,w,l,id,d)=>{
            if(m==restart && restart!=0){icon.flags=7;Shell_NotifyIconW(0,ref icon);}
            if(m!=icon.message)return DefSubclassProc(hw,m,w,l);
            if(l==0x202)window.DispatcherQueue.TryEnqueue(()=>open());
            if(l==0x205){
                var menu=CreatePopupMenu();
                var busy=running();
                AppendMenuW(menu,0,1,busy?App.L("显示转换进度","Show progress"):App.L("显示窗口","Show window"));
                AppendMenuW(menu,0,2,App.L("历史任务","History"));
                if(busy)AppendMenuW(menu,0,3,App.L("取消全部…","Cancel all…"));
                GetCursorPos(out var pt);SetForegroundWindow(hw);
                int n=TrackPopupMenu(menu,0x102,pt.X,pt.Y,0,hw,0);
                DestroyMenu(menu);
                if(n!=0)window.DispatcherQueue.TryEnqueue(()=>{if(n==1)open();else if(n==2)tasks();else if(running())cancel();});
            }
            return 0;
        };
        Ready=SetWindowSubclass(h,hook,1,0)&&Shell_NotifyIconW(0,ref icon);
    }
    public void Notify(string message){icon.flags=16;icon.title="File Converter";icon.info=message;Shell_NotifyIconW(1,ref icon);}
    public void Dispose(){Shell_NotifyIconW(2,ref icon);RemoveWindowSubclass(icon.hwnd,hook,1);if(owned!=0)DestroyIcon(owned);}
}
