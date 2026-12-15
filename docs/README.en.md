# InputNew

An offline mouse gesture and keyboard automation tool for Windows x64. The desktop UI is in Simplified Chinese. InputNew runs on .NET Framework 4.8 and uses a writable folder next to the executable for configuration.

[Download for Windows](https://github.com/overdream-dev/InputNew/releases/latest) · [中文](../README.md) · [MIT](../LICENSE)

![Gesture gallery](gallery.png)

## New in 1.3

Press Ctrl + N to create a rule from a template. Drag 选取窗口 onto a visible window to select its process. Use 复用已有轨迹 to reuse a stroke or 用这笔新建 to turn a practice stroke into a rule.

In 应用范围, 忽略应用 disables matching for the listed processes. 仅专属 allows only explicitly scoped rules, without global fallback. Both lists apply across profiles. Right-click the tray icon to switch profiles. Existing 1.2 settings keep their previous behavior unless you opt in.

![Quick creation panel](quick.png)

## Quick start

1. Extract the Windows x64 release ZIP. Pause other gesture tools and run InputNew.exe.
2. Open 手势训练 to practice. Draw on the canvas to view the three closest matches without executing an action. A red dot marks the end of the stroke.
3. In Notepad, hold the right mouse button and move diagonally up and right. Release to maximize or restore the window. Hold Ctrl before pressing the right button to bypass recognition.
4. Use Ctrl + K to find rules. Click a card to edit. Add examples to train a gesture or set per-app bindings using process names.

Ctrl + Alt + Shift + F8 pauses or resumes automation. Ctrl + Alt + Shift + F9 stops the running action. F8 ends an explicit recording. Closing the window normally leaves the application in the system tray. Right-click its icon and select 退出 to quit.

## Privacy and development

Keyboard and mouse hooks process events locally. The recorder captures shortcuts, clicks, drag endpoints, wheel events and timing when explicitly started. Text expansion is off by default. Configurations and backups are plain text. Never store passwords or import untrusted actions. Screen coordinates depend on the current desktop layout.

Run `.\build.ps1 -Test` from a PowerShell prompt on an interactive Windows desktop. The executable and test reports are written to dist. Run `.\build.ps1 -Package` for the ZIP and SHA-256 checksum. See [Contributing](../CONTRIBUTING.md) for project structure.