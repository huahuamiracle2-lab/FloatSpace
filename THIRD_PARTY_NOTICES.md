# 第三方声明

FloatSpace 使用以下组件和设计成果。发布包的 `licenses/` 目录随附相应声明。

| 组件 | 用途 | 许可文件 |
| --- | --- | --- |
| [Wisland](https://github.com/AsamiAkito/wisland) | 停靠轮廓、连接曲线、眼睛表情及弹簧响应的改编和设计参考 | [Wisland.txt](licenses/Wisland.txt) |
| [Motion](https://motion.dev/) 15.0.3 | 工作区内嵌的弹簧函数 | [Motion.txt](licenses/Motion.txt) |
| [Electron](https://www.electronjs.org/) 45.8.3 | 设置、画布与共享工作区 | Electron.txt |
| Chromium 及其依赖 | Electron 运行时 | LICENSES.chromium.html |
| [Koffi](https://koffi.dev/) 2.14.1 | JavaScript 调用 Windows 桌面接口 | Koffi.txt |
| [ws](https://github.com/websockets/ws) 8.23.4 | 标签页与本机之间的 WebSocket 信令 | ws.txt |
| [NSIS](https://nsis.sourceforge.io/) 3.13 | 构建 Windows 安装程序 | [NSIS.txt](licenses/NSIS.txt) |

源代码仓库中的 Motion 许可也保留在 `src/workspace/index.html` 内。Electron、Chromium、Koffi 和 ws 的许可文件在构建时直接取自被打包的依赖。运行时与构建工具的版本及校验值见 `scripts/toolchain.json`，npm 依赖见 `package-lock.json`。
