# DoubaoVoiceHotkey · 豆包语音全局热键

按住 **F9**，在任何软件的前台界面直接给豆包输入框做语音听写——不用先切窗口、不用点麦克风。

## 为什么是"按住 F9"，而不是 Ctrl+Alt+V 这种组合键

豆包输入框那条提示写的是「点击或按住空格说话」，实测它的判定很严格：

- 只发**纯空格**（`Space` down / up）→ 立刻进入录音，松手后识别上屏。✅
- 同时按着 `Ctrl`/`Alt` 再发空格 → 完全不进入录音，什么都不发生。❌

所以全局热键不能带修饰键，只能用无修饰的单键（本程序用 `F9`）。

## 原理

1. `RegisterHotKey` 独占 `F9`（前台程序收不到这个键，不会被别的软件误响应）。
2. 收到 `WM_HOTKEY` → `EnumWindows` 找标题以「豆包工作」结尾的可见窗口；没找到就用 `ShellExecute` 把豆包拉起来。
3. `AttachThreadInput` + `SetForegroundWindow` 抢到前台（绕开 Windows 前台锁定）。
4. 等 280 ms 让窗口和输入框拿到焦点，然后 `keybd_event` 发 `Space` down——这就是"按住空格"。
5. 主循环用 `GetAsyncKeyState(F9)` 轮询松开，立刻发 `Space` up → 豆包结束录音、识别结果落进输入框。

按下时窗口若不在前台，这 280 ms 是准备时间，所以**按住 F9 后等半秒再说**，开头不容易被吞。

## 用法

- 按住 `F9` → 说 → 松开 `F9`
- 识别出的文字在豆包输入框里，回车才发送
- 想说长的就多按一会儿，松手即结束

## 编译

```powershell
powershell -File build.ps1
```

用的是 Windows 自带的 csc（`.NET Framework 4.x`），不需要装 .NET SDK、不需要 pwsh。

## 开机自启

```
HKCU\Software\Microsoft\Windows\CurrentVersion\Run
  DoubaoVoiceHotkey = "…\DoubaoVoice.exe"
```

一个 `winexe` 小进程常驻，无窗口无托盘图标，日志写到 `dbv_exe.log`（`start / arm / talk start / talk end`）。

## 已知限制

- `F9` 被本程序独占，其它软件（游戏、IDE、截图工具）收不到 `F9`。
- 依赖豆包当前「按住空格说话」的实现；豆包若改逻辑，需要同步改这里。
- 只把语音变成豆包输入框里的文字；要在别的软件里"语音打字"，用系统输入法（如讯飞 `F6`）更合适。
