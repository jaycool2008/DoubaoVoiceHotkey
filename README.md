# DoubaoVoice · 豆包语音全局热键

按住 **→（右方向键）**，在任何软件的前台界面，直接让豆包的输入框开始语音听写——不用先切窗口、不用点麦克风。

> 适用于豆包桌面版（DoubaoWork / 豆包工作）输入框上那条「点击或按住空格说话」。

## 为什么是"按住单键"而不是 Ctrl+Alt+V 这类组合键

豆包输入框底部的提示写的是「点击或按住空格说话」，它的判定非常严格，实测结论：

| 输入 | 结果 |
|---|---|
| 纯 `Space` down / up | 立刻进入录音，松手后识别上屏 ✅ |
| 按住 `Ctrl` / `Alt` 再发 `Space` | 完全不触发，什么都不发生 ❌ |

所以全局热键不能带修饰键，只能用无修饰的单键。默认用 `→`（右方向键），可以自己改。

## 原理

1. `RegisterHotKey` 独占热键——前台程序收不到这个键，不会被别的软件误响应。
2. 收到 `WM_HOTKEY` → `EnumWindows` 找标题以「豆包工作」/「豆包」结尾的可见窗口。
3. 没找到就用 `ShellExecute` 把豆包拉起来，等 5.5 秒再找一次。
4. `AttachThreadInput` + `SetForegroundWindow` 抢前台（绕开 Windows 前台锁定）。
5. 等 280 ms 让窗口和输入框拿到焦点，`keybd_event` 发 `Space` down —— 等于"按住空格"。
6. 主循环用 `GetAsyncKeyState` 轮询热键是否松开，松开立刻发 `Space` up → 豆包结束录音、识别结果落进输入框。

因为按下时要先抢前台，**按住热键后停半秒再说**，开头不容易被吞。

## 用法

- 按住 `→` → 说 → 松开 `→`
- 识别结果在豆包输入框里，回车才发送
- 想说长一点就多按一会儿，松手即结束

## 改键位

打开 `doubao-voice-hotkey.cs`，改 `VK_HOT` 常量即可：

```csharp
const int VK_HOT = 0x25;   // VK_RIGHT 右方向键
// F9 = 0x78    F10 = 0x79    ScrollLock = 0x91    右Ctrl = 0xA3
```

改完重新跑 `build.ps1`。完整虚拟键码表：<https://learn.microsoft.com/windows/win32/inputdev/virtual-key-codes>

## 编译

```powershell
powershell -File build.ps1
```

用 Windows 自带的 `csc.exe`（.NET Framework 4.x），**不需要装 .NET SDK，也不需要 pwsh**。

## 开机自启

写一个注册表 `Run` 项即可：

```powershell
Set-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' `
  -Name 'DoubaoVoiceHotkey' -Value '"D:\path\to\DoubaoVoice.exe"'
```

程序是 `winexe`，常驻无窗口、无托盘图标、约 9 KB。日志写在 exe 同目录的 `dbv_exe.log`：

```
start reg=True log=...
arm          ← 已抢到前台，等待焦点
talk start   ← 空格按下，开始录音
talk end     ← 热键松开，空格抬起
```

## 豆包 exe 是怎么找到的

程序不写死路径，依次尝试：

1. 已运行的 `DoubaoWork` 进程的真实映像路径；
2. `%LOCALAPPDATA%\DoubaoWork\Application\app\DoubaoWork.exe`、`Program Files`、`Program Files (x86)`；
3. 注册表 `Uninstall` 项里 DisplayName 含 "Doubao" 的 `InstallLocation`。

都找不到就只写日志、不自动启动——此时手动打开一次豆包即可，热键本身照常工作。

## 已知限制

- 热键被本程序独占，其它软件（游戏、IDE、截图工具）收不到这个键。这是有意的，否则会到处误触发。
- 依赖豆包当前「按住空格说话」的实现；豆包若改交互，需要同步改这里。
- 它只负责"把语音变成豆包输入框里的文字"。想在**其它软件**里语音打字，用系统输入法（讯飞 `F6`、搜狗 `Ctrl+Shift+V` 之类）更合适，两者可以并存。
- 只在 Windows 上工作，需要 .NET Framework 4.x（Win10/11 自带）。

## License

MIT
