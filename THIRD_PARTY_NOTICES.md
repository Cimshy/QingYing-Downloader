# 第三方许可说明

清影下载器的 Windows 界面和任务编排代码为独立实现。为提供兼容抖音接口的下载能力，发布目录中包含以下第三方组件。

## jiji262/douyin-downloader

- 项目：https://github.com/jiji262/douyin-downloader
- 用途：抖音链接解析、资源选择、下载、重试和 SQLite 去重
- 许可：MIT License
- 原始版权：Copyright (c) 2026 jiji262
- 捆绑来源：从 `jiji262/douyin-downloader` 当前本地源码构建的 Windows x64 sidecar，并加入清影的匿名访客会话与纯文本进度适配

清影没有宣称该后端为原创；对兼容性适配部分的修改仍按 MIT 条款分发。完整 MIT 文本见 `licenses/jiji262-douyin-downloader-LICENSE.txt`。

## 后端的 Python 依赖

后端运行目录中的 `_internal` 文件夹包含其 Python 运行时及依赖。各依赖自身的许可证文件保留在对应的 `*.dist-info/licenses`、`LICENSE` 或类似目录中。清影下载器不会删除或改写这些许可文件。

## 免责声明

所有第三方组件均按各自许可证“按原样”提供，不附带适销性、特定用途适用性或不侵权保证。
