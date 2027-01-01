# 发布版本

## 准备

1. 如果更改应用版本，运行 `npm version 0.9.9 --no-git-tag-version` 之类的命令，同步 `package.json` 和锁文件。已有版本无需重复改号。
2. 更新 [变更记录](../CHANGELOG.md)，在 `docs/releases/` 中添加与版本一致的说明，例如 `v0.9.8.md`。变更运行时依赖时同步第三方声明、工具版本及校验值。
3. 运行 `npm ci --ignore-scripts` 和 `npm run release`。在 Windows 桌面上执行 `pwsh -File tests/smoke.ps1 -Extended`，并检查真实环境下的安装、卸载和升级。
4. 确认 `git status` 中没有本地配置、测试日志、用户数据、私人图片、签名密钥或二进制安装包。

## 标签触发的发布草稿

[Windows 工作流](../.github/workflows/windows.yml) 在主分支更新、拉取请求和手动运行时构建并保存测试产物。在推送与应用版本匹配的 `vX.Y.Z` 标签时，另一个作业用 [GitHub CLI](https://cli.github.com/manual/gh_release_create) 生成 **草稿**，供维护者检查后发布。

已存在本地标签的情况下，推送主分支和对应标签即可。若尚无标签，先确认本地提交与版本号一致，再创建标签。

```powershell
git status --short
git tag --points-at HEAD
# 仅当本地还没有对应标签时运行下一行
git tag -a v0.9.8 -m "FloatSpace v0.9.8"
git push origin main
git push origin v0.9.8
```

工作流会校验标签和包版本。普通构建只有读取仓库内容的权限，创建草稿的作业才有写入权限。不要移动已发布的版本标签。

## 手动发布

也可以在仓库的 [Releases](https://docs.github.com/en/repositories/releasing-projects-on-github/about-releases) 页面选择对应标签，填写版本说明并上传同一次构建生成的三个文件。若自动流程已经创建了草稿，直接编辑该草稿。

- `FloatSpace-v0.9.8-windows-x64-setup.exe`
- `FloatSpace-v0.9.8-windows-x64-portable.zip`
- `SHA256SUMS.txt`

GitHub 会另附该标签的源码归档。CI 与本地构建可能包含不同的编译时间戳，不要混用不同构建的二进制文件与校验清单。若正式签署代码，需在制作安装程序和压缩包前签署程序文件，并在签署安装包后重新计算校验值。

公开仓库前请确认代码与图标的展示范围。本项目当前保留原创部分的权利，未选择开源许可证。
