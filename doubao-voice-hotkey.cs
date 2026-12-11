// DoubaoVoice v7
// Press the keyboard / remote Voice key (HID Consumer usage 0x0CF) anywhere,
// and dictate straight into Doubao's input box.
//
// v7 changes:
//   - locate Doubao's main window by PROCESS (DoubaoWork) + size, not by window title
//     (title may be empty, short, or transient -> old build reported "no window")
//   - only launch Doubao when no DoubaoWork process exists; wait for the window
//     by polling instead of a blind 5.5 s sleep
//   - DPI aware, so window rect and cursor coordinates use real pixels
using System;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.IO;
using System.Collections.Generic;

static class P
{
    const string VERSION = "v7";

    // ---------- configuration ----------
    const int VOICE_USAGE = 0x0CF;   // HID Consumer Page "Voice Command"
    const byte VK_SPACE = 0x20;
    const int ARM_DELAY = 280;       // ms for the window to take focus before "holding Space"
    const int MAX_TALK_MS = 90000;   // safety: auto-release if no release report arrives
    const int LAUNCH_WAIT_MS = 12000;

    const int WM_INPUT = 0x00FF;
    const uint RID_INPUT = 0x10000003;
    const uint RIDEV_INPUTSINK = 0x00000100;
    const int GWLP_WNDPROC = -4;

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
        try
        {
            foreach (var p in Process.GetProcessesByName("DoubaoWork"))
            {
                try
                {
                    string f = p.MainModule.FileName;
                    if (!string.IsNullOrEmpty(f) && File.Exists(f)) return f;
                } catch { }
            }
        } catch { }

        string[] cands = new string[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"DoubaoWork\Application\app\DoubaoWork.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"DoubaoWork\Application\app\DoubaoWork.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"DoubaoWork\Application\app\DoubaoWork.exe"),
        };
        foreach (var c in cands) if (File.Exists(c)) return c;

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
                            string a = Path.Combine(loc.ToString(), @"Application\app\DoubaoWork.exe");
                            if (File.Exists(a)) return a;
                            string b = Path.Combine(loc.ToString(), "DoubaoWork.exe");
                            if (File.Exists(b)) return b;
                        }
                    }
                }
            }
        } catch { }
        return null;
    }

    static bool AnyProcess()
    {
        try { return Process.GetProcessesByName("DoubaoWork").Length > 0; }
        catch { return false; }
    }

    // ---------- win32 ----------
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int x; public int y; }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    const uint MOUSEEVENTF_LEFTUP = 0x0004;
    [StructLayout(LayoutKind.Sequential)]
    struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public POINT pt; }
    [StructLayout(LayoutKind.Sequential)]
    struct RAWINPUTDEVICE { public ushort usUsagePage; public ushort usUsage; public uint dwFlags; public IntPtr hwndTarget; }
    [StructLayout(LayoutKind.Sequential)]
    struct RAWINPUTHEADER { public uint dwType; public uint dwSize; public IntPtr hDevice; public IntPtr wParam; }

    delegate IntPtr WndProcD(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h,
        IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32.dll", SetLastError = true, EntryPoint = "SetWindowLongPtrW")]
    static extern IntPtr SetWindowLongPtrW(IntPtr hWnd, int idx, IntPtr val);
    [DllImport("user32.dll")] static extern IntPtr DefWindowProcW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, uint num, uint size);
    [DllImport("user32.dll")]
    static extern uint GetRawInputData(IntPtr hRawInput, uint cmd, IntPtr pData, ref uint pcbSize, uint cbHeader);
    [DllImport("user32.dll")] static extern int GetMessageW(out MSG m, IntPtr h, uint lo, uint hi);
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG m);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessageW(ref MSG m);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool f);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll")] static extern void Sleep(uint ms);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte sc, uint f, UIntPtr e);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc2 cb, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr ShellExecuteW(IntPtr h, string op, string file, string prm, string dir, int show);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    delegate bool EnumProc2(IntPtr h, IntPtr l);

    static readonly string TAG2 = "\u8C46\u5305";   // 豆包（仅标题兜底时用）

    static IntPtr sBest = IntPtr.Zero;
    static long sBestArea = 0;
    static bool sAllowTitleFallback = false;
    static EnumProc2 sCb;
    static WndProcD sWnd;
    static IntPtr sCached = IntPtr.Zero;

    static void L(string s) { try { File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + "\r\n"); } catch { } }

    static bool Pick(IntPtr h, IntPtr l)
    {
        if (!IsWindowVisible(h)) return true;
        RECT r;
        if (!GetWindowRect(h, out r)) return true;
        int w = r.Right - r.Left, hh = r.Bottom - r.Top;
        if (w < 600 || hh < 400) return true;          // skip float ball / tray popups

        uint pid;
        GetWindowThreadProcessId(h, out pid);

        var cls = new StringBuilder(256);
        GetClassNameW(h, cls, 256);
        bool chrome = cls.ToString().Trim().Equals("Chrome_WidgetWin_1", StringComparison.OrdinalIgnoreCase);

        bool match;
        string title = "";
        if (sAllowTitleFallback)
        {
            var sb = new StringBuilder(512);
            GetWindowTextW(h, sb, 512);
            title = sb.ToString();
            match = title.Length > 0 && title.IndexOf(TAG2, StringComparison.Ordinal) >= 0;
        }
        else
        {
            match = chrome && IsDoubaoPid(pid);
        }

        if (!match) return true;

        long area = (long)w * hh;
        if (area > sBestArea) { sBestArea = area; sBest = h; }
        return true;
    }

    static HashSet<uint> sPids = new HashSet<uint>();
    static bool IsDoubaoPid(uint pid)
    {
        return sPids.Contains(pid);
    }

    static void RefreshPids()
    {
        sPids.Clear();
        try { foreach (var p in Process.GetProcessesByName("DoubaoWork")) sPids.Add((uint)p.Id); } catch { }
    }

    static IntPtr FindDbByProcess()
    {
        RefreshPids();
        if (sPids.Count == 0) return IntPtr.Zero;
        sBest = IntPtr.Zero; sBestArea = 0; sAllowTitleFallback = false; sCb = Pick;
        EnumWindows(sCb, IntPtr.Zero);
        return sBest;
    }

    static IntPtr FindDbByTitle()
    {
        sBest = IntPtr.Zero; sBestArea = 0; sAllowTitleFallback = true; sCb = Pick;
        EnumWindows(sCb, IntPtr.Zero);
        return sBest;
    }

    static bool Ok(IntPtr h)
    {
        if (h == IntPtr.Zero || !IsWindow(h) || !IsWindowVisible(h)) return false;
        RECT r;
        if (!GetWindowRect(h, out r)) return false;
        return (r.Right - r.Left) >= 600 && (r.Bottom - r.Top) >= 400;
    }

    static IntPtr FindDb()
    {
        if (Ok(sCached)) return sCached;
        IntPtr h = FindDbByProcess();
        if (h == IntPtr.Zero) h = FindDbByTitle();   // very old builds / renamed exe
        sCached = h;
        return h;
    }

    static void Fg(IntPtr h)
    {
        if (IsIconic(h)) ShowWindow(h, 9);
        uint pid; uint cur = GetCurrentThreadId();
        uint fg = GetWindowThreadProcessId(GetForegroundWindow(), out pid);
        AttachThreadInput(cur, fg, true);
        SetForegroundWindow(h);
        AttachThreadInput(cur, fg, false);
        Sleep(60);
        if (GetForegroundWindow() != h)
        {
            ShowWindow(h, 6);   // minimize
            Sleep(80);
            ShowWindow(h, 9);   // restore -> usually steals foreground
            SetForegroundWindow(h);
        }
    }

    // put keyboard focus into Doubao's message box, otherwise Space only scrolls the chat
    static void FocusInput(IntPtr hwnd)
    {
        RECT r;
        if (!GetWindowRect(hwnd, out r)) return;
        int w = r.Right - r.Left;
        int h = r.Bottom - r.Top;
        int x = r.Left + w / 2;
        int y = r.Bottom - Math.Max(90, (int)(h * 0.12));

        POINT old;
        GetCursorPos(out old);
        SetCursorPos(x, y);
        Sleep(30);
        mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
        Sleep(20);
        mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
        Sleep(50);
        SetCursorPos(old.x, old.y);
        L("click input @" + x + "," + y);
    }

    // st: 0 idle, 1 armed, 2 talking
    static int st = 0;
    static uint t0 = 0;
    static uint talkStart = 0;
    static uint lastToggle = 0;

    static IntPtr WaitWindow(int ms)
    {
        int waited = 0;
        IntPtr h = FindDb();
        while (h == IntPtr.Zero && waited < ms)
        {
            Sleep(250);
            waited += 250;
            h = FindDb();
        }
        return h;
    }

    static void StartTalk()
    {
        if (st != 0) { L("ignored (busy)"); return; }
        IntPtr db = FindDb();
        if (db == IntPtr.Zero)
        {
            if (!AnyProcess())
            {
                string exe = FindExe();
                L("launching " + (exe ?? "not found"));
                if (exe != null) ShellExecuteW(IntPtr.Zero, "open", exe, null, null, 1);
            }
            else
            {
                L("no window (process alive), waiting");
            }
            db = WaitWindow(LAUNCH_WAIT_MS);
        }
        if (db == IntPtr.Zero) { L("no window (give up)"); return; }
        if (IsIconic(db)) L("window was minimized");
        Fg(db);
        FocusInput(db);
        st = 1;
        t0 = (uint)Environment.TickCount + ARM_DELAY;
        L("arm hwnd=" + db);
    }

    static void EndTalk(string why)
    {
        if (st != 2) { st = 0; return; }
        keybd_event(VK_SPACE, 0, 2, UIntPtr.Zero);
        st = 0;
        L("talk end (" + why + ")");
    }

    static void Tick()
    {
        if (st == 1 && (uint)Environment.TickCount >= t0)
        {
            keybd_event(VK_SPACE, 0, 0, UIntPtr.Zero);
            st = 2;
            talkStart = (uint)Environment.TickCount;
            L("talk start");
        }
        else if (st == 2 && (uint)(Environment.TickCount - talkStart) > MAX_TALK_MS)
        {
            EndTalk("timeout");
        }
    }

    static IntPtr WndProc(IntPtr h, uint msg, IntPtr wp, IntPtr lp)
    {
        if (msg == WM_INPUT)
        {
            uint size = 0;
            GetRawInputData(lp, RID_INPUT, IntPtr.Zero, ref size, (uint)Marshal.SizeOf(typeof(RAWINPUTHEADER)));
            if (size > 0)
            {
                IntPtr buf = Marshal.AllocHGlobal((int)size);
                try
                {
                    if (GetRawInputData(lp, RID_INPUT, buf, ref size, (uint)Marshal.SizeOf(typeof(RAWINPUTHEADER))) > 0)
                    {
                        RAWINPUTHEADER hdr = (RAWINPUTHEADER)Marshal.PtrToStructure(buf, typeof(RAWINPUTHEADER));
                        if (hdr.dwType == 2)   // HID (consumer control)
                        {
                            int off = Marshal.SizeOf(typeof(RAWINPUTHEADER));
                            uint sizeHid = (uint)Marshal.ReadInt32(buf, off);
                            uint count = (uint)Marshal.ReadInt32(buf, off + 4);
                            if (sizeHid >= 3 && count >= 1)
                            {
                                int usage = Marshal.ReadByte(buf, off + 9) | (Marshal.ReadByte(buf, off + 10) << 8);
                                int reportId = Marshal.ReadByte(buf, off + 8);
                                if (usage == VOICE_USAGE)
                                {
                                    uint now = (uint)Environment.TickCount;
                                    if ((uint)(now - lastToggle) < 400) return DefWindowProcW(h, msg, wp, lp);  // debounce
                                    lastToggle = now;
                                    L("voice key (report=" + reportId + ")");
                                    if (st == 0) StartTalk();
                                    else if (st == 2) EndTalk("toggle");
                                }
                            }
                        }
                    }
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
        }
        return DefWindowProcW(h, msg, wp, lp);
    }

    static void Main()
    {
        try { SetProcessDPIAware(); } catch { }

        IntPtr hwnd = CreateWindowExW(0, "STATIC", "dbvvoice", 0, 0, 0, 0, 0,
            IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (hwnd == IntPtr.Zero) { L("create window failed"); return; }
        sWnd = WndProc;
        SetWindowLongPtrW(hwnd, GWLP_WNDPROC, Marshal.GetFunctionPointerForDelegate(sWnd));

        var dev = new RAWINPUTDEVICE[1];
        dev[0].usUsagePage = 0x0C;    // Consumer
        dev[0].usUsage = 0x01;
        dev[0].dwFlags = RIDEV_INPUTSINK;
        dev[0].hwndTarget = hwnd;
        bool ok = RegisterRawInputDevices(dev, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
        L(VERSION + " start rawinput=" + ok + " log=" + LogPath);

        // startup self check: does process based lookup see Doubao's window?
        IntPtr probe = FindDb();
        if (probe != IntPtr.Zero)
        {
            RECT r; GetWindowRect(probe, out r);
            L("probe ok hwnd=" + probe + " rect=" + r.Left + "," + r.Top + "," + (r.Right - r.Left) + "x" + (r.Bottom - r.Top));
        }
        else L("probe: no Doubao window right now");

        MSG m;
        while (true)
        {
            while (PeekMsg(out m))
            {
                TranslateMessage(ref m);
                DispatchMessageW(ref m);
            }
            Tick();
            Sleep(8);
        }
    }

    [DllImport("user32.dll", EntryPoint = "PeekMessageW")]
    static extern int PeekMessageW(out MSG m, IntPtr h, uint lo, uint hi, uint rm);

    static bool PeekMsg(out MSG m)
    {
        return PeekMessageW(out m, IntPtr.Zero, 0, 0, 1) != 0;
    }
}