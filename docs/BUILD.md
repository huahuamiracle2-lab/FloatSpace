# 构建与测试

## 环境

- Windows x64，推荐 Windows 11。桌面交互测试需要已登录且未锁屏的会话。
- PowerShell 7.2 或更高版本，命令名为 `pwsh`。
- Node.js 24 x64 和 npm。
- Windows 的 .NET Framework 4.8、WPF、系统 C# 编译器和 `System32/WinMetadata` 下的 WinRT 元数据。

## 本地开发

在仓库根目录打开 PowerShell，依次运行以下命令。

```powershell
npm ci --ignore-scripts
npm run check
npm run build
npm test
```

主程序位于 `build/FloatSpace/FloatSpace.exe`，无需另外启动工作区。已运行其他副本时，再次启动只会请求打开已有实例的设置。要试用新构建，先保存需要的临时内容，从旧版托盘菜单退出。

构建读取 `package.json` 中的应用版本，同时写入程序集、工作区包描述和设置页。`package-lock.json` 固定 Koffi 与 ws，Koffi 直接使用包内的 Windows x64 预编译文件，无需运行 npm 安装脚本。

## 目录对应关系

| 源文件 | 输出与责任 |
| --- | --- |
| `src/resident/` | 编译为 `FloatSpace.exe`，负责常驻、原生灵动岛、热键和 DWM 浮窗 |
| `src/helpers/Activity.cs`、`AudioLevels.cs` | `Activity.exe`，提供本机媒体与任务状态 |
| `src/helpers/ReadCrop.cs` | `ReadCrop.exe`，读取标准输入的 PNG 并调用 Windows OCR |
| `src/helpers/LiveWindow.cs` | `LiveWindow.exe`，在临时窗口操作结束后恢复来源状态 |
| `src/workspace/` | 设置、画布、标签页连接、工作区与常驻进程之间的通信 |
| `assets/` | 程序、托盘与设置页的图标 |
| `scripts/`、`tests/` | 构建、打包及验证脚本 |

工作区将 [Electron 预编译运行时](https://www.electronjs.org/docs/latest/tutorial/application-distribution) 放在主程序旁边，按需启动 `FloatSpace.Workspace.exe`。运行所需的页面、脚本、辅助程序和依赖放在 `resources/app/`。

## 依赖下载

首次构建会按 [toolchain.json](../scripts/toolchain.json) 下载对应版本的 Electron，打包时还会下载 NSIS。下载和缓存命中时均校验 SHA-256。无需全局安装 Electron 或 NSIS。

如网络环境限制下载，可将与清单完全匹配的两个 ZIP 放进仓库根目录下的 `.cache/`。npm 依赖仍需要预先还原。校验不匹配时请核对文件来源和版本。

## 验证与发布包

```powershell
# 加测专注计时、锁屏状态转换、窗口恢复和工作区交接
pwsh -NoProfile -File tests/smoke.ps1 -Extended

# 重新构建、运行基础桌面测试、生成并验证两个应用包
npm run release

# 仅在无交互桌面的构建环境使用
pwsh -NoProfile -File scripts/release.ps1 -Headless
```

常规测试调用原生程序的 `--self-test` 和工作区的 `--preview-check`。测试输出位于 `test-results/`。扩展测试通过模拟状态检查锁屏分支，不会真的让电脑休眠。真实浏览器共享、受保护画面、多屏缩放等仍需要单独试用。

无桌面模式检查配置、依赖加载、辅助程序通信、版本、文件清单和校验值，跳过窗口交互。打包测试会把 ZIP 和安装程序分别解压到临时目录，对照构建目录逐文件比较 SHA-256。安装程序的 `/EXTRACT` 测试分支不会写卸载注册表或创建开始菜单项。

`build/` 和 `dist/` 由脚本管理，重新运行会清理旧产物。不要把其他资料放入这两个目录。`test-results/` 和 `.cache/` 可在测试结束后清理。
