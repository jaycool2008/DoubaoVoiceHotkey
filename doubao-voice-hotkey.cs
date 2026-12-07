// DoubaoVoice — hold the keyboard's Voice key (HID Consumer usage 0x0CF) anywhere,
// and dictate straight into Doubao's input box ("click or hold Space to talk").
//
// The Voice key sends no virtual-key code at all (GetAsyncKeyState / RegisterHotKey can't see it);
// only Raw Input exposes it. Press = usage 0x0CF, release = usage 0x0000.
using System;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.IO;

static class P
{
    // ---------- configuration ----------
    const int VOICE_USAGE = 0x0CF;   // HID Consumer Page "Voice Command"
    const byte VK_SPACE = 0x20;
    const int ARM_DELAY = 280;       // ms for the window to take focus before "holding Space"
    const int MAX_TALK_MS = 90000;   // safety: auto-release if no release report arrives

    const int WM_INPUT = 0x00FF;
    const uint RID_INPUT = 0x10000003;
    const uint RIDEV_INPUTSINK = 0x00000100;
    const int GWLP_WNDPROC = -4;

    // ---------- state ----------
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
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);

    delegate bool EnumProc2(IntPtr h, IntPtr l);

    static readonly string TAG1 = "\u8C46\u5305\u5DE5\u4F5C";   // 豆包工作
    static readonly string TAG2 = "\u8C46\u5305";               // 豆包
    static IntPtr sFound = IntPtr.Zero;
    static EnumProc2 sCb;
    static WndProcD sWnd;

    static void L(string s) { try { File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + "\r\n"); } catch { } }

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

    static void StartTalk()
    {
        if (st != 0) { L("ignored (busy)"); return; }
        IntPtr db = FindDb();
        if (db == IntPtr.Zero)
        {
            string exe = FindExe();
            L("launching " + (exe ?? "not found"));
            if (exe != null)
            {
                ShellExecuteW(IntPtr.Zero, "open", exe, null, null, 1);
                Sleep(5500);
                db = FindDb();
            }
        }
        if (db == IntPtr.Zero) { L("no window"); return; }
        Fg(db);
        FocusInput(db);
        st = 1;
        t0 = (uint)Environment.TickCount + ARM_DELAY;
        L("arm");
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
                                // layout: [reportId][usageLo][usageHi]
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
        L("start rawinput=" + ok + " log=" + LogPath);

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

