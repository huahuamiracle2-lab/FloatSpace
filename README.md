<p align="center">
  <img src="assets/FloatSpace.png" width="104" alt="FloatSpace">
</p>

<h1 align="center">FloatSpace</h1>

<p align="center"><strong>框住想看的那一块，松手就留在桌面上。</strong></p>
<p align="center">Windows x64 · 中文界面 · 安装版与免安装版</p>

<p align="center">
  <a href="https://github.com/huahuamiracle2-lab/FloatSpace/releases">下载发布包</a> ·
  <a href="docs/USAGE.md">使用指南</a> ·
  <a href="docs/BUILD.md">本地构建</a> ·
  <a href="CHANGELOG.md">更新记录</a>
</p>

<p align="center">
  <img src="docs/images/restore.gif" width="660" alt="把桌面上的专注记录收进灵动岛，再从岛上取回">
</p>

写代码时想看终端最后几行，读论文时需要反复对照一张图，或者只想把网页里的视频留在手边，都可以用 FloatSpace。按下 <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>1</kbd>，拖出选区，松手就能得到一个实时浮窗。双击收进灵动岛，点缩略图回到原位。

## 下载与启动

在 [Releases](https://github.com/huahuamiracle2-lab/FloatSpace/releases) 的 **Assets** 中选一个应用包。应用已附带所需的 Electron 运行时。

| 文件名结尾 | 怎么用 |
| --- | --- |
| `-setup.exe` | 安装到当前用户目录，从开始菜单启动，支持卸载。 |
| `-portable.zip` | 解压整个文件夹，运行里面的 `FloatSpace.exe`。不要单独移动主程序。 |

建议在 Windows 11 x64 上使用。系统需具备 .NET Framework 4.8 和桌面合成环境。安装程序与主程序暂未做代码签名。下载后可以用同一发布页的 `SHA256SUMS.txt` [核对文件](docs/USAGE.md#校验下载文件)。

## 常用操作

| 操作 | 效果 |
| --- | --- |
| <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>1</kbd> | 剪取窗口区域。确认时按住 Shift 可以只截一张图。 |
| <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>2</kbd> | 选择一个浏览器标签页独立共享。 |
| <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>3</kbd> | 临时隐藏或恢复整个工作区。 |
| <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>4</kbd> | 把剪贴板中的图片贴到桌面。 |
| 在浮窗上滚动或按住 Ctrl 滚动 | 调整大小或透明度。 |
| 双击浮窗或拖到灵动岛上 | 暂存画面。点缩略图取回。 |

## 桌面上的灵动岛

把灵动岛拖到屏幕任意一侧，展开后可以找回画面、控制媒体、查看专注计时，或把图和便签移到画布。右键灵动岛可切换配色、贴边方式和交互偏好。

<p align="center">
  <img src="docs/images/island.png" width="660" alt="晴空主题下的灵动岛，含示例媒体、互动双眼和画面缩略图">
</p>

<details>
<summary>展开查看专注计时和设置界面</summary>

![专注计时](docs/images/focus.png)

![设置窗口](docs/images/settings.png)

</details>

## 数据与限制

- 共享标签页时，浏览器会要求你选择来源。保留连接页和被共享的标签页，关闭连接页即可停止共享。
- 锁屏或睡眠会中断采集。解锁后，原生浮窗需要手动确认恢复，标签页需要重新共享。受保护的视频、已关闭或最小化的窗口可能无法持续更新。
- 媒体与 Codex 任务状态可在「设置 → 实时活动」内关闭。数据来源和保存位置见 [数据说明](docs/PRIVACY.md)。
- **退出前请另存需要保留的临时画面。** 关闭设置窗口后程序仍会常驻，可从托盘菜单退出。

## 从源码构建

在 Windows x64 上使用 PowerShell 7.2 以上版本、Node.js 24 和 npm。在仓库根目录运行以下命令。

```powershell
npm ci --ignore-scripts
npm run build
npm test
```

程序入口为 `build/FloatSpace/FloatSpace.exe`。运行 `npm run release` 可生成安装程序、ZIP 和校验清单。详见 [构建与测试](docs/BUILD.md) 和 [发布流程](docs/RELEASING.md)。

## 致谢与版权

灵动岛的停靠曲线和互动眼睛参考并改编自 [Wisland](https://github.com/AsamiAkito/wisland)。工作区动画使用 [Motion](https://motion.dev/) 的弹簧函数。

FloatSpace 的原创部分暂未采用开源许可证。详见 [版权声明](NOTICE.md) 和 [第三方许可](THIRD_PARTY_NOTICES.md)。
