# 使用指南

[返回项目首页](../README.md)

SATLI 用于管理 Windows 本机成就文件、制作翻译，以及通过 SATLI lite 在 Steam 中显示社区译文。如果只需要在 Steam 内使用译文，也可以直接安装 [SATLI lite](https://github.com/GaBoron/SATLI-lite)。

## 安装与首次运行

**推荐使用 [Microsoft Store](https://apps.microsoft.com/detail/9PB7V9S03K80)**，应用和更新由商店管理。无法使用商店时，可从 [GitHub Releases](https://github.com/GaBoron/SATLI/releases/latest) 下载独立安装版；安装器会在缺少依赖时从微软下载运行库。独立安装版未签名，初次运行可能遇到 SmartScreen 提示，请先核对下载来源。

两种安装渠道功能相同，建议只保留一个。切换渠道前先卸载旧版本；本地设置、草稿和备份不会主动删除。

首次启动或隐私条款修订后，请阅读完整的[隐私条款](PRIVACY.md)，勾选同意并继续。可以同时启用离线模式，稍后在设置中更改。不同意可直接退出，在“设置 → 关于”中可随时查看条款或撤回同意。

同意后，桌面版会自动扫描 Steam 及本机成就缓存。未找到 Steam 时可在设置中指定目录。可选的 Steam Web API 用于补充游戏列表。通常无需管理员权限，只有向受保护目录写入、恢复文件或安装相关组件时才会请求 UAC 授权。

## 查找与使用社区译本

1. 在“云端”页搜索游戏名或 App ID，点击“查看成就”预览语言与版本。
2. 点击“安装”，选择译本、目标语言及安装方式；“可管理”页也提供批量入口。
3. 默认选择 **JSON（lite）**，将译文交给 SATLI lite 显示。**BIN** 选项保持可见但默认锁定；如需使用，在“设置 → Steam 译文显示”开启“使用旧方式安装”，再选择 BIN，SATLI 会校验并备份本机文件后安装译本。

JSON 路线无需修改 Steam BIN，BIN 路线也不依赖 lite。只浏览与预览译文时不需要安装 lite。已加载的列表和译文可以离线查看，首次下载仍需联网。

Steam 可能在更新后重建 BIN 缓存，因此更推荐使用 lite 显示译文。具体兼容性以网站和下载项标注为准。

## 使用 SATLI lite

可以在“设置 → Steam 译文显示 → 安装 / 管理 SATLI-lite”检查或安装插件，也可在选择 JSON 安装时按提示操作。SATLI 会从官方 Release 下载并校验缺少的 [Millennium](https://github.com/SteamClientHomebrew/Millennium/releases/latest) 和 [lite](https://github.com/GaBoron/SATLI-lite/releases/latest)，无需另行下载安装器；本机已有组件时保留原安装，不重复下载或覆盖。

自动安装 Millennium 需要 x64 版 Steam。请先保存游戏进度并退出游戏。确认安装后，SATLI 会关闭 Steam、安装组件并重新启动 Steam，正常退出超时时会强制结束 Steam。下载沿用 SATLI 的代理与 DNS 设置。GitHub 发布信息接口不可用时，改用已核实的官方固定版本。

安装后，在 **Steam → Millennium → Plugins** 启用 SATLI lite，再回到 SATLI 点击“刷新状态”。连接成功后，刚才已确认的译文会自动继续安装；仍未连接时可完全重启 Steam 后刷新。已有译本需要覆盖时，仍会单独确认。

**SATLI lite 需要单独更新。** 译文显示异常时，在桌面版“设置 → Steam 译文显示 → SATLI-lite”点击“检查更新”。发现新版后，在 Steam 的 SATLI lite 设置中打开“插件更新”，检查并安装新版，再完全退出并重启 Steam。若插件文件已变更，先重启 Steam 再检查。

- 在“已管理 → JSON”查看 lite 当前译文，或打开为本地草稿编辑，再选择“发送到 SATLI-lite”。显示语言与开关在 lite 中设置。
- 覆盖 lite 已有译文前需要确认；已有本地编辑时会特别提示。未连接或状态变化时，可能需要重新查询再发送。
- 图形界面会等待 lite 连接后再发送新译文；连接中断时保留当前选择，刷新连接后继续。已投递请求只追踪原请求，避免重复导入。命令行仍支持离线排队，SATLI 无需常驻。
- 发送结果分为待处理、已接收、成功或失败等状态；实际显示效果仍请在 Steam 中确认。

“本地”页也能直接发送符合要求的 BIN/ZIP，编辑器可以发送当前草稿，无需先写回 Steam。曾使用旧版 **SATLI Achievement Display Bridge** 的用户，可通过设置中的迁移入口移除旧插件后启用 lite；迁移不会主动删除原有译文快照或 BIN 备份。

## 管理、编辑与恢复

“已管理 → BIN”提供安装记录、状态检查及恢复；“已管理 → JSON”显示 lite 的译文和请求状态。BIN 文件被 Steam 或其他软件改动后，普通恢复会拒绝覆盖；确认强制恢复时，会先归档当前文件。JSON 安装不创建 BIN 备份，也不使用 BIN 恢复操作。

在“本地”页选择游戏并点击“编辑”，可修改成就名称和说明、添加目标语言、对照其他语言，并自动保存草稿。安装本地 BIN、写回本机及将历史修订设为当前版本，均需先开启“使用旧方式安装”；关闭该选项不影响编辑、导出和恢复已有备份。写回本机前必须退出 Steam；如果源文件或成就集合已变化，应用会阻止直接覆盖。需要投稿时，可以导出 BIN、标准 ZIP 或独立 JSON。

## 制作、导入与贡献翻译

### 无 BIN 的翻译工程

在侧栏“翻译制作”中，可使用 Steam 公开成就数据、导入翻译库格式 1/2 JSON，或从在线译本创建工程。公开数据可能缺少隐藏成就；无法获取时需要补充来源。

JSON 工程支持翻译与校对，完成后可导出独立 JSON 或发送给 lite，不要求安装游戏或写入 Steam BIN。JSON 工程不支持直接写回 BIN。

要移除一份草稿，在该行选择“更多 → 删除翻译和记录”。对于“待补充来源”的草稿，选择“删除记录”。核对游戏、版本、语言和保存时间后，点击“移入回收站”。其他草稿、AI 待审结果、导入和导出的文件以及已安装的译文都会保留。

如果误删，可在 Windows 回收站中按页面提示的文件名找到并还原草稿，然后重新进入“翻译制作”。

### AI 参考翻译

在“设置 → AI 翻译”选择服务商。切换服务时会载入该服务已保存的配置。测试使用界面上当前填写的配置，会实际调用模型。点击“保存 AI 设置”后，编辑器才会使用所选服务。

| 现有账户 | 连接方式 |
| --- | --- |
| ChatGPT 订阅 | 点击“Continue with ChatGPT”，在系统浏览器授权使用套餐。返回后从账户可用列表中选择模型。可切换账户、退出或[管理用量](https://chatgpt.com/settings/usage)。 |
| GitHub Copilot | 安装并登录[独立版 Copilot CLI](https://docs.github.com/en/copilot/reference/copilot-cli-reference/cli-command-reference)，将 `copilot.exe` 加入 PATH，重启 SATLI 并核对客户端路径。模型可填 `auto`。 |
| 提供订阅密钥或额度的服务 | 在 MiMo Token Plan、MiniMax、Poe、OpenCode Go 等预设中选对地区和协议，填写相应密钥，再获取模型列表。套餐可用范围、点数和超额费用由服务商决定。 |
| 通用 API | 选择 DeepSeek、Gemini、Claude、百炼等预设，填写 API Key。选择支持对话的模型，列表不可用时可直接填模型 ID。自定义接口需要完整 HTTPS 地址，支持 Responses、Chat Completions 和 Messages。 |

普通会员或仅限编程工具的订阅可能不包含第三方 API 权限。请核对服务商的使用范围和计费规则。SATLI 不会在请求失败时自动切换服务或改用其他密钥。

在编辑器中点击“AI 翻译”。如果只想使用聊天应用的会员，可选“手动复制到聊天应用，再粘贴回复”，无需在 SATLI 登录或填写密钥。按批复制提示词，将完整 JSON 回复粘贴回编辑器。两种方式都会校验目标语言、成就 ID、空值和占位符。停止后可继续处理尚无有效待审结果的成就。

译文需要人工校对，不会自动安装或投稿。模型测试、翻译和搜索可能消耗订阅额度或产生费用。详见[隐私条款](PRIVACY.md)。

### 导入与导出

“本地 → 导入本地翻译”支持标准命名的 BIN，或根目录仅含该 BIN 的 ZIP。编辑器、已管理译本及修订历史均可导出独立 JSON；“本地”页也可以直接将 BIN/ZIP 转换为 JSON，且无需先安装到 Steam。

导出的 JSON 使用 `UserGameStatsSchema_<app_id>.json` 命名，支持选择 `variant_id`，导出时会校验译文完整性。JSON 导出不会写回 BIN 或自动投稿。独立格式要求见翻译库的 [JSON 格式说明](https://github.com/GaBoron/steam-achievement-translation-library/blob/main/docs/translation-json.md)。

也可使用 [Steam Achievement Localizer Skill](https://github.com/GaBoron/steam-achievement-localizer-skill) 制作译本，再将其生成的文件导入 SATLI。

### 请求翻译、投稿与报告问题

- **请求翻译**　在“云端”页选择“未找到游戏？”，填写游戏名、App ID 和目标语言代码。多种语言可用逗号或分号分隔，例如 `schinese, tchinese`。按默认文件名保存原始 schema ZIP。
- **贡献翻译**　导出独立 JSON 或标准 ZIP，核对投稿提示中的类型、语言和修改摘要。已有社区译本时，SATLI 会预填更新表单。选择稍后投稿也会保留导出的文件。
- **报告问题**　在“云端”页选择游戏，点击“报告”，说明译本过期或不生效的情况。

打开表单时，GitHub 可能已收到预填的文字，请勿填写敏感信息。请愿和投稿会在资源管理器中选中附件，请自行上传到 GitHub，核对内容后提交 Issue。详见[翻译库贡献指南](https://github.com/GaBoron/steam-achievement-translation-library/blob/main/docs/CONTRIBUTING.md)。

## 更新与网络

Microsoft Store 版通过商店更新，独立安装版可在“设置 → 软件更新”检查和下载安装包。两种渠道不会交叉安装更新。开启“启动时检查更新”后，桌面版也会在联网时检查已安装的 [SATLI lite](#使用-satli-lite)，插件更新由 lite 自行安装。社区译本的更新与软件版本独立。

“设置”支持系统代理、HTTP/SOCKS 代理、自定义 DNS、下载镜像、连接测试和离线模式，也可以调整翻译目录与文件下载源顺序。网络不可用时，本地扫描、编辑及已有缓存仍可使用。

## 常见问题

**安装 lite 后 Steam 无法启动？**

1. 完全退出 Steam。如果进程一直没有退出，可重启电脑，先不要打开 Steam。
2. 在 SATLI 的“设置 → Steam 译文显示 → 安装 / 管理 SATLI-lite”中点击“Steam 无法启动？”，确认暂停 Millennium，再手动打开 Steam。暂停期间所有 Millennium 插件和主题都不会加载，设置和译文保留。
3. 如果能打开 Steam，建议先保持暂停，检查 Steam 和 Millennium 的兼容性。需要重新启用时，完全退出 Steam，回到同一入口点击“恢复加载”。

SATLI 仅支持暂停和恢复已核实的 Millennium 3.6.3 和 3.7.0 官方 Windows 启动文件。若文件无法识别或组件不完整，请使用 [Millennium 官方安装器](https://github.com/SteamClientHomebrew/Millennium) 检查，勿删除来源不明的同名文件。

**独立安装版被安全软件拦截？** 优先使用 Microsoft Store 版；无法使用时，从官方 [Releases](https://github.com/GaBoron/SATLI/releases/latest) 下载，并使用 `Get-FileHash '.\SATLI-Setup-vX.Y.Z.exe' -Algorithm SHA256` 核对发布说明中的哈希。不要仅凭通用检测名称判断文件安全，也不建议关闭防护或将整个安装目录加入排除项；仍有告警可向安全软件厂商提交复核。

**找不到本地游戏？** 先启动一次游戏，让 Steam 创建成就缓存，再重新扫描；必要时检查 Steam 路径。没有本机 BIN 时，仍可使用云端预览或 JSON 译文。

**云端列表或游戏名称无法加载？** 检查网络、代理和镜像设置，使用连接测试后重新获取。已有缓存仍可离线使用。

**GitHub 投稿或报告页面没有打开？** 检查默认浏览器与 GitHub 网络连接。表单需要用户自行登录和提交。

**草稿未恢复或无法保存编辑？** 草稿只适用于原有源文件与成就集合；Steam 修改文件后不能直接套用旧草稿。写回前请完全退出 Steam。

**安装后译文消失或恢复被拒绝？** Steam 可能重建 BIN 缓存，可改用 lite 或重新安装适用译本。恢复被拒绝通常说明目标文件已变化，应先确认差异；强制恢复前会归档当前文件。

面向源码和自动化使用者的命令行入口见 [开发与命令行](DEVELOPMENT.md)。
