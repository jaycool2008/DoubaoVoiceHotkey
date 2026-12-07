# 用 Windows 自带 csc 编译，无需 .NET SDK
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $csc)) { throw "找不到 csc.exe：$csc" }
& $csc /nologo /target:winexe /optimize /out:"$PSScriptRoot\DoubaoVoice.exe" "$PSScriptRoot\doubao-voice-hotkey.cs"
if ($LASTEXITCODE -eq 0) { "OK: $PSScriptRoot\DoubaoVoice.exe" } else { throw "compile failed" }
