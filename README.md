<p align="center">
  <img src="src/Satli.Gui/Assets/AppIcon.source.svg" width="112" height="112" alt="SATLI 图标">
</p>

<h1 align="center">SATLI</h1>
<p align="center">
  <strong>Steam 成就翻译管理器</strong><br>
  <sub>Steam Achievement Translation &amp; Localization Integrator</sub>
</p>

<p align="center">在 Windows 上获取、应用、制作和分享 Steam 成就翻译。</p>

<p align="center">
  <a href="https://apps.microsoft.com/detail/9PB7V9S03K80"><img src="docs/assets/badges/solid/store.svg" alt="Microsoft Store"></a>
  <a href="https://github.com/GaBoron/SATLI/releases/latest"><img src="docs/assets/badges/solid/release.svg" alt="最新版本"></a>
  <img src="docs/assets/badges/solid/windows.svg" alt="Windows 10 / 11">
  <a href="LICENSE"><img src="docs/assets/badges/solid/license.svg" alt="MIT License"></a>
</p>

<p align="center">
  <a href="docs/USAGE.md"><img src="docs/assets/badges/solid/guide.svg" alt="使用指南"></a>
  <a href="https://github.com/GaBoron/SATLI/issues/new/choose"><img src="docs/assets/badges/solid/issues.svg" alt="反馈问题"></a>
  <a href="https://www.ifdian.net/a/gaboron"><img src="docs/assets/badges/solid/sponsor.svg" alt="赞助开发者"></a>
  <a href="mailto:SATLI.support@proton.me"><img src="docs/assets/badges/solid/support.svg" alt="获取支持"></a>
</p>

SATLI 是 Steam 成就翻译的管理工具。你可以下载社区译本，让成就名称和说明显示为熟悉的语言，也可以自己翻译并分享给其他玩家。它不是成就解锁器。

## 快速开始

1. 推荐从 [Microsoft Store](https://apps.microsoft.com/detail/9PB7V9S03K80) 安装；也可以在 [GitHub Releases](https://github.com/GaBoron/SATLI/releases/latest) 下载独立安装版。
2. 打开 SATLI，在「云端」页面搜索游戏，进入「查看成就」，预览合适的译本。
3. 点击「安装」，默认选择 **JSON（lite）**。如果缺少 Millennium 或 SATLI lite，软件会提示下载安装；按指引在 Steam 中启用插件即可。

系统要求：Windows 10 2004 或更新版本、x64 处理器。具体安装步骤见[使用指南](docs/USAGE.md)。

## 选择译文显示方式

| 方式 | 有什么区别 |
| --- | --- |
| **JSON（推荐）** | 通过 SATLI lite 在 Steam 中显示译文，不修改本机 BIN 成就缓存。 |
| BIN（旧方式） | 修改 Steam 本机成就缓存，支持校验、备份与恢复。默认锁定，可在设置中解锁。 |

Steam 更新可能覆盖 BIN 缓存，因此建议优先使用 JSON。如果只需要在 Steam 中下载、显示译文，不想安装桌面管理器，也可以独立使用 [SATLI lite](https://github.com/GaBoron/SATLI-lite)。

## 主要功能

| 功能 | 能做什么 |
| --- | --- |
| 查找译本 | 按游戏名或 App ID 搜索社区翻译，预览语言与版本，支持离线缓存 |
| 管理译本 | 管理已安装的 JSON 与 BIN，查看状态、编辑译文、备份或恢复 BIN |
| 制作翻译 | 从公开成就数据、已有 JSON 或真实 BIN 开始，编辑名称和说明，支持 AI 辅助及导出 |
| 社区协作 | 请求缺少的译本，贡献或更新翻译，报告过期或不生效的文件 |

## 制作和贡献译本

在「翻译制作」页面创建 JSON 工程，无需安装对应游戏；也可在「本地」页面编辑真实 BIN。翻译完成后导出独立 JSON 或标准投稿 ZIP，人工校对，再按[贡献指南](https://github.com/GaBoron/steam-achievement-translation-library/blob/main/docs/CONTRIBUTING.md)提交。

可以手动翻译，也可以使用 SATLI 的 AI 辅助功能；不需要为了制作译本而购买 AI 服务。

相关项目：

- [Steam 成就翻译库](https://github.com/GaBoron/steam-achievement-translation-library)：提供社区译本下载、请愿和投稿入口。
- [SATLI lite](https://github.com/GaBoron/SATLI-lite)：在 Steam 中显示 JSON 译文。
- [Steam Achievement Localizer Skill](https://github.com/GaBoron/steam-achievement-localizer-skill)：供 AI 编程助手研究、制作及校验成就翻译。

## 文档

| 文档 | 内容 |
| --- | --- |
| [使用指南](docs/USAGE.md) | 安装、下载译本、显示译文、制作翻译与常见问题 |
| [贡献指南](https://github.com/GaBoron/steam-achievement-translation-library/blob/main/docs/CONTRIBUTING.md) | 投稿流程、文件要求与审核规则 |
| [开发与命令行](docs/DEVELOPMENT.md) | 开发环境、源码构建与命令行用法 |
| [隐私条款](docs/PRIVACY.md) · [English](docs/privacy/en-US.md) | 数据处理与隐私保护 |
| [第三方声明](THIRD_PARTY_NOTICES.md) | 第三方软件及内容的权利声明 |

## 许可证

程序代码采用 [MIT License](LICENSE)。第三方组件及翻译数据的权利归属见[第三方声明](THIRD_PARTY_NOTICES.md)。
