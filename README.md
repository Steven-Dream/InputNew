# InputNew

**用鼠标画一笔，在 Windows 上执行日常操作。** 可以让上划在记事本里复制选中文字，在文件资源管理器里返回上级目录，也可以把自己的画法绑定到快捷键、窗口操作或宏。

Windows x64 · 中文界面 · .NET Framework 4.8 · MIT

[下载 Windows 便携版](https://github.com/Steven-Dream/InputNew/releases/latest) · [使用手册](docs/GUIDE.md) · [English](docs/README.en.md) · [更新记录](CHANGELOG.md)

![手势图库，紫色轨迹展示手势轮廓，红点标出终点](docs/gallery.png)

## 1.3.1 登录启动

在「常规设置」顶部点击「注册启动项」，即可在 Windows 任务管理器的「启动应用」中管理 InputNew。默认不注册，启用后登录时在托盘运行。

## 1.3 新功能

按 **Ctrl + N** 打开快速创建，选一个常用动作，再画手势或录入快捷键。也可以在训练页点「用这笔新建」，把刚才的笔划和应用带到编辑器。

![快速创建和常用动作模板](docs/quick.png)

**只想在某个程序里使用指定手势？** 在「应用范围」中，把「仅专属」旁的「选取窗口」拖到目标窗口，松开后保存。这个程序只响应自己的规则，其他应用继续使用全局操作。可在「检查生效范围」中核对手势、快捷键和文本扩展数量。

<details>
<summary>查看应用范围和操作编辑器</summary>

![应用范围和生效检查](docs/scope.png)

![复用已有轨迹或拖选窗口](docs/editor.png)

</details>

## 试画第一个手势

1. 从 [Releases](https://github.com/Steven-Dream/InputNew/releases/latest) 下载名称以 `win-x64.zip` 结尾的压缩包，解压到可写目录，运行 `InputNew.exe`。如有其他手势软件正在运行，请先暂停它。
2. 在「手势训练」中按住鼠标左键或右键，向右上方画一笔。页面只显示匹配结果，不执行动作。
3. 打开记事本，按住右键向右上方划，松开后窗口会最大化或还原。按住 Ctrl 再按右键可临时跳过手势。

| 想做什么 | 如何操作 |
| --- | --- |
| 修改手势 | 打开「鼠标手势」，点选卡片，直接重画或调整绑定 |
| 查看哪些规则接近自己的画法 | 在「手势训练」查看前三个匹配结果，可为同一动作追加最多 8 个示例 |
| 针对不同应用设置动作 | 拖动「选取窗口」或填写逗号分隔的进程名，使用「复用已有轨迹」给同一画法绑定不同操作 |
| 切换工作和游戏方案 | 在常规设置中复制方案后，右键托盘图标选择「切换方案」 |
| 快速搜索 | 在主窗口按 Ctrl + K，输入名称、按键或应用，Esc 清空 |
| 展开常用文字 | 在常规设置启用文本扩展，英文输入法输入 `;date` 后按空格 |
| 录制与检查宏 | 主动点击录制，F8 结束，在「动作预览」核对点击坐标和输入步骤 |

**暂停或恢复**用 `Ctrl + Alt + Shift + F8`。**停止当前动作**用 `Ctrl + Alt + Shift + F9`，已经执行的操作不会撤销。关闭窗口默认保留托盘图标，右键托盘图标可退出。

<details>
<summary>查看训练页和操作列表</summary>

![手势训练与匹配阈值](docs/practice.png)

![操作列表和快捷键](docs/preview.png)

</details>

## 数据和使用边界

InputNew 在本地处理 Windows 键鼠事件，不需要账号或网络。录制需手动开始，有倒计时与置顶提示。普通字母输入不会作为录制文本保存。文本扩展默认关闭。你配置启动的其他应用仍可能联网。

- `data/settings.xml` 和 `settings.xml.bak` 是明文文件。请勿保存密码或公开自己的配置。升级前先备份，退出托盘程序后替换同目录的 EXE 即可保留配置。
- 只导入可信配置。导入后暂停状态会跨重启保留，确认恢复前先核对所有动作。
- 坐标宏依赖屏幕布局和前台窗口。请先在空白文档里测试。普通权限进程可能无法控制管理员权限窗口。
- 本项目是独立实现，不包含其他手势工具的代码、插件或资源。仅支持 InputNew 的 XML 配置和[步骤语法](docs/GUIDE.md)。

## 从源码构建

在 Windows x64 上使用 PowerShell 和本机 .NET Framework 4.8 编译器，无需还原 NuGet 包。

```powershell
git clone https://github.com/Steven-Dream/InputNew.git
cd InputNew
.\build.ps1 -Test
.\dist\InputNew.exe
```

`-Test` 需要交互式 Windows 桌面。测试输出位于 `dist/tests/`。使用 `.\build.ps1 -Package` 运行检查并生成便携版 ZIP 与 SHA-256 校验文件。打包时会验证归档内容。使用 `.\build.ps1 -VerifyPackage` 可复核已有 ZIP 与当前 dist 中的程序及项目文档是否一致。

参见[贡献指南](CONTRIBUTING.md)和[安全说明](SECURITY.md)。项目使用 [MIT 许可证](LICENSE)。