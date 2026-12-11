# DoubaoVoice · 用键盘语音键给豆包听写

按一下键盘上的**语音键**，豆包自动跳到前台开始录音；说完再按一下，文字直接落进豆包输入框。在任何软件的前台都能用。

> 适用于豆包桌面版（DoubaoWork / 豆包工作）输入框上那条「点击或按住空格说话」。

## 这颗语音键为什么这么特殊

键盘上那颗带麦克风图标的「语音键」，**不发送任何虚拟键码**。实测结论：

| 手段 | 结果 |
|---|---|
| `GetAsyncKeyState`（轮询 256 个 VK） | 完全读不到，按住多久都没有状态变化 ❌ |
| `RegisterHotKey`（注册全局热键） | 注册不上，它没有 VK ❌ |
| `WH_KEYBOARD_LL`（低层键盘钩子） | 收不到 ❌ |
| **Raw Input（HID 原始输入）** | **能收到：按下 `03 CF 00`，松开 `03 00 00`** ✅ |

它发的是 HID 消费类（Consumer Page 0x0C）的 **Usage 0x0CF = Voice Command**（微软定义的语音命令键）。

而且这颗键是**脉冲式**的：按下瞬间发一次 `0x0CF`，约 90 ms 后就补一条 `0x0000` 清零，之后不管你按住多久都不再发事件，直到松手才又补一条清零。所以系统层面拿不到「按了多久」，程序只能做成「按一下开始 / 再按一下结束」。

## 原理

1. 注册 Raw Input（`RIDEV_INPUTSINK`，Usage Page 0x0C / Usage 0x01），后台也能收到全系统 HID 报告。
2. 收到 usage `0x0CF` → 切换状态：
   - 空闲时：先定位豆包主窗口——**按进程 `DoubaoWork` + 窗口尺寸（≥600×400、Chromium 顶层窗）识别**，按面积取最大那个；命中后缓存句柄，失效再重扫。标题匹配只作为旧版本兜底。没有豆包进程才用 `ShellExecute` 拉起，然后每 250 ms 轮询等窗口最多 12 秒。`AttachThreadInput` + `SetForegroundWindow` 抢到前台，抢不到就 minimize/restore 再抢一次。
   - 等 280 ms 让输入框拿到焦点，`keybd_event` 发 `Space` down —— 等于"按住空格说话"，开始录音。
   - 再收到 `0x0CF`：发 `Space` up，豆包结束录音、文字上屏。
3. 安全兜底：90 秒还没结束就自动发 `Space` up，避免一直占着麦克风。
4. 400 ms 去抖，防止键盘重复报告把录音瞬间开关。
5. 进程自身声明 DPI 感知，窗口坐标与鼠标点击都按真实像素算，缩放不是 100% 也不会点偏。

## 更新记录

- **v7**：窗口识别从"标题必须等于/以豆包工作结尾"改为**按进程识别**。旧版在窗口标题为空、只有「豆包工作」四个字、或窗口最小化到托盘时会枚举不到，表现为按了语音键没反应、还会白等 5.5 秒并重复拉起豆包实例。v7 同时修掉重复启动和 DPI 点偏。
- **v6**：改用键盘语音键（Raw Input 捕获 HID Voice Command 0x0CF），按一下开始、再按一下结束；补上「先点输入框取焦点」。
- **v5**：抓键工具 + 浏览器主页键方案；**v4** 开源（MIT）。

## 用法

1. 按一下语音键 → 豆包到前台，出现录音条，开口说话
2. 说完再按一下语音键 → 录音结束，文字进输入框
3. 回车发送

## 换一颗键

如果你的键盘没有语音键，或者想用别的 HID 消费类键，先用 `hidprobe.cs` 查它的 usage：

```powershell
csc /target:winexe /out:hidprobe.exe hidprobe.cs
.\hidprobe.exe        # 按一下目标键
type grabbaby.txt     # 看 RAWHID 后面那串，例如 03 CF 00 → usage 0x0CF
```

然后把 `doubao-voice-hotkey.cs` 里的 `VOICE_USAGE` 改成对应值。注意它是**第 2、3 字节组成的小端 usage**，第 1 字节是 report id。

## 编译

```powershell
powershell -File build.ps1
```

用 Windows 自带的 `csc.exe`（.NET Framework 4.x），不需要 .NET SDK，也不需要 pwsh。

## 开机自启

```powershell
Set-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' `
  -Name 'DoubaoVoiceHotkey' -Value '"D:\path\to\DoubaoVoice.exe"'
```

程序是 `winexe`，无窗口无托盘，常驻约 6 MB。日志写在 exe 同目录 `dbv_exe.log`：

```
start rawinput=True log=...
voice key (report=3)   ← 收到语音键
arm                    ← 已抢到前台，等焦点
talk start             ← 空格按下，录音中
talk end (toggle)      ← 空格抬起，结束
```

## 豆包 exe 怎么找到的

程序不写死路径，依次尝试：已运行的 `DoubaoWork` 进程映像路径 → `%LOCALAPPDATA%\DoubaoWork\Application\app\DoubaoWork.exe` / `Program Files` / `Program Files (x86)` → 注册表 `Uninstall` 里 DisplayName 含 "Doubao" 的 `InstallLocation`。都找不到就只记日志、不自动启动，热键本身照常工作。

## 已知限制

- 这颗键被本程序接管后，不再触发它原本的功能（通常被系统忽略，基本无感）。
- 只能「按一下开始 / 按一下结束」，做不到「按住说、松手停」——原因见上，是键盘固件只发一次脉冲。
- 依赖豆包「按住空格说话」的实现；豆包若改交互需同步改这里。
- 想在其它软件里语音打字，用系统输入法（讯飞 `F6` 等）更合适，两者可并存。
- 只在 Windows 上工作，需要 .NET Framework 4.x（Win10/11 自带）。

## License

MIT
