// DoubaoVoice — hold a single key anywhere to dictate into Doubao's input box
// ("click or hold Space to talk"). ArrowRight by default; change VK_HOT to rebind.
using System;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.IO;

static class P
{
    // ---------- configuration ----------
    const int VK_HOT = 0xAC;      // VK_BROWSER_HOME. F9 = 0x78, F10 = 0x79, ScrollLock = 0x91 ...
    const byte VK_SPACE = 0x20;
    const int WM_HOTKEY = 0x0312;
    const int ARM_DELAY = 280;    // ms to let the window take focus before "holding Space"

    // ---------- locate Doubao ----------
    static string AppDir
    {
        get
        {
            try { return Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName); }
            catch { return Environment.CurrentDirectory; }
        }
    }

    static string LogPath { get { return Path.Combine(AppDir, "dbv_exe.log"); } }

    static string FindExe()
    {
        // 1) already running: use the real image path of any DoubaoWork process
        try
        {
            foreach (var p in Process.GetProcessesByName("DoubaoWork"))
            {
                try
                {
                    string f = p.MainModule.FileName;
                    if (!string.IsNullOrEmpty(f) && File.Exists(f)) return f;
                }
                catch { }
            }
        }
        catch { }

        // 2) common install locations
        string[] cands = new string[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"DoubaoWork\Application\app\DoubaoWork.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"DoubaoWork\Application\app\DoubaoWork.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"DoubaoWork\Application\app\DoubaoWork.exe"),
        };
        foreach (var c in cands) if (File.Exists(c)) return c;

        // 3) registry uninstall entries
        try
        {
            foreach (var root in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine })
            {
                using (var k = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall"))
                {
                    if (k == null) continue;
                    foreach (var name in k.GetSubKeyNames())
                    {
                        using (var sk = k.OpenSubKey(name))
                        {
                            if (sk == null) continue;
                            object dn = sk.GetValue("DisplayName");
                            if (dn == null || dn.ToString().IndexOf("Doubao", StringComparison.OrdinalIgnoreCase) < 0) continue;
                            object loc = sk.GetValue("InstallLocation");
                            if (loc == null) continue;
                            string guess = Path.Combine(loc.ToString(), @"Application\app\DoubaoWork.exe");
                            if (File.Exists(guess)) return guess;
                            if (File.Exists(Path.Combine(loc.ToString(), "DoubaoWork.exe"))) return Path.Combine(loc.ToString(), "DoubaoWork.exe");
                        }
                    }
                }
            }
        }
        catch { }
        return null;
    }

    // ---------- win32 ----------
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int x; public int y; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public POINT pt; }

    delegate bool EnumProc2(IntPtr h, IntPtr l);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] static extern int PeekMessageW(out MSG m, IntPtr h, uint lo, uint hi, uint rm);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool f);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll")] static extern void Sleep(uint ms);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte sc, uint f, UIntPtr e);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc2 cb, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr ShellExecuteW(IntPtr h, string op, string file, string prm, string dir, int show);

    // window titles end with these
    static readonly string TAG1 = "\u8C46\u5305\u5DE5\u4F5C";   // 豆包工作
    static readonly string TAG2 = "\u8C46\u5305";               // 豆包

    static IntPtr sFound = IntPtr.Zero;
    static EnumProc2 sCb;
    static volatile bool gHot = false;

    static void L(string s) { try { File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss") + " " + s + "\r\n"); } catch { } }

    static bool Pick(IntPtr h, IntPtr l)
    {
        if (!IsWindowVisible(h)) return true;
        var sb = new StringBuilder(512);
        GetWindowTextW(h, sb, 512);
        string t = sb.ToString();
        if (t.Length > 6 && (t.EndsWith(TAG1) || t.EndsWith(TAG2))) { sFound = h; return false; }
        return true;
    }

    static IntPtr FindDb()
    {
        sFound = IntPtr.Zero;
        sCb = Pick;
        EnumWindows(sCb, IntPtr.Zero);
        return sFound;
    }

    static void Fg(IntPtr h)
    {
        if (IsIconic(h)) ShowWindow(h, 9);
        uint pid; uint cur = GetCurrentThreadId();
        uint fg = GetWindowThreadProcessId(GetForegroundWindow(), out pid);
        AttachThreadInput(cur, fg, true);
        SetForegroundWindow(h);
        AttachThreadInput(cur, fg, false);
    }

    // st: 0 idle, 1 armed (waiting for focus), 2 talking
    static int st = 0;
    static uint t0 = 0;

    static void Main()
    {
        IntPtr h = CreateWindowExW(0, "STATIC", "dbvhk", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        bool ok = RegisterHotKey(h, 1, 0, VK_HOT);
        L("start reg=" + ok + " log=" + LogPath);
        if (!ok) { L("hotkey is taken by another program; exit"); return; }

        MSG m;
        while (true)
        {
            while (PeekMessageW(out m, IntPtr.Zero, 0, 0, 1) != 0)
            {
                if (m.message == WM_HOTKEY) gHot = true;
            }

            if (st == 0 && gHot)
            {
                gHot = false;
                IntPtr db = FindDb();
                if (db == IntPtr.Zero)
                {
                    string exe = FindExe();
                    L("exe=" + (exe ?? "not found"));
                    if (exe != null)
                    {
                        ShellExecuteW(IntPtr.Zero, "open", exe, null, null, 1);
                        Sleep(5500);
                        db = FindDb();
                    }
                }
                if (db == IntPtr.Zero) { L("no window"); }
                else
                {
                    Fg(db);
                    st = 1;
                    t0 = (uint)Environment.TickCount + ARM_DELAY;
                    L("arm");
                }
            }
            else if (st == 1)
            {
                if ((GetAsyncKeyState(VK_HOT) & 0x8000) == 0) { st = 0; L("early release"); }
                else if ((uint)Environment.TickCount >= t0)
                {
                    keybd_event(VK_SPACE, 0, 0, UIntPtr.Zero);
                    st = 2;
                    L("talk start");
                }
            }
            else if (st == 2)
            {
                if ((GetAsyncKeyState(VK_HOT) & 0x8000) == 0)
                {
                    keybd_event(VK_SPACE, 0, 2, UIntPtr.Zero);
                    st = 0;
                    L("talk end");
                }
            }
            Sleep(8);
        }
    }
}

