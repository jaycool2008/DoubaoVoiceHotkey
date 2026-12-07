// GrabKey2 — poll GetAsyncKeyState across all virtual keys, report the first real key pressed
using System;
using System.Text;
using System.Runtime.InteropServices;
using System.IO;

static class G2
{
    const string OUT = @"C:\Users\jaycool2008\DoubaoWork\tools\grabkey.txt";

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("kernel32.dll")] static extern void Sleep(uint ms);

    static bool Down(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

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
            case 0x90: return "NumLock";
            case 0x91: return "ScrollLock";
            case 0xA0: return "LeftShift";
            case 0xA1: return "RightShift";
            case 0xA2: return "LeftCtrl";
            case 0xA3: return "RightCtrl";
            case 0xA4: return "LeftAlt";
            case 0xA5: return "RightAlt";
            case 0x5B: return "LeftWin";
            case 0x5C: return "RightWin";
            case 0x5D: return "Apps";
        }
        if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
        if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
        if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
        if (vk >= 0x60 && vk <= 0x69) return "Num" + (vk - 0x60);
        if (vk >= 0x6A && vk <= 0x6F) return "NumOp" + (vk - 0x69);
        if (vk >= 0xBA && vk <= 0xC0) return "Punct" + vk.ToString("X2");
        if (vk >= 0xDB && vk <= 0xDE) return "Punct" + vk.ToString("X2");
        return "0x" + vk.ToString("X2");
    }

    static bool IsMod(int vk)
    {
        return vk == 0x10 || vk == 0x11 || vk == 0x12 || vk == 0x5B || vk == 0x5C
            || vk == 0xA0 || vk == 0xA1 || vk == 0xA2 || vk == 0xA3 || vk == 0xA4 || vk == 0xA5;
    }

    static void Main()
    {
        try { File.Delete(OUT); } catch { }
        File.AppendAllText(OUT, "ready(poll)\r\n");

        bool[] was = new bool[256];
        // skip keys already held when we start
        for (int vk = 1; vk < 255; vk++) was[vk] = Down(vk);

        int loops = 0;
        while (loops < 90000)   // ~15 min at 10 ms
        {
            for (int vk = 1; vk < 255; vk++)
            {
                if (vk == 0x01) continue;                       // left mouse
                bool now = Down(vk);
                if (now && !was[vk])
                {
                    was[vk] = true;
                    if (IsMod(vk)) continue;                    // wait for the real key
                    StringBuilder sb = new StringBuilder();
                    sb.Append("VK=0x").Append(vk.ToString("X2")).Append("\r\n");
                    sb.Append("DEC=").Append(vk).Append("\r\n");
                    sb.Append("NAME=").Append(Name(vk)).Append("\r\n");
                    sb.Append("CTRL=").Append(Down(0x11) ? "yes" : "no").Append("\r\n");
                    sb.Append("ALT=").Append(Down(0x12) ? "yes" : "no").Append("\r\n");
                    sb.Append("SHIFT=").Append(Down(0x10) ? "yes" : "no").Append("\r\n");
                    sb.Append("WIN=").Append((Down(0x5B) || Down(0x5C)) ? "yes" : "no").Append("\r\n");
                    File.WriteAllText(OUT, sb.ToString());
                    return;
                }
                was[vk] = now;
            }
            Sleep(10);
            loops++;
        }
        File.AppendAllText(OUT, "timeout, nothing pressed\r\n");
    }
}
