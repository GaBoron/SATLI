# 第三方声明

本文档汇总 SATLI 随附或访问的第三方软件及内容。各项目均保留其自身的著作权和许可证条款。

## 桌面应用程序

### 框架与库

Windows 桌面界面使用以下依赖：

- Microsoft Windows App SDK — MIT 许可证
- Microsoft Windows SDK Build Tools — MIT 许可证
- CommunityToolkit.Mvvm — MIT 许可证
- [Microsoft IdentityModel](https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet)（Microsoft，8.19.1）— MIT 许可证，用于验证 OpenID Connect ID 令牌
- [Microsoft.Bcl.Cryptography](https://github.com/dotnet/runtime)（Microsoft，10.0.16）— MIT 许可证，为 IdentityModel 提供密码学支持
- Markdig — BSD 2-Clause 许可证，用于渲染 GitHub Release 中的 Markdown 内容

### 分发与打包

独立分发的 Windows 安装程序使用 Inno Setup 构建，并包含来自 Inno Setup 源代码仓库的官方简体中文消息文件。Inno Setup 及其消息文件仍受 Inno Setup 许可证及各自版权声明的约束。

### 命令行与核心运行时

SATLI 的命令行核心与共用业务逻辑基于 .NET 实现，并在桌面应用程序内部运行。源代码仓库另提供一个独立的命令行宿主，供开发与自动化使用，不包含在桌面发行包中。

SATLI 不随附也不要求安装 Python 运行时、Dulwich、urllib3 或 Git。

### 可选 AI 服务

SATLI 可向用户选定的服务发送翻译请求，适用相应服务提供商的条款及用量限制。

可选的 [GitHub Copilot CLI](https://docs.github.com/en/copilot/reference/copilot-cli-reference/cli-command-reference) 集成功能使用单独安装的客户端。SATLI 不分发该客户端或任何模型权重。

### Steam 显示集成

用户在设置中或进行 JSON 显示管理时确认安装后，SATLI 可从官方 GitHub Releases 下载采用 MIT 许可证的独立插件 [SATLI-lite](https://github.com/GaBoron/SATLI-lite)。

SATLI 不随附任何显示插件及其 JavaScript/Lua 构建依赖。

SATLI-lite 依赖采用 MIT 许可证的 [Millennium](https://github.com/SteamClientHomebrew/Millennium) 框架。用户确认配置后，SATLI 从该框架的官方 GitHub Releases 下载缺失的组件，验证发布资产的校验摘要，并将 Windows 压缩包安装至选定的 Steam 目录。已有安装将予以保留。

SATLI 不随附 Millennium 或其独立安装程序；Millennium 保留其自身的著作权及 [MIT 许可证](https://github.com/SteamClientHomebrew/Millennium/blob/main/LICENSE.md)。

## 翻译数据与游戏内容

SATLI 从 [GaBoron/steam-achievement-translation-library](https://github.com/GaBoron/steam-achievement-translation-library) 下载由社区维护的成就架构文件。该仓库具有独立的混合权利声明。

原始游戏内容、成就文本、Steam 架构内容、名称及商标均归各自权利人所有。

## 致谢

感谢 GitHub 用户 [KneeArcher](https://github.com/KneeArcher) 在翻译库的 Issue #94 中分享原型，并协助明确所需的工作流程。该贡献者在[此评论](https://github.com/GaBoron/steam-achievement-translation-library/issues/94#issuecomment-4935293487)中明确声明，该 Issue 所附的源代码 ZIP 压缩包采用 MIT 许可证。SATLI 的初始实现仍为独立的洁净室实现，未复制该原型的源代码。

采用 MIT 许可证的独立项目 [PanVena/SteamAchievementLocalizer](https://github.com/PanVena/SteamAchievementLocalizer) 用于编辑和制作 Steam 成就本地化内容。SATLI 则在一个 Windows 应用程序中集成了翻译查找、导入、编辑、安装、恢复与管理功能。
