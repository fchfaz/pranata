using System;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Threading;
using Pranata.Core;

namespace Pranata;

/// <summary>Raises an action on a double-click on empty desktop space.</summary>
sealed class DesktopClicks : IDisposable
{
    readonly Native.HookProc proc; // held so the delegate is not collected while hooked
    readonly IntPtr hook;
    readonly DoubleClick clicks = new();
    readonly Action action;
    readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;

    public bool Installed => hook != IntPtr.Zero;

    public DesktopClicks(Action action)
    {
        this.action = action;
        proc = OnMouse;
        hook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, proc, Native.GetModuleHandle(null), 0);
    }

    IntPtr OnMouse(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0 && w == (IntPtr)Native.WM_LBUTTONDOWN)
        {
            var m = Marshal.PtrToStructure<Native.MSLLHOOKSTRUCT>(l);
            var desktop = Native.IsDesktop(m.pt);
            // Windows drops slow hooks, so the icon test runs after this returns.
            dispatcher.BeginInvoke(() => Press(m, desktop));
        }
        return Native.CallNextHookEx(hook, code, w, l);
    }

    void Press(Native.MSLLHOOKSTRUCT m, bool desktop)
    {
        if (!desktop || OnIcon(m.pt)) { clicks.Reset(); return; }
        if (clicks.Press(m.time, m.pt.x, m.pt.y, Native.GetDoubleClickTime(),
            Native.GetSystemMetrics(Native.SM_CXDOUBLECLK), Native.GetSystemMetrics(Native.SM_CYDOUBLECLK)))
            action();
    }

    // Double-clicking an icon must only open it.
    static bool OnIcon(Native.POINT p)
    {
        try
        {
            var e = AutomationElement.FromPoint(new System.Windows.Point(p.x, p.y));
            for (var i = 0; e is not null && i < 2; i++, e = TreeWalker.ControlViewWalker.GetParent(e))
                if (e.Current.ControlType == ControlType.ListItem) return true;
            return false;
        }
        catch (Exception e) when (e is ElementNotAvailableException or COMException or InvalidOperationException or TimeoutException)
        {
            return true; // when unsure, do nothing
        }
    }

    public void Dispose() { if (Installed) Native.UnhookWindowsHookEx(hook); }
}
