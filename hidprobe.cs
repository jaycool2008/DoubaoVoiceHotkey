// RawKeyProbe2 — subclass a STATIC window and read WM_INPUT (raw keyboard + consumer HID)
using System;
using System.Text;
using System.Runtime.InteropServices;
using System.IO;

static class RK2
{
    const string OUT = @"C:\Users\jaycool2008\DoubaoWork\tools\grabbaby.txt";
    const int WM_INPUT = 0x00FF;
    const uint RID_INPUT = 0x10000003;
    const uint RIDEV_INPUTSINK = 0x00000100;
    const int GWLP_WNDPROC = -4;

    [StructLayout(LayoutKind.Sequential)]
    struct RAWINPUTDEVICE
    {
        public ushort usUsagePage;
        public ushort usUsage;
        public uint dwFlags;
        public IntPtr hwndTarget;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct RAWINPUTHEADER
    {
        public uint dwType;
        public uint dwSize;
        public IntPtr hDevice;
        public IntPtr wParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MSG
    {
        public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam;
        public uint time; public int px; public int py;
    }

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
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

    static WndProcD sWnd;

    static string Name(int vk)
    {
        switch (vk)
        {
            case 0x08: return "Backspace";
            case 0x09: return "Tab";
            case 0x0D: return "Enter";
            case 0x13: return "Pause";
            case 0x14: return "CapsLock";
            case 0x1B: return "Esc";
            case 0x20: return "Space";
            case 0x21: return "PageUp";
            case 0x22: return "PageDown";
            case 0x23: return "End";
            case 0x24: return "Home";
            case 0x25: return "Left";
            case 0x26: return "Up";
            case 0x27: return "Right";
            case 0x28: return "Down";
            case 0x2C: return "PrintScreen";
            case 0x2D: return "Insert";
            case 0x2E: return "Delete";
            case 0x5B: return "LeftWin";
            case 0x5C: return "RightWin";
            case 0x5D: return "Apps";
            case 0x90: return "NumLock";
            case 0x91: return "ScrollLock";
            case 0xA0: return "LeftShift";
            case 0xA1: return "RightShift";
            case 0xA2: return "LeftCtrl";
            case 0xA3: return "RightCtrl";
            case 0xA4: return "LeftAlt";
            case 0xA5: return "RightAlt";
            case 0xA6: return "BrowserBack";
            case 0xA7: return "BrowserForward";
            case 0xA8: return "BrowserRefresh";
            case 0xA9: return "BrowserStop";
            case 0xAA: return "BrowserSearch";
            case 0xAB: return "BrowserFavorites";
            case 0xAC: return "BrowserHome";
            case 0xAD: return "VolumeMute";
            case 0xAE: return "VolumeDown";
            case 0xAF: return "VolumeUp";
            case 0xB0: return "MediaNext";
            case 0xB1: return "MediaPrev";
            case 0xB2: return "MediaStop";
            case 0xB3: return "MediaPlayPause";
            case 0xB4: return "LaunchMail";
            case 0xB5: return "LaunchMediaSel";
            case 0xB6: return "LaunchApp1";
            case 0xB7: return "LaunchApp2";
            case 0xC3: return "Voice/Assistant";
        }
        if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
        if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
        if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
        if (vk >= 0x60 && vk <= 0x69) return "Num" + (vk - 0x60);
        return "0x" + vk.ToString("X2");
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
                    uint got = GetRawInputData(lp, RID_INPUT, buf, ref size, (uint)Marshal.SizeOf(typeof(RAWINPUTHEADER)));
                    if (got > 0)
                    {
                        RAWINPUTHEADER hdr = (RAWINPUTHEADER)Marshal.PtrToStructure(buf, typeof(RAWINPUTHEADER));
                        int off = Marshal.SizeOf(typeof(RAWINPUTHEADER));
                        if (hdr.dwType == 1)
                        {
                            ushort make = (ushort)Marshal.ReadInt16(buf, off);
                            ushort flags = (ushort)Marshal.ReadInt16(buf, off + 2);
                            ushort vk = (ushort)Marshal.ReadInt16(buf, off + 6);
                            bool up = (flags & 0x01) != 0;
                            string mods = "";
                            if ((GetAsyncKeyState(0x11) & 0x8000) != 0) mods += "Ctrl+";
                            if ((GetAsyncKeyState(0x12) & 0x8000) != 0) mods += "Alt+";
                            if ((GetAsyncKeyState(0x10) & 0x8000) != 0) mods += "Shift+";
                            if ((GetAsyncKeyState(0x5B) & 0x8000) != 0 || (GetAsyncKeyState(0x5C) & 0x8000) != 0) mods += "Win+";
                            string line = DateTime.Now.ToString("HH:mm:ss.fff")
                                + "  RAWKEY  VKey=0x" + vk.ToString("X2") + "  D=" + vk
                                + "  " + Name(vk) + "  scan=0x" + make.ToString("X2")
                                + (up ? "  UP" : "  DOWN") + "  flags=0x" + flags.ToString("X2")
                                + (mods.Length > 0 ? "  mods=" + mods.TrimEnd('+') : "") + "\r\n";
                            File.AppendAllText(OUT, line);
                        }
                        else if (hdr.dwType == 2)
                        {
                            uint sizeHid = (uint)Marshal.ReadInt32(buf, off);
                            uint count = (uint)Marshal.ReadInt32(buf, off + 4);
                            StringBuilder sb = new StringBuilder();
                            int total = (int)(sizeHid * count);
                            for (int i = 0; i < total && i < 48; i++)
                                sb.Append(Marshal.ReadByte(buf, off + 8 + i).ToString("X2")).Append(' ');
                            File.AppendAllText(OUT, DateTime.Now.ToString("HH:mm:ss.fff") + "  RAWHID  " + sb.ToString().Trim() + "\r\n");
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
        try { File.Delete(OUT); } catch { }
        File.AppendAllText(OUT, "ready2 " + DateTime.Now.ToString("HH:mm:ss") + "\r\n");

        IntPtr hwnd = CreateWindowExW(0, "STATIC", "rawkeyprobe", 0, 0, 0, 0, 0,
            IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        File.AppendAllText(OUT, "hwnd=" + hwnd.ToString() + "\r\n");
        if (hwnd == IntPtr.Zero) { File.AppendAllText(OUT, "create window failed\r\n"); return; }

        sWnd = WndProc;
        IntPtr old = SetWindowLongPtrW(hwnd, GWLP_WNDPROC, Marshal.GetFunctionPointerForDelegate(sWnd));
        File.AppendAllText(OUT, "subclass old=" + old.ToString() + "\r\n");

        var devs = new RAWINPUTDEVICE[2];
        devs[0].usUsagePage = 0x01; devs[0].usUsage = 0x06;
        devs[0].dwFlags = RIDEV_INPUTSINK; devs[0].hwndTarget = hwnd;
        devs[1].usUsagePage = 0x0C; devs[1].usUsage = 0x01;
        devs[1].dwFlags = RIDEV_INPUTSINK; devs[1].hwndTarget = hwnd;

        bool ok = RegisterRawInputDevices(devs, 2, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
        File.AppendAllText(OUT, "register=" + ok + "  err=" + Marshal.GetLastWin32Error() + "\r\n");

        MSG m;
        int n = 0;
        while (n < 2000000)
        {
            int r = GetMessageW(out m, IntPtr.Zero, 0, 0);
            if (r <= 0) break;
            TranslateMessage(ref m);
            DispatchMessageW(ref m);
            n++;
        }
        File.AppendAllText(OUT, "exit\r\n");
    }
}
