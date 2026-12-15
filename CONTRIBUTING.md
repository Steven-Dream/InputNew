# 参与 InputNew

欢迎提交可复现的体验问题、手势样本和改进建议。请使用空白配置重现问题，避免附带个人宏、屏幕内容、邮箱或本地文件路径。

## 提交修改

1. 从 main 新建分支，每次修改聚焦一个问题。保持与 .NET Framework 4.8 自带的 C# 编译器兼容。
2. 修改识别算法时，请同时添加正例与误触反例。使用合成坐标，不采集真实键鼠历史。
3. 在 Windows 交互桌面运行 `.\build.ps1 -Test`，核对 `dist/tests/result.txt` 和界面截图。测试用的钩子仅放行事件，不应回放真实按键。
4. 提交前检查 `git diff --cached`。请勿提交个人配置、打包产物或调试日志。界面变更请附使用默认规则的截图。

## 源码索引

| 文件 | 职责 |
| --- | --- |
| src/Main.xaml、App.cs、Gallery.cs | 主窗口、规则管理、图库及冲突判定 |
| src/QuickActions.cs | 快速创建、窗口选取、应用策略和托盘方案 |
| src/Editor.cs、Training.cs、Preview.cs | 动作编辑、训练与预览 |
| src/Core.cs | 配置、默认规则、按键和步骤解析 |
| src/Shape.cs、Matcher.cs | 轨迹采样和评分 |
| src/Engine.cs、Native.cs | 事件处理、宏执行和 Win32 接口 |
| src/Visual.cs | 画布、浮动轨迹和控件 |
| tests/Tests.cs | 自动化检查和示例截图生成 |

项目采用 MIT 许可证。请只提交自己有权按此许可发布的代码和资源。