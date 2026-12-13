using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Hidden message window that owns a global RegisterHotKey. The app has no
// always-visible main form while playing, so the hotkey is the fastest start.
sealed class HotkeyWindow : NativeWindow, IDisposable {
    const int WM_HOTKEY = 0x0312;
    const int Id = 0x4248;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public event EventHandler Pressed;
    bool registered;

    public bool Register(uint vk, uint modifiers) {
        if (registered) return true;
        if (Handle == IntPtr.Zero) CreateHandle(new CreateParams());
        registered = RegisterHotKey(Handle, Id, modifiers, vk);
        return registered;
    }

    public void Unregister() {
        if (!registered) return;
        try { UnregisterHotKey(Handle, Id); } catch { }
        registered = false;
    }

    protected override void WndProc(ref Message m) {
        if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == Id) {
            try { var handler = Pressed; if (handler != null) handler(this, EventArgs.Empty); } catch { }
            return;
        }
        base.WndProc(ref m);
    }

    public void Dispose() {
        Unregister();
        try { DestroyHandle(); } catch { }
    }
}
