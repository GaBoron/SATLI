# 开发与命令行

[返回项目首页](../README.md) · [使用指南](USAGE.md)

本文面向希望从源码运行 SATLI、修改程序或使用命令行进行自动化的开发者。只想安装或使用 SATLI，请阅读[使用指南](USAGE.md)。

## 开发环境

- Windows 10（2004）或更新版本，x64 处理器；桌面端采用 C#、.NET 10 和 WinUI 3。
- [Git](https://git-scm.com/)：用于获取源码、管理分支和提交改动。
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)：用于还原 NuGet 依赖、编译、运行及测试；仅安装 .NET 运行时不足以开发。
- Windows PowerShell（系统自带的 `powershell.exe`）：桌面项目在构建时调用它生成应用图标。
- 可访问 NuGet 的网络。首次还原依赖需要下载相关包；使用 VS Code、Visual Studio 等编辑器均可，命令行构建不依赖特定编辑器。

在 PowerShell 中确认工具可用：

```powershell
git --version
dotnet --list-sdks
```

确认 SDK 列表中包含 `10.0.x`。克隆源码并进入仓库根目录：

```powershell
git clone https://github.com/GaBoron/SATLI.git
cd SATLI
```

如果要向上游提交贡献，也可先在 GitHub Fork 仓库，再克隆自己的 Fork。下文命令均从仓库根目录执行。

## 项目结构

| 目录 | 用途 |
| --- | --- |
| [`src/Satli.Core/`](../src/Satli.Core) | 核心业务逻辑，例如成就文件处理、翻译、数据管理 |
| [`src/Satli.Cli/`](../src/Satli.Cli) | 命令核心与共用业务逻辑，以类库形式被桌面端及命令行宿主引用 |
| [`src/Satli.Cli.Host/`](../src/Satli.Cli.Host) | 独立命令行入口，用于开发及自动化，不随桌面包分发 |
| [`src/Satli.Gui/`](../src/Satli.Gui) | WinUI 3 桌面界面、设置、界面本地化及应用层服务 |
| [`test/Satli.Core.Tests/`](../test/Satli.Core.Tests) | 核心业务逻辑的 xUnit 测试 |
| [`test/Satli.Workflow.Tests/`](../test/Satli.Workflow.Tests) | 应用工作流的 xUnit 测试，直接引用部分服务源码，无需启动 WinUI |
| [`scripts/`](../scripts) | 仓库公开的辅助脚本，例如应用图标生成 |
| [`installer/`](../installer) | Inno Setup 安装程序定义及相关脚本 |
| [`docs/`](../docs) | 使用、开发与隐私条款等项目文档 |

桌面端和命令行共用核心逻辑。涉及文件读写、译文处理或校验的通用行为，应优先放在共用层，而不是在两个入口分别实现。Steam 内的显示插件由独立的 [SATLI-lite 仓库](https://github.com/GaBoron/SATLI-lite) 维护。

## 从源码构建与运行

推荐使用与 GitHub Actions 相同的 Windows x64 免安装预览构建。它包含运行所需的 .NET 和 Windows App SDK 组件，无需先制作安装程序或登录 Microsoft Store。

```powershell
dotnet publish src/Satli.Gui/Satli.Gui.csproj `
    --configuration Release --runtime win-x64 --self-contained true `
    -p:Platform=x64 -p:PublishSingleFile=false --output build/preview
```

构建完成后启动：

```powershell
.\build\preview\SATLI.exe
```

`dotnet publish` 会自动还原依赖、编译和生成发布文件。应用图标也会在构建时根据 SVG 源文件自动生成。保留整个 `build/preview` 目录，不要只复制 EXE，否则可能缺少运行库或界面资源。

这里构建的是用于本地调试和验收的未打包桌面程序，不是正式的独立安装程序或 Microsoft Store 安装包。正式安装程序使用 Inno Setup，商店版需要单独的 MSIX 打包流程；维护者专用的发行脚本和商店配置并不包含在公开仓库中，普通贡献者不需要这些文件。

## 测试与验收

按改动范围选择相关测试：

```powershell
# 核心业务逻辑
dotnet test test/Satli.Core.Tests/Satli.Core.Tests.csproj --configuration Release

# 应用工作流
dotnet test test/Satli.Workflow.Tests/Satli.Workflow.Tests.csproj --configuration Release
```

小范围改动可以使用 `dotnet test` 的 `--filter` 选项运行相关测试。两个测试项目均不需要启动桌面界面；涉及界面、Steam 进程或实际安装的改变，还应使用预览包手动验证。测试文件写入、覆盖或恢复操作时，使用测试目录和备份，不要直接拿有价值的成就数据做破坏性测试。

## GitHub Actions 与试用包

[Preview builds and tests](../.github/workflows/preview-builds.yml) 在分支推送、向 main 提交的 PR 及手动触发时运行现有测试；分支推送及手动触发还会构建 Windows x64 预览包。

1. 打开仓库 [Actions](https://github.com/GaBoron/SATLI/actions)，选择对应提交的成功工作流运行。
2. 在工作流运行的 Summary 页面找到 Artifacts，下载 `SATLI-<七位提交号>.zip`。
3. 解压整个 ZIP，在解压目录中运行 `SATLI.exe`。下载需要登录 GitHub，产物保留 14 天。

试用包用于精确验证某次提交，不会创建正式 Release 或改变版本号，也不是可提交到 Microsoft Store 的安装包。

## 贡献改动

建议在独立分支进行修改，并通过 PR 提交。说明改动目的、影响范围、已执行的测试与实机验收结果；不要把 `build/`、`bin/`、`obj/` 内的产物、账号凭据或本机配置提交到仓库。

涉及用户个人数据、联网行为或第三方依赖的修改，还应同步核对[隐私条款](PRIVACY.md)和[第三方声明](../THIRD_PARTY_NOTICES.md)。版本号与正式发行由维护者统一管理，不需要为普通功能 PR 单独修改版本。

## 界面语言

桌面界面可在 **设置 → 首选项 → 界面语言** 切换，重启后生效。默认跟随 Windows，支持简体中文、繁體中文、英语、日语、韩语和西班牙语；不支持的系统语言使用英文。界面语言与 Steam 成就的目标语言、译文内容及语言代码相互独立。

- 桌面程序的翻译资源在 `src/Satli.Gui/Localization/Strings.resx`（简体中文及回退）和同目录下的 `Strings.<语言区域>.resx`。
- XAML 使用 `{i18n:Loc Key=ResourceKey}`，C# 使用 `UiText.Get` 或 `UiText.Format`。新增界面文案时，各语言资源使用同一键名和相同的格式参数；新增语言时在 `UiText` 登记区域代码和语言自称，设置界面会自动列出。
- 缺少某个语言的词条时使用简体中文回退。成就原文、译文、自定义加载提示、GitHub 表单字段及诊断日志不会随界面语言改写。

## 命令行

`src/Satli.Cli.Host` 是面向源码开发与自动化的命令入口，不随桌面安装包分发。普通使用者请使用图形界面。

在仓库根目录执行以下示例，按需替换 Steam 目录、SATLI 数据目录和输入文件：

```powershell
dotnet run --project src/Satli.Cli.Host -- lite-install --steam-dir '<Steam目录>' --yes --jsonl
dotnet run --project src/Satli.Cli.Host -- lite inspect --steam-dir '<Steam目录>' --data-dir '<SATLI数据目录>' --jsonl
dotnet run --project src/Satli.Cli.Host -- lite import 570 --source '<译文JSON或BIN/ZIP>' --language schinese --steam-dir '<Steam目录>' --data-dir '<SATLI数据目录>' --yes --jsonl
dotnet run --project src/Satli.Cli.Host -- lite status 570 --steam-dir '<Steam目录>' --data-dir '<SATLI数据目录>' --jsonl
dotnet run --project src/Satli.Cli.Host -- lite resume 570 --steam-dir '<Steam目录>' --data-dir '<SATLI数据目录>' --jsonl
```

导入源可以选 `--source FILE`、`--catalog --variant ID` 或 `--managed`。建议先使用 `--dry-run --preview-content` 检查译文。覆盖需要先查询版本，再显式提供 `--replace-revision REVISION --yes`；覆盖 lite 的本地编辑还需要 `--allow-local-edits`。遇到 `STALE_REVISION` 必须重新查询。

`status` 和 `resume` 会跟踪已有请求，不代表 Steam 中已经显示译文。退出码为 0 也可能表示成功排队，应检查 JSONL 中的状态及处理结果。旧桥迁移命令为 `lite retire-legacy`，要求 Steam 已退出，只回收旧插件安装包。

## 导出翻译 JSON

```powershell
dotnet run --project src/Satli.Cli.Host -- schema export 570 --source '<BIN或ZIP路径>' --format json --variant-id default --output '<输出目录>\UserGameStatsSchema_570.json' --jsonl

dotnet run --project src/Satli.Cli.Host -- schema revisions export 570 '<修订ID>' --data-dir '<SATLI数据目录>' --format json --variant-id default --output '<输出目录>\UserGameStatsSchema_570.json' --jsonl
```

也可使用 `--edits-file` 与 `--target-language` 导出未写回 BIN 的编辑内容；不指定 `--source` 时使用本机 BIN，`--managed` 则使用已验证的管理译文。`--source` 与 `--managed` 互斥。导出会校验文件和语言覆盖，不会创建 BIN 修订或自动投稿。

译文文件规范、投稿条件和版本格式以 [翻译库贡献指南](https://github.com/GaBoron/steam-achievement-translation-library/blob/main/docs/CONTRIBUTING.md) 与 [JSON 格式说明](https://github.com/GaBoron/steam-achievement-translation-library/blob/main/docs/translation-json.md) 为准。
