# 清影下载器

清影下载器是一个面向 Windows 10/11 的本地抖音资源下载客户端。界面代码为独立实现，下载后端参考并复用 MIT 许可的 [jiji262/douyin-downloader](https://github.com/jiji262/douyin-downloader)。

## 2.1 功能

- 多段分享文案和多链接批量队列，自动去重、失败续跑和选中重试
- 视频、图文、作者主页、合集、音乐、本人收藏及实验性直播录制
- 无水印优先；原画、最高/最低转码和 1440p 至 360p 档位
- 主页发布/喜欢/合集/音乐模式，各模式数量、增量和时间范围过滤
- 可选封面、原声、头像、JSON、评论与二级回复、主页截图
- 并发、重试、速率限制、代理、浏览器翻页兜底和完整性校验
- 关键词搜索结果直接显示封面、标题和作者，可全选或多选后原画批量下载
- 热榜导出、视频转写和 Bark/Telegram/Webhook 通知
- 本地 REST API、SQLite 去重、下载清单、任务历史和自定义命名规则
- 公开内容默认使用隔离的匿名浏览器会话，无需登录抖音
- Windows 原生界面，不要求用户安装 Python

## 下载与使用

1. 从 [Releases](https://github.com/Cimshy/QingYing-Downloader/releases/latest) 下载最新版 Windows x64 压缩包。
2. 解压后打开 `QingYing.exe`，无需安装 Python。
3. 在抖音中点“分享 → 复制链接”。
4. 一次粘贴一条或多条分享文字，点击“开始批量下载”。需要调整画质、主页范围或扩展功能时进入“下载设置”。

关键词下载：进入“发现与服务”，输入关键词并点击“开始搜索”，勾选列表中的作品后点击“下载选中”。

默认下载目录为系统“视频”文件夹下的 `清影下载`。运行设置和去重数据库保存在 `%APPDATA%/QingYingDownloader`。

## 本地构建

界面使用 Windows 自带的 .NET Framework 编译器。仅构建和测试界面：

```powershell
.\build.ps1 -SkipRuntime
```

完整便携包还需要先在 `upstream-latest` 中创建 Python 3.12 虚拟环境、安装 `requirements.txt` 与 PyInstaller，并使用仓库中的 `douyin-dl-sidecar.spec` 构建后端：

```powershell
cd .\upstream-latest
py -3.12 -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r requirements.txt pyinstaller
.\.venv\Scripts\python.exe -m PyInstaller --noconfirm douyin-dl-sidecar.spec
cd ..
.\build.ps1
```

完成后，便携目录位于：

```powershell
.\dist\QingYing-Downloader
```

## 隐私与安全

- 应用不会把链接、下载历史或设置发送到开发者服务器。
- 关键词搜索优先使用抖音接口；抖音要求登录时，关键词会提交给 360 公开网页索引以查找公开抖音作品，不会发送账号 Cookie。
- 公开内容使用隔离的匿名会话，不读取现有 Chrome/Edge 资料。本人收藏等账号功能可由用户手动提供 Cookie，敏感设置使用 Windows 当前用户加密保护。
- 下载进程仅接受经过域名校验的 `douyin.com` 和 `iesdouyin.com` 链接，并以参数形式调用本地后端，不通过命令解释器执行链接内容。

## 使用边界

本工具仅用于技术学习、个人数据备份，以及下载自己发布或已经获得授权的内容。请遵守平台规则、版权和隐私法律。“无水印优先”表示选择平台返回的无水印源，不能消除已经永久嵌入画面的标识。

## 许可

界面与队列代码采用 MIT License。捆绑后端保留原项目的 MIT 版权声明；第三方 Python 组件的许可证文件随运行目录一并保留。详见 `THIRD_PARTY_NOTICES.md` 和 `licenses/`。
