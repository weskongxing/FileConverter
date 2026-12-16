using System;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using WinRT.Interop;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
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
    [DllImport("user32.dll")]static extern bool GetCursorPos(out System.Drawing.Point pt);
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")]static extern uint GetDpiForSystem();
    [DllImport("user32.dll")]static extern int GetSystemMetricsForDpi(int index,uint dpi);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern nint LoadImageW(nint module,string path,uint type,int width,int height,uint flags);
    readonly nint owned;
    Icon icon; readonly Hook hook;
    public bool Ready {get;}
    Window popup;
    void ShowMenu(Window owner,bool busy,Action open,Action history,Action cancel,Action exit)
    {
        if(popup==null){
            popup=new Window();
            var app=popup.AppWindow;
            app.IsShownInSwitchers=false;
            var presenter=(OverlappedPresenter)app.Presenter;
            presenter.SetBorderAndTitleBar(false,false);
            presenter.IsResizable=false;
            presenter.IsMaximizable=false;
            presenter.IsMinimizable=false;
            if(Microsoft.UI.Composition.SystemBackdrops.MicaController.IsSupported()){
                try{popup.SystemBackdrop=new MicaBackdrop();}
                catch(COMException){ /* Fall back to the theme surface. */ }
            }
            presenter.IsAlwaysOnTop=true;
            popup.Activated+=(_,e)=>{
                if(e.WindowActivationState==WindowActivationState.Deactivated)popup?.AppWindow.Hide();
            };
            app.Closing+=(_,e)=>{if(popup!=null){e.Cancel=true;app.Hide();}};
        }
        var menu=new StackPanel{Spacing=2,Padding=new Thickness(5),
            RequestedTheme=((FrameworkElement)owner.Content).ActualTheme};
        bool dark=menu.RequestedTheme==ElementTheme.Dark;
        byte tint=popup.SystemBackdrop==null?(byte)255:(byte)72;
        menu.Background=new SolidColorBrush(dark?Windows.UI.Color.FromArgb(tint,36,36,39):Windows.UI.Color.FromArgb(tint,250,250,252));
        void Item(string text,Action action){
            var button=new Button{Content=text,UseSystemFocusVisuals=false,FontSize=13,Height=30,CornerRadius=new CornerRadius(5),
                HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Left,
                Padding=new Thickness(11,0,11,0),Style=(Style)Application.Current.Resources["SubtleButtonStyle"]};
            button.Click+=(_,_)=>{popup.AppWindow.Hide();action();};
            menu.Children.Add(button);
        }
        Item(busy?App.L("显示转换进度","Show progress"):App.L("显示主窗口","Show window"),open);
        Item(App.L("历史任务","History"),history);
        if(busy)Item(App.L("取消全部…","Cancel all…"),cancel);
        menu.Children.Add(new Border{Height=1,Margin=new Thickness(6,3,6,3),
            Background=new SolidColorBrush(dark?Microsoft.UI.Colors.White:Microsoft.UI.Colors.Black),Opacity=.14});
        Item(App.L("退出","Exit"),exit);
        menu.KeyDown+=(_,e)=>{if(e.Key==Windows.System.VirtualKey.Escape)popup.AppWindow.Hide();};
        popup.Content=menu;
        GetCursorPos(out var pt);
        var area=DisplayArea.GetFromPoint(new PointInt32(pt.X,pt.Y),DisplayAreaFallback.Primary).WorkArea;
        var win=popup.AppWindow;
        win.Move(new PointInt32(area.X,area.Y));
        var handle=WindowNative.GetWindowHandle(popup);
        // OverlappedPresenter may restore WS_DLGFRAME when resizing is disabled.
        SetWindowLongW(handle,-16,(GetWindowLongW(handle,-16)&~0x00CC0000)|unchecked((int)0x80000000));
        SetWindowLongW(handle,-20,GetWindowLongW(handle,-20)&~0x20301);
        SetWindowPos(handle,0,0,0,0,0,0x37); // FRAMECHANGED, keep position, size, activation and Z-order
        double scale=GetDpiForWindow(handle)/96d;
        // Size to the actual rows, separator and symmetric panel padding.
        menu.Measure(new Windows.Foundation.Size(148,double.PositiveInfinity));
        int width=(int)Math.Ceiling(148*scale),height=(int)Math.Round(menu.DesiredSize.Height*scale);
        // Fractional DPI rounds each row separately once the popup has a XamlRoot.
        menu.Loaded+=(_,_)=>{
            if(popup?.Content!=menu)return;
            var last=(Button)menu.Children[menu.Children.Count-1];
            int actual=(int)Math.Round((last.ActualOffset.Y+last.ActualHeight+((Button)menu.Children[0]).ActualOffset.Y)*scale);
            if(actual>0 && actual!=height)Place(actual);
        };
        Place(height);
        void Place(int pixels)=>win.MoveAndResize(new RectInt32(Math.Clamp(pt.X-width/2,area.X,area.X+area.Width-width),
            Math.Clamp(pt.Y-pixels,area.Y,area.Y+area.Height-pixels),width,pixels));
        int round=2;
        DwmSetWindowAttribute(handle,33,ref round,4);
        int noBorder=-2,mode=dark?1:0;
        DwmSetWindowAttribute(handle,20,ref mode,4);
        DwmSetWindowAttribute(handle,34,ref noBorder,4);
        popup.Activate();
        SetForegroundWindow(handle);
    }
    [DllImport("user32.dll")]static extern int GetWindowLongW(nint hwnd,int index);
    [DllImport("user32.dll")]static extern int SetWindowLongW(nint hwnd,int index,int value);
    [DllImport("user32.dll")]static extern bool SetWindowPos(nint hwnd,nint after,int x,int y,int width,int height,uint flags);
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(nint h,int key,ref int value,int size);
    [DllImport("user32.dll")]static extern uint GetDpiForWindow(nint h);
    public Tray(Window window,Action open,Action tasks,Action cancel,Func<bool> running,Action exit)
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
            if(l==0x205)window.DispatcherQueue.TryEnqueue(()=>{
                try{ShowMenu(window,running(),open,tasks,cancel,exit);}
                catch(Exception ex){FileConverter.Diagnostics.Debug.Log(ex.Message);open();}
            });
            return 0;
        };
        Ready=SetWindowSubclass(h,hook,1,0)&&Shell_NotifyIconW(0,ref icon);
    }
    public void Notify(string message){icon.flags=16;icon.title="File Converter";icon.info=message;Shell_NotifyIconW(1,ref icon);}
    public void Dispose(){var closing=popup;popup=null;closing?.Close();Shell_NotifyIconW(2,ref icon);RemoveWindowSubclass(icon.hwnd,hook,1);if(owned!=0)DestroyIcon(owned);}
}
