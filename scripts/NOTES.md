日序 {tag} · Windows 桌面时钟、日程、备忘与专注计时。

## 更新与发布

- 打开日序时会在后台检查新版本，也可以在设置左下角或托盘菜单手动检查。
- 发现新版后，点「更新并重启」即可下载、校验并在原位置升级。请先保存草稿和暂停计时。
- 正式版由 GitHub Actions 编译和测试。附件提供 SHA-256 校验值，程序未做代码签名。

## 下载与安装

- [Windows 压缩包](https://github.com/{repo}/releases/download/{tag}/Daymark-{tag}-Windows.zip) 含日序、中文使用说明和 MIT 许可证。解压到固定目录，双击 `Daymark.exe`。
- [单文件 Daymark.exe](https://github.com/{repo}/releases/download/{tag}/Daymark.exe) 与压缩包中的程序相同。需要 64 位 Windows 和 .NET Framework 4.8。

## 从旧版升级

日序启动时会检查 GitHub 的正式版本。收到更新提示后，可以点击更新。首次从 v1.0.0 升级需要手动下载。

手动升级时，请先保存草稿、退出日序，备份 `%LOCALAPPDATA%\Daymark`，再替换原位置的 `Daymark.exe`，即可沿用本机记录和登录启动快捷方式。

[使用指南](https://github.com/{repo}/blob/{tag}/README.md) · [反馈问题](https://github.com/{repo}/issues) · [校验值](https://github.com/{repo}/releases/download/{tag}/SHA256SUMS.txt)
